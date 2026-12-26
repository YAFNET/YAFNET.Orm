// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Linq;
using System.Reflection;

using NUnit.Framework;

using YAF.Orm.Attributes;
using YAF.Orm.MySql;
using YAF.Orm.PostgreSQL;
using YAF.Orm.Sqlite;
using YAF.Orm.SqlServer;

namespace YAF.Orm.Tests;

/// <summary>
/// The SQL of a table needs no database.
/// </summary>
[TestFixture]
public class CreateTableTests
{
    [Test]
    public void All_Types_Constraints_And_Indexes()
    {
        Check.Sql(
            dialect => dialect.Schema.GetCreateTableSql<Item>(),
            string.Empty,
            sqlServer: Text(
                """
                CREATE TABLE [dbo].[yaf_Item] (
                  [ItemID] INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
                  [OwnerID] INT NOT NULL,
                  [Name] NVARCHAR(50) NOT NULL,
                  [Note] NVARCHAR(100) NULL,
                  [Text] NVARCHAR(MAX) NULL,
                  [Other] NVARCHAR(4000) NULL,
                  [Points] INT NOT NULL DEFAULT ((5)),
                  [IsOn] BIT NOT NULL DEFAULT ((1)),
                  [IsOpen] BIT NULL,
                  [Created] DATETIME NOT NULL,
                  [Changed] DATETIME NULL,
                  [Key] UNIQUEIDENTIFIER NULL,
                  [Data] VARBINARY(MAX) NULL,
                  [Price] DECIMAL(38,10) NULL,
                  [Rate] FLOAT NULL,
                  [Size] BIGINT NULL,
                  [Small] INT NOT NULL,
                  [Code] NVARCHAR(20) NOT NULL DEFAULT (N'it''s'),
                  [Title] NVARCHAR(20) NOT NULL,
                  CONSTRAINT [UC_yaf_Item_OwnerID_Name] UNIQUE ([OwnerID], [Name]),
                  CONSTRAINT [FK_yaf_Item_yaf_Owner_OwnerID] FOREIGN KEY ([OwnerID]) REFERENCES [dbo].[yaf_Owner] ([OwnerID])
                );
                CREATE INDEX [idx_item_ownerid] ON [dbo].[yaf_Item] ([OwnerID]);
                CREATE UNIQUE INDEX [uidx_item_code] ON [dbo].[yaf_Item] ([Code])
                """),
            mySql: Text(
                """
                CREATE TABLE [yaf_Item] (
                  [ItemID] INT(11) NOT NULL AUTO_INCREMENT PRIMARY KEY,
                  [OwnerID] INT(11) NOT NULL,
                  [Name] VARCHAR(50) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci NOT NULL,
                  [Note] VARCHAR(100) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci NULL,
                  [Text] LONGTEXT CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci NULL,
                  [Other] VARCHAR(255) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci NULL,
                  [Points] INT(11) NOT NULL DEFAULT 5,
                  [IsOn] TINYINT(1) NOT NULL DEFAULT 1,
                  [IsOpen] TINYINT(1) NULL,
                  [Created] DATETIME NOT NULL,
                  [Changed] DATETIME NULL,
                  [Key] CHAR(36) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci NULL,
                  [Data] BLOB NULL,
                  [Price] DECIMAL(38,10) NULL,
                  [Rate] DOUBLE NULL,
                  [Size] BIGINT(20) NULL,
                  [Small] INT(11) NOT NULL,
                  [Code] VARCHAR(20) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci NOT NULL DEFAULT 'it''s',
                  [Title] VARCHAR(20) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci NOT NULL,
                  CONSTRAINT [UC_yaf_Item_OwnerID_Name] UNIQUE ([OwnerID], [Name]),
                  CONSTRAINT [FK_yaf_Item_yaf_Owner_OwnerID] FOREIGN KEY ([OwnerID]) REFERENCES [yaf_Owner] ([OwnerID]),
                  INDEX [idx_item_ownerid] ([OwnerID]),
                  UNIQUE INDEX [uidx_item_code] ([Code])
                )
                """),
            postgreSql: Text(
                """
                CREATE TABLE [yaf_Item] (
                  [ItemID] SERIAL NOT NULL PRIMARY KEY,
                  [OwnerID] INTEGER NOT NULL,
                  [Name] CHARACTER VARYING(50) NOT NULL,
                  [Note] CHARACTER VARYING(100) NULL,
                  [Text] TEXT NULL,
                  [Other] TEXT NULL,
                  [Points] INTEGER NOT NULL DEFAULT 5,
                  [IsOn] BOOLEAN NOT NULL DEFAULT TRUE,
                  [IsOpen] BOOLEAN NULL,
                  [Created] TIMESTAMP WITHOUT TIME ZONE NOT NULL,
                  [Changed] TIMESTAMP WITHOUT TIME ZONE NULL,
                  [Key] UUID NULL,
                  [Data] BYTEA NULL,
                  [Price] NUMERIC(38,10) NULL,
                  [Rate] DOUBLE PRECISION NULL,
                  [Size] BIGINT NULL,
                  [Small] INTEGER NOT NULL,
                  [Code] CHARACTER VARYING(20) NOT NULL DEFAULT 'it''s',
                  [Title] CHARACTER VARYING(20) NOT NULL,
                  CONSTRAINT [uc_yaf_item_ownerid_name] UNIQUE ([OwnerID], [Name]),
                  CONSTRAINT [FK_yaf_Item_yaf_Owner_OwnerID] FOREIGN KEY ([OwnerID]) REFERENCES [yaf_Owner] ([OwnerID])
                );
                CREATE INDEX [idx_item_ownerid] ON [yaf_Item] ([OwnerID]);
                CREATE UNIQUE INDEX [uidx_item_code] ON [yaf_Item] ([Code])
                """),
            sqlite: Text(
                """
                CREATE TABLE [yaf_Item] (
                  [ItemID] INTEGER PRIMARY KEY AUTOINCREMENT,
                  [OwnerID] INTEGER NOT NULL,
                  [Name] NVARCHAR(50) NOT NULL,
                  [Note] NVARCHAR(100) NULL,
                  [Text] NVARCHAR(1000000) NULL,
                  [Other] NVARCHAR(8000) NULL,
                  [Points] INTEGER NOT NULL DEFAULT 5,
                  [IsOn] INTEGER NOT NULL DEFAULT 1,
                  [IsOpen] INTEGER NULL,
                  [Created] VARCHAR(8000) NOT NULL,
                  [Changed] VARCHAR(8000) NULL,
                  [Key] CHAR(36) NULL,
                  [Data] BLOB NULL,
                  [Price] DECIMAL(38,10) NULL,
                  [Rate] DOUBLE NULL,
                  [Size] INTEGER NULL,
                  [Small] INTEGER NOT NULL,
                  [Code] NVARCHAR(20) NOT NULL DEFAULT 'it''s',
                  [Title] NVARCHAR(20) NOT NULL,
                  CONSTRAINT [UC_yaf_Item_OwnerID_Name] UNIQUE ([OwnerID], [Name]),
                  CONSTRAINT [FK_yaf_Item_yaf_Owner_OwnerID] FOREIGN KEY ([OwnerID]) REFERENCES [yaf_Owner] ([OwnerID])
                );
                CREATE INDEX [idx_item_ownerid] ON [yaf_Item] ([OwnerID]);
                CREATE UNIQUE INDEX [uidx_item_code] ON [yaf_Item] ([Code])
                """));
    }

