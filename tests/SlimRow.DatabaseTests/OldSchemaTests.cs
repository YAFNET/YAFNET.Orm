// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System.Linq;

using NUnit.Framework;

using SlimRow.Attributes;
using SlimRow.Schemas;

namespace SlimRow.Tests;

/// <summary>
/// Tables of older versions of the application have other types, defaults and keys.
/// </summary>
[TestFixtureSource(typeof(Drivers), nameof(Drivers.Fixtures))]
public class OldSchemaTests(TestDriver driver) : SchemaTest(driver)
{
    [Test]
    public void Old_Types_Become_Those_Of_The_Model()
    {
        this.Db.CreateTable<Owner>();
        this.Db.Insert(new Owner { Name = "a" });
        this.Db.Execute(this.Select(
            """
            CREATE TABLE [dbo].[yaf_Visit] ([ID] INT IDENTITY(1,1) PRIMARY KEY, [OwnerID] INT NOT NULL, [IP] VARCHAR(39) NOT NULL, [Text] NTEXT NULL,
              [Key] NVARCHAR(36) NULL, [BoardId] INT NOT NULL, [ShowVoters] BIT NULL,
              CONSTRAINT [FK_yaf_Visit_yaf_Owner] FOREIGN KEY ([OwnerID]) REFERENCES [dbo].[yaf_Owner] ([OwnerID]) ON DELETE CASCADE);
            CREATE INDEX [IX_yaf_Visit_OwnerID] ON [dbo].[yaf_Visit] ([OwnerID])
            """,
            """
            CREATE TABLE `yaf_Visit` (`ID` INT AUTO_INCREMENT PRIMARY KEY, `OwnerID` INT NOT NULL, `IP` NVARCHAR(39) NOT NULL, `Text` TEXT CHARACTER SET utf8mb3 NULL,
              `Key` VARCHAR(36) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci NULL, `BoardId` INT NOT NULL, `ShowVoters` TINYINT(1) NULL, INDEX `IX_yaf_Visit_OwnerID` (`OwnerID`),
              CONSTRAINT `FK_yaf_Visit_yaf_Owner` FOREIGN KEY (`OwnerID`) REFERENCES `yaf_Owner` (`OwnerID`) ON DELETE CASCADE)
            """,
            """
            CREATE TABLE "yaf_Visit" ("ID" SERIAL PRIMARY KEY, "OwnerID" INTEGER NOT NULL, "IP" TEXT NOT NULL, "Text" VARCHAR(8000) NULL,
              "Key" VARCHAR(36) NULL, "BoardId" INTEGER NOT NULL, "ShowVoters" BOOLEAN NULL,
              CONSTRAINT "FK_yaf_Visit_yaf_Owner" FOREIGN KEY ("OwnerID") REFERENCES "yaf_Owner" ("OwnerID") ON DELETE CASCADE);
            CREATE INDEX "IX_yaf_Visit_OwnerID" ON "yaf_Visit" ("OwnerID")
            """,
            string.Empty));
        this.Run("INSERT INTO [yaf_Visit] ([OwnerID], [IP], [Text], [Key], [BoardId]) VALUES (1, '::1', 'text', 'key', 3)");

        var changes = this.Db.GetSchemaDiff<Visit>();
        Assert.That(changes.Select(change => change.ToString()), Is.EqualTo(new[]
        {
            "DropForeignKey: Foreign key FK_yaf_Visit_yaf_Owner of yaf_Visit isn't in Visit: (OwnerID) REFERENCES yaf_Owner (OwnerID) ON DELETE CASCADE",
            "AlterColumn: Column yaf_Visit.IP is " + this.Select(
                "VARCHAR(39) NOT NULL in the database, NVARCHAR(39) NOT NULL in Visit",
                $"VARCHAR(39) COLLATE {this.OldCollation} NOT NULL in the database, VARCHAR(39) COLLATE utf8mb4_unicode_ci NOT NULL in Visit",
                "TEXT NOT NULL in the database, CHARACTER VARYING(39) NOT NULL in Visit",
                string.Empty),
            "AlterColumn: Column yaf_Visit.Text is " + this.Select(
                "NTEXT NULL in the database, NVARCHAR(MAX) NULL in Visit",
                $"TEXT COLLATE {this.OldCollation} NULL in the database, LONGTEXT COLLATE utf8mb4_unicode_ci NULL in Visit",
                "CHARACTER VARYING(8000) NULL in the database, TEXT NULL in Visit",
                string.Empty),
            $"AlterDefault: Default of yaf_Visit.BoardId is no default in the database, DEFAULT {this.Select("((1))", "1", "1", "1")} in Visit",
            $"DropColumn: Column yaf_Visit.ShowVoters isn't in Visit: {this.Select("BIT", "TINYINT(1)", "BOOLEAN", string.Empty)} NULL",
            "AddForeignKey: Foreign key FK_yaf_Visit_yaf_Owner_OwnerID of yaf_Visit isn't in the database: (OwnerID) REFERENCES yaf_Owner (OwnerID)",
            "CreateIndex: Index idx_visit_ownerid of yaf_Visit isn't in the database",
            "IndexNotInModel: Index IX_yaf_Visit_OwnerID of yaf_Visit isn't in Visit: (OwnerID). It has the columns of idx_visit_ownerid, CreateMissingIndexes replaces it"
        }));

        using (var transaction = this.Db.BeginTransaction())
        {
            foreach (var change in changes.Where(change => change.Sql != null && change.Type != SchemaChangeType.CreateIndex))
            {
                this.Db.Execute(change.Sql!);
            }

            Assert.That(this.Db.CreateMissingIndexes<Visit>(), Is.EqualTo(new[] { "idx_visit_ownerid" }));
            Assert.That(this.Db.GetSchemaDiff<Visit>(), Is.Empty);
            transaction.Commit();
        }

        Assert.That(this.Db.Single<Visit>(), Is.EqualTo(new Visit { ID = 1, OwnerID = 1, IP = "::1", Text = "text", Key = "key", BoardId = 3 }).UsingPropertiesComparer());
    }

