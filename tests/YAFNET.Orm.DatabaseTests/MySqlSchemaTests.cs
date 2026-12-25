// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Data.Common;
using System.Linq;

using NUnit.Framework;

using YAF.Orm.Attributes;

namespace YAF.Orm.Tests;

/// <summary>
/// MODIFY removes every part of a column that it does not repeat.
/// </summary>
[TestFixtureSource(typeof(Drivers), nameof(Drivers.MySqlFixtures))]
public class MySqlSchemaTests(TestDriver driver) : SchemaTest(driver)
{
    /// <summary>
    /// The server does not report the expression in a form that can be used again.
    /// </summary>
    [TestCase("STORED")]
    [TestCase("VIRTUAL")]
    public void A_Generated_Column_Is_Not_Changed(string kind)
    {
        this.Db.Execute($"CREATE TABLE yaf_Sum (ID INT PRIMARY KEY, A INT NOT NULL, B INT GENERATED ALWAYS AS (A * 2) {kind}, C INT NOT NULL)");
        this.Db.Execute("INSERT INTO yaf_Sum (ID, A, C) VALUES (1, 5, 1)");

        var changes = this.Db.GetSchemaDiff<Sum>();
        Assert.That(changes.Single(change => change.Name == "B").Sql, Is.Null);
        Assert.That(changes.Single(change => change.Name == "C").Sql, Is.Not.Null);
        Assert.That(() => this.Db.AlterColumn<Sum>(x => x.B), Throws.TypeOf<NotSupportedException>().With.Message.Contains("yaf_Sum.B"));

        this.Db.AlterColumn<Sum>(x => x.C);
        this.Db.Execute("UPDATE yaf_Sum SET A = 7");
        Assert.That(this.Db.Single<Sum>()!.B, Is.EqualTo(14));
    }

    /// <summary>
    /// Only MariaDB has a CHECK that is a part of the column, in MySQL it always belongs to the table.
    /// </summary>
    [Test]
    public void The_Check_Of_A_Column_Stays()
    {
        this.Db.Execute(
            """
            CREATE TABLE yaf_Score (ID INT PRIMARY KEY, Points INT NOT NULL DEFAULT 1 COMMENT 'the `Points`' CHECK (Points >= 0 AND Points <> 13),
              Kind VARCHAR(20) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci NULL CHECK (Kind <> '`Kind` it''s'))
            """);

        this.Db.AlterColumn<Score>(x => x.Points);
        this.Db.AlterColumn<Score>(x => x.Kind);

        Assert.That(this.Diff(typeof(Score)), Is.Empty);
        this.CheckScore("Points");
        Assert.That(this.Db.Scalar<string>("SELECT COLUMN_COMMENT FROM information_schema.COLUMNS WHERE TABLE_SCHEMA = DATABASE() AND COLUMN_NAME = 'Points'"), Is.EqualTo("the `Points`"));
    }

    /// <summary>
    /// MySQL does not rename a column with a CHECK.
    /// </summary>
    [Test]
    public void The_Check_Of_A_Renamed_Column_Stays()
    {
        this.Db.Execute(
            """
            CREATE TABLE yaf_Score (ID INT PRIMARY KEY, Old INT NOT NULL COMMENT 'the `Old`' CHECK (Old >= 0 AND Old <> 13),
              OldKind VARCHAR(20) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci NULL CHECK (OldKind <> '`Kind` it''s'))
            """);

        if (this.Driver != MySqlDriver.MariaDb)
        {
            Assert.That(() => this.Db.AlterColumn<Score>(x => x.Points, "Old"), Throws.InstanceOf<DbException>());
            Assert.That(() => this.Db.Execute("INSERT INTO yaf_Score (ID, Old) VALUES (1, 13)"), Throws.InstanceOf<DbException>());
            return;
        }

        this.Db.AlterColumn<Score>(x => x.Points, "Old");
        this.Db.AlterColumn<Score>(x => x.Kind, "OldKind");

        this.CheckScore("Points");
        Assert.That(this.Db.Scalar<string>("SELECT COLUMN_COMMENT FROM information_schema.COLUMNS WHERE TABLE_SCHEMA = DATABASE() AND COLUMN_NAME = 'Points'"), Is.EqualTo("the `Old`"));
    }

    [Test]
    public void The_Values_Of_An_Enum_Keep_Their_Case()
    {
        this.Db.CreateTable<Shirt>();
        this.Db.Execute("INSERT INTO yaf_Shirt VALUES (1, 'small')");
        Assert.That(this.Db.Single<Shirt>()!.Size, Is.EqualTo("small"));
        Assert.That(this.Diff(typeof(Shirt)), Is.Empty);

        this.Db.AlterColumn<RequiredShirt>(x => x.Size);
        Assert.That(this.Db.Single<Shirt>()!.Size, Is.EqualTo("small"));
        Assert.That(this.Db.Scalar<string>("SELECT COLUMN_TYPE FROM information_schema.COLUMNS WHERE TABLE_SCHEMA = DATABASE() AND COLUMN_NAME = 'Size'"), Is.EqualTo("enum('small','Large','it''s')"));
    }