    [Test]
    public void Composite_Key_And_Rule_For_Deleted_Rows()
    {
        Check.Sql(
            dialect => dialect.Schema.GetCreateTableSql(typeof(ItemLink)),
            string.Empty,
            sqlServer: Text(
                """
                CREATE TABLE [dbo].[yaf_ItemLink] (
                  [ItemID] INT NOT NULL,
                  [OwnerID] INT NOT NULL,
                  [Position] INT NOT NULL,
                  CONSTRAINT [PK_yaf_ItemLink] PRIMARY KEY ([ItemID], [OwnerID]),
                  CONSTRAINT [FK_yaf_ItemLink_yaf_Item_ItemID] FOREIGN KEY ([ItemID]) REFERENCES [dbo].[yaf_Item] ([ItemID]) ON DELETE CASCADE,
                  CONSTRAINT [FK_yaf_ItemLink_yaf_Owner_OwnerID] FOREIGN KEY ([OwnerID]) REFERENCES [dbo].[yaf_Owner] ([OwnerID])
                );
                CREATE INDEX [idx_itemlink_position] ON [dbo].[yaf_ItemLink] ([Position])
                """),
            mySql: Text(
                """
                CREATE TABLE [yaf_ItemLink] (
                  [ItemID] INT(11) NOT NULL,
                  [OwnerID] INT(11) NOT NULL,
                  [Position] INT(11) NOT NULL,
                  CONSTRAINT [PK_yaf_ItemLink] PRIMARY KEY ([ItemID], [OwnerID]),
                  CONSTRAINT [FK_yaf_ItemLink_yaf_Item_ItemID] FOREIGN KEY ([ItemID]) REFERENCES [yaf_Item] ([ItemID]) ON DELETE CASCADE,
                  CONSTRAINT [FK_yaf_ItemLink_yaf_Owner_OwnerID] FOREIGN KEY ([OwnerID]) REFERENCES [yaf_Owner] ([OwnerID]),
                  INDEX [idx_itemlink_position] ([Position])
                )
                """),
            postgreSql: Text(
                """
                CREATE TABLE [yaf_ItemLink] (
                  [ItemID] INTEGER NOT NULL,
                  [OwnerID] INTEGER NOT NULL,
                  [Position] INTEGER NOT NULL,
                  CONSTRAINT [yaf_itemlink_pkey] PRIMARY KEY ([ItemID], [OwnerID]),
                  CONSTRAINT [FK_yaf_ItemLink_yaf_Item_ItemID] FOREIGN KEY ([ItemID]) REFERENCES [yaf_Item] ([ItemID]) ON DELETE CASCADE,
                  CONSTRAINT [FK_yaf_ItemLink_yaf_Owner_OwnerID] FOREIGN KEY ([OwnerID]) REFERENCES [yaf_Owner] ([OwnerID])
                );
                CREATE INDEX [idx_itemlink_position] ON [yaf_ItemLink] ([Position])
                """),
            sqlite: Text(
                """
                CREATE TABLE [yaf_ItemLink] (
                  [ItemID] INTEGER NOT NULL,
                  [OwnerID] INTEGER NOT NULL,
                  [Position] INTEGER NOT NULL,
                  CONSTRAINT [YAF_ITEMLINK_PK] PRIMARY KEY ([ItemID], [OwnerID]),
                  CONSTRAINT [FK_yaf_ItemLink_yaf_Item_ItemID] FOREIGN KEY ([ItemID]) REFERENCES [yaf_Item] ([ItemID]) ON DELETE CASCADE,
                  CONSTRAINT [FK_yaf_ItemLink_yaf_Owner_OwnerID] FOREIGN KEY ([OwnerID]) REFERENCES [yaf_Owner] ([OwnerID])
                );
                CREATE INDEX [idx_itemlink_position] ON [yaf_ItemLink] ([Position])
                """));
    }