    /// <summary>
    /// The owner of the database can have changed a column. ALTER TABLE would remove what it does not repeat.
    /// </summary>
    [Test]
    public void Collation_And_Comment_Of_A_Changed_Column_Stay()
    {
        this.Db.Execute(this.Select(
            "CREATE TABLE [dbo].[yaf_Visitor] ([ID] INT PRIMARY KEY, [Name] NVARCHAR(10) COLLATE Latin1_General_BIN NULL, [Seen] DATETIME NULL)",
            """
            CREATE TABLE `yaf_Visitor` (`ID` INT PRIMARY KEY, `Name` VARCHAR(10) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci NULL DEFAULT 'a''\\\\b' COMMENT 'it''s',
              `Seen` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP)
            """,
            "CREATE TABLE \"yaf_Visitor\" (\"ID\" INT PRIMARY KEY, \"Name\" VARCHAR(10) COLLATE \"C\" NULL, \"Seen\" TIMESTAMP NULL)",
            string.Empty));
        var before = this.Db.GetColumns<Visitor>();

        this.Db.AlterColumn<Visitor>(x => x.Name);
        this.Db.AlterColumn<Visitor>(x => x.Seen);

        var after = this.Db.GetColumns<Visitor>();
        Assert.That(after.Select(column => (column.Collation, column.Options, column.Default)), Is.EqualTo(before.Select(column => (column.Collation, column.Options, column.Default))));
        Assert.That(after[1].Collation, Is.Not.Null);
        Assert.That(after[1].MaxLength, Is.EqualTo(20));
        Assert.That(after[2].IsNullable, Is.True);

        if (this.Kind == DatabaseKind.MySql)
        {
            Assert.That(after[1].Options, Is.EqualTo(" COMMENT 'it''s'"));
            Assert.That(after[2].Options, Is.EqualTo("on update CURRENT_TIMESTAMP").IgnoreCase.Or.EqualTo("on update current_timestamp()"));
        }
    }

    private string OldCollation => this.Driver == MySqlDriver.MySql ? "utf8mb3_general_ci" : "utf8mb3_uca1400_ai_ci";

    private class Visitor
    {
        public int ID { get; set; }

        [StringLength(20)]
        public string? Name { get; set; }

        public System.DateTime? Seen { get; set; }
    }

    private class Visit
    {
        [AutoIncrement]
        public int ID { get; set; }

        [References(typeof(Owner))]
        [Index]
        public int OwnerID { get; set; }

        [Required]
        [StringLength(39)]
        public string IP { get; set; } = string.Empty;

        [MaxText]
        public string? Text { get; set; }

        [StringLength(36)]
        public string? Key { get; set; }

        [Default(1)]
        public int BoardId { get; set; }
    }
}