    private void CheckScore(string column)
    {
        this.Db.Execute($"INSERT INTO yaf_Score (ID, {column}, Kind) VALUES (1, 5, 'a')");
        Assert.That(() => this.Db.Execute($"UPDATE yaf_Score SET {column} = -1"), Throws.InstanceOf<DbException>());
        Assert.That(() => this.Db.Execute($"UPDATE yaf_Score SET {column} = 13"), Throws.InstanceOf<DbException>());
        Assert.That(() => this.Db.Execute("UPDATE yaf_Score SET Kind = '`Kind` it''s'"), Throws.InstanceOf<DbException>());
    }

    private class Sum
    {
        [PrimaryKey]
        public int ID { get; set; }

        public int A { get; set; }

        [Compute]
        public long B { get; set; }

        public long C { get; set; }
    }

    private class Score
    {
        [PrimaryKey]
        public int ID { get; set; }

        [Default(1)]
        public long Points { get; set; }

        [StringLength(50)]
        public string? Kind { get; set; }
    }

    private class Shirt
    {
        [PrimaryKey]
        public int ID { get; set; }

        [ColumnType(DatabaseKind.MySql, "enum('small','Large','it''s')")]
        public string? Size { get; set; }
    }

    [Alias("Shirt")]
    private class RequiredShirt
    {
        [PrimaryKey]
        public int ID { get; set; }

        [Required]
        [ColumnType(DatabaseKind.MySql, "enum('small','Large','it''s')")]
        public string Size { get; set; } = string.Empty;
    }

    /// <summary>
    /// The foreign key always needs an index, so the new one has to come in the same statement.
    /// </summary>
    [TestCase(false)]
    [TestCase(true)]
    public void An_Index_Of_A_Foreign_Key_Is_Replaced(bool byDiff)
    {
        this.Db.Execute("CREATE TABLE yaf_Own (ID INT PRIMARY KEY)");
        this.Db.Execute("CREATE TABLE yaf_Link (ID INT PRIMARY KEY, OwnID INT NOT NULL, Pos INT NOT NULL, INDEX idx_link_ownid (OwnID, Pos), FOREIGN KEY (OwnID) REFERENCES yaf_Own (ID))");

        if (byDiff)
        {
            this.Db.Execute(this.Db.GetSchemaDiff<Link>().Single(change => change.Type == YAF.Orm.Schemas.SchemaChangeType.AlterIndex).Sql!);
        }
        else
        {
            Assert.That(this.Db.CreateMissingIndexes<Link>(), Is.EqualTo(new[] { "idx_link_ownid" }));
        }

        Assert.That(this.Db.GetIndexes<Link>().Single(index => !index.IsPrimaryKey).Columns, Is.EqualTo(new[] { "OwnID" }));
    }

    private class Own
    {
        [PrimaryKey]
        public int ID { get; set; }
    }

    private class Link
    {
        [PrimaryKey]
        public int ID { get; set; }

        [Index]
        [References(typeof(Own))]
        public int OwnID { get; set; }

        public int Pos { get; set; }
    }

    /// <summary>
    /// The server reports ? for each character that is not in the basic plane, and it escapes the quotes of an expression.
    /// </summary>
    [Test]
    public void AlterColumn_Keeps_Defaults()
    {
        this.Db.Execute(
            """
            CREATE TABLE yaf_Mood (ID INT PRIMARY KEY, Face VARCHAR(50) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci NULL DEFAULT 'a😀',
              Words VARCHAR(50) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci NULL DEFAULT (CONCAT('it''s', '\\', '"b"')))
            """);

        Assert.That(this.Db.GetSchemaDiff<Mood>().Where(change => change.Name == "Face").Select(change => change.Type), Is.EqualTo(new[] { YAF.Orm.Schemas.SchemaChangeType.AlterColumn }));
        this.Db.AlterColumn<Mood>(x => x.Face);
        this.Db.AlterColumn<Mood>(x => x.Words);
        this.Db.Execute("INSERT INTO yaf_Mood (ID) VALUES (1)");

        var mood = this.Db.Single<Mood>()!;
        Assert.That((mood.Face, mood.Words), Is.EqualTo(("a😀", "it's\\\"b\"")));
    }

    private class Mood
    {
        [PrimaryKey]
        public int ID { get; set; }

        [Default("a😀")]
        [StringLength(100)]
        public string? Face { get; set; }

        [StringLength(100)]
        public string? Words { get; set; }
    }

    [Test]
    public void A_Default_With_Lost_Characters_Is_Not_Changed()
    {
        this.Db.Execute("CREATE TABLE yaf_Mood (ID INT PRIMARY KEY, Face VARCHAR(50) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci NULL DEFAULT 'b😀', Words VARCHAR(100) NULL)");

        Assert.That(this.Db.GetSchemaDiff<Mood>().Single(change => change.Name == "Face" && change.Type == YAF.Orm.Schemas.SchemaChangeType.AlterColumn).Sql, Is.Null);
        Assert.That(() => this.Db.AlterColumn<Mood>(x => x.Face), Throws.TypeOf<NotSupportedException>().With.Message.Contains("yaf_Mood.Face"));
    }
}