    [Test]
    public void A_Column_Can_Have_Another_Type_In_One_Database()
    {
        Assert.That(Column<OtherType>(Check.MySql, "Data"), Is.EqualTo("LONGBLOB"));
        Assert.That(Column<OtherType>(Check.SqlServer, "Data"), Is.EqualTo("VARBINARY(MAX)"));
        Assert.That(Column<OtherType>(Check.MySql, "Description"), Is.EqualTo("TEXT"));
        Assert.That(Column<OtherType>(Check.MySql, "Small"), Is.EqualTo("SMALLINT(6)"), "MySQL 8 reports no length, MariaDB does");
        Assert.That(Column<OtherType>(Check.MySql, "Tiny"), Is.EqualTo("TINYINT(4)"));
        Assert.That(Check.MySql.Schema.GetCreateTableSql<OtherType>(), Does.Contain("`Description` TEXT CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci NULL"));
    }

    [Test]
    public void Enums_Are_Numbers_Or_Texts()
    {
        Assert.That(Check.All.Select(dialect => Column<WithEnums>(dialect, "Number")), Is.EqualTo(new[] { "INT", "INT(11)", "INTEGER", "INTEGER" }));
        Assert.That(
            Check.All.Select(dialect => Column<WithEnums>(dialect, "Text")),
            Is.EqualTo(new[] { "NVARCHAR(20)", "VARCHAR(20)", "CHARACTER VARYING(20)", "NVARCHAR(20)" }));
    }

    [Test]
    public void Defaults_Of_All_Types()
    {
        Check.Sql(
            dialect => string.Join("; ", dialect.Schema.DefineTable(typeof(WithDefaults)).Columns.Skip(1).Select(column => column.Default ?? "-")),
            string.Empty,
            sqlServer: @"((-1)); ((1.5)); (N'a\b'); ('2001-02-03T04:05:06.000'); NULL",
            mySql: @"-1; 1.5; 'a\\b'; '2001-02-03 04:05:06'; NULL",
            postgreSql: @"-1; 1.5; 'a\b'; '2001-02-03 04:05:06'; NULL",
            sqlite: @"-1; 1.5; 'a\b'; '2001-02-03 04:05:06Z'; NULL");
    }

    /// <summary>
    /// Old tables have it like this. The methods that find a row by its key do not use it.
    /// </summary>
    [Test]
    public void The_Default_Of_A_Decimal()
    {
        Check.Sql(dialect => dialect.Schema.DefineTable(typeof(WithExactDefault)).Columns[1].Default!, "1.50", sqlServer: "((1.50))");
    }

    /// <summary>
    /// The method is protected, the attribute can't have bytes.
    /// </summary>
    [Test]
    public void The_Default_Of_Bytes()
    {
        Check.Sql(
            dialect => (string)dialect.Schema.GetType().GetMethod("FormatDefault", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(dialect.Schema, [new byte[] { 1, 255 }])!,
            "X'01FF'",
            sqlServer: "(0x01FF)",
            postgreSql: @"'\x01FF'");
    }

    /// <summary>
    /// The method is protected, a model can't have such a property.
    /// </summary>
    [Test]
    public void An_Unknown_Type_Has_No_Column_Type()
    {
        foreach (var schema in Check.All.Concat(Drivers.All.Select(driver => driver.CreateDialect())).Select(dialect => dialect.Schema))
        {
            var method = schema.GetType().GetMethod("GetColumnType", BindingFlags.Instance | BindingFlags.NonPublic)!;

            Assert.That(method.Invoke(schema, [typeof(int)]), Is.Not.Null, schema.GetType().FullName);
            Assert.That(method.Invoke(schema, [typeof(Version)]), Is.Null, schema.GetType().FullName);
        }
    }

    [Test]
    public void Without_A_Key_The_First_Column_Is_The_Key()
    {
        Check.Sql(
            dialect => dialect.Schema.GetCreateTableSql<WithoutKey>().Split('\n')[1].Trim(' ', ','),
            string.Empty,
            sqlServer: "[UserId] INT NOT NULL PRIMARY KEY",
            mySql: "[UserId] INT(11) NOT NULL PRIMARY KEY",
            postgreSql: "[UserId] INTEGER NOT NULL PRIMARY KEY",
            sqlite: "[UserId] INTEGER PRIMARY KEY");
    }

    [Test]
    public void Names_With_Quote_Characters_Are_Quoted()
    {
        var naming = new TestNaming("a]b") { Prefix = "x]`\"'" };
        var plain = new TestNaming(null) { Prefix = "x]`\"'" };

        Assert.Multiple(() =>
        {
            Assert.That(
                new SqlServerDialect(new DialectOptions { Naming = naming }).Schema.GetCreateTableSql<Owner>(),
                Does.StartWith("CREATE TABLE [a]]b].[x]]`\"'Owner] ("));
            Assert.That(
                new PostgreSqlDialect(new DialectOptions { Naming = naming }).Schema.GetCreateTableSql<Owner>(),
                Does.StartWith("CREATE TABLE \"a]b\".\"x]`\"\"'Owner\" ("));
            Assert.That(
                new MySqlDialect(new DialectOptions { Naming = plain }).Schema.GetCreateTableSql<Owner>(),
                Does.StartWith("CREATE TABLE `x]``\"'Owner` ("));
            Assert.That(
                new SqliteDialect(new DialectOptions { Naming = plain }).Schema.GetCreateTableSql<Item>(),
                Does.Contain("CONSTRAINT \"FK_x]`\"\"'Item_x]`\"\"'Owner_OwnerID\" FOREIGN KEY (\"OwnerID\") REFERENCES \"x]`\"\"'Owner\" (\"OwnerID\")"));
        });
    }

    [Test]
    public void The_Name_Of_A_Table_Must_Fit()
    {
        var exception = Assert.Throws<ArgumentException>(() =>
            new PostgreSqlDialect(new DialectOptions { Naming = new TestNaming(null) { Prefix = new string('ä', 30) } }).Schema.GetCreateTableSql<Owner>());

        Assert.That(exception!.Message, Does.Contain("too long, PostgreSQL allows 63"));
        Assert.DoesNotThrow(() => new MySqlDialect(new DialectOptions { Naming = new TestNaming(null) { Prefix = new string('ä', 59) } }).Schema.GetCreateTableSql<Owner>());
        Assert.Throws<ArgumentException>(() =>
            new MySqlDialect(new DialectOptions { Naming = new TestNaming(null) { Prefix = new string('ä', 60) } }).Schema.GetCreateTableSql<Owner>());
    }

    /// <summary>
    /// PostgreSQL would cut off the names, and two of them would be the same.
    /// </summary>
    [Test]
    public void Long_Names_Of_Constraints_Get_A_Hash()
    {
        foreach (var dialect in new Dialect[]
                 {
                     new SqlServerDialect(new DialectOptions { Naming = new TestNaming(null) { Prefix = new string('p', 100) } }),
                     new MySqlDialect(new DialectOptions { Naming = new TestNaming(null) { Prefix = new string('p', 50) } }),
                     new PostgreSqlDialect(new DialectOptions { Naming = new TestNaming(null) { Prefix = new string('ä', 25) } })
                 })
        {
            var table = dialect.Schema.DefineTable(typeof(ItemLink));
            var names = table.ForeignKeys.Select(key => key.Name).ToList();

            Assert.Multiple(() =>
            {
                Assert.That(names, Is.Unique);
                Assert.That(names, Has.All.Matches("_[0-9a-f]{8}$"));
                Assert.That(names.Select(dialect.Schema.MeasureName), Has.All.LessThanOrEqualTo(dialect.Schema.MaxNameLength));
                Assert.That(dialect.Schema.DefineTable(typeof(ItemLink)).ForeignKeys.Select(key => key.Name), Is.EqualTo(names));
            });
        }
    }

    [Test]
    public void Errors_Of_The_Model()
    {
        Assert.Multiple(() =>
        {
            Assert.That(() => Check.Sqlite.Schema.GetCreateTableSql<WrongRule>(), Throws.ArgumentException.With.Message.Contains("'DELETE' is no rule"));
            Assert.That(() => Check.Sqlite.Schema.GetCreateTableSql<WithoutName>(), Throws.ArgumentException.With.Message.Contains("is empty"));
            Assert.That(() => Check.Sqlite.Schema.GetCreateTableSql<ToCompositeKey>(), Throws.InvalidOperationException.With.Message.Contains("has 2 columns"));
            Assert.That(
                () => new SqliteDialect(new DialectOptions { Naming = new TestNaming("dbo") }).Schema.GetCreateTableSql<Owner>(),
                Throws.TypeOf<NotSupportedException>().With.Message.Contains("can't have a schema in SQLite"));
            Assert.That(() => new FakeDialect().Schema, Throws.TypeOf<NotSupportedException>());
        });
    }

    private static string Column<T>(Dialect dialect, string name)
    {
        return dialect.Schema.DefineTable(typeof(T)).Columns.Single(column => column.Name == name).Type;
    }

    /// <summary>
    /// The line breaks of the source file can be those of Windows.
    /// </summary>
    private static string Text(string sql)
    {
        return sql.Replace("\r", string.Empty);
    }

    private class OtherType
    {
        public int ID { get; set; }

        [ColumnType(DatabaseKind.MySql, "LONGBLOB")]
        public byte[]? Data { get; set; }

        [ColumnType(DatabaseKind.MySql, "text")]
        public string? Description { get; set; }

        [ColumnType(DatabaseKind.MySql, "smallint")]
        public short Small { get; set; }

        [ColumnType(DatabaseKind.MySql, "tinyint")]
        public byte Tiny { get; set; }
    }

    private class WithEnums
    {
        public int ID { get; set; }

        public DayOfWeek Number { get; set; }

        [EnumAsText]
        [StringLength(20)]
        public DayOfWeek? Text { get; set; }
    }

    private class WithDefaults
    {
        public int ID { get; set; }

        [Default(-1)]
        public int Number { get; set; }

        [Default(1.5)]
        public double Fraction { get; set; }

        [Default(@"a\b")]
        public string? Text { get; set; }

        [Default(typeof(DateTime), "2001-02-03 04:05:06")]
        public DateTime Date { get; set; }

        [Default(null)]
        public int? Nothing { get; set; }
    }

    private class WithExactDefault
    {
        public int ID { get; set; }

        [Default(typeof(decimal), "1.50")]
        public decimal Price { get; set; }
    }

    private class WithoutName
    {
        public int ID { get; set; }

        [Alias("")]
        public int Number { get; set; }
    }

    private class WithoutKey
    {
        public int UserId { get; set; }

        public string? ClaimType { get; set; }
    }

    private class WrongRule
    {
        public int ID { get; set; }

        [ForeignKey(typeof(Owner), OnDelete = "DELETE")]
        public int OwnerID { get; set; }
    }

    private class ToCompositeKey
    {
        public int ID { get; set; }

        [References(typeof(ItemLink))]
        public int LinkID { get; set; }
    }
}
