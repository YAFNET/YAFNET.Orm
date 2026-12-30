// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Linq;
using System.Threading;

using NUnit.Framework;

using YAF.Orm.Attributes;

namespace YAF.Orm.Tests;

/// <summary>
/// SQLite creates a table again to change it. No row and no other object may be lost.
/// </summary>
[TestFixtureSource(typeof(Drivers), nameof(Drivers.Fixtures))]
public class RebuildTableTests(TestDriver driver) : SchemaTest(driver)
{
    [SetUp]
    public void CreateTables()
    {
        this.Db.Execute("PRAGMA foreign_keys = ON");
        this.Db.Execute(
            """
            CREATE TABLE "yaf_Owner" ("OwnerID" INTEGER PRIMARY KEY AUTOINCREMENT, "Name" NVARCHAR(50) NOT NULL);
            CREATE TABLE "yaf_Node" ("NodeID" INTEGER PRIMARY KEY AUTOINCREMENT, "ParentID" INTEGER NULL, "OwnerID" INTEGER NOT NULL, "Name" NVARCHAR(20) NULL, "Old" INTEGER NULL,
              CONSTRAINT "UC_x" UNIQUE ("Name"),
              FOREIGN KEY ("ParentID") REFERENCES "yaf_Node" ("NodeID") ON DELETE CASCADE);
            CREATE TABLE "yaf_Child" ("ID" INTEGER PRIMARY KEY, "NodeID" INTEGER NULL REFERENCES "yaf_Node" ("NodeID") ON DELETE CASCADE);
            CREATE INDEX "IX_own" ON "yaf_Node" ("Name") WHERE "OwnerID" > 0;
            CREATE INDEX "IX_old" ON "yaf_Node" ("Old");
            CREATE TABLE "Log" ("Text" TEXT);
            CREATE TRIGGER "TR_node" AFTER INSERT ON "yaf_Node" BEGIN INSERT INTO "Log" VALUES (NEW."Name"); END;
            CREATE VIEW "yaf_NodeView" AS SELECT "NodeID" FROM "yaf_Node";
            INSERT INTO "yaf_Owner" ("Name") VALUES ('a');
            INSERT INTO "yaf_Node" ("ParentID", "OwnerID", "Name", "Old") VALUES (NULL, 1, 'root', 1), (1, 1, 'child', 2), (1, 1, 'deleted', 3);
            DELETE FROM "yaf_Node" WHERE "NodeID" = 3;
            INSERT INTO "yaf_Child" VALUES (1, 1), (2, 2);
            DELETE FROM "Log";
            """);
    }

    [TearDown]
    public void CheckSettings()
    {
        if (this.Db != null)
        {
            Assert.That(this.Db.Scalar<int>("PRAGMA foreign_keys"), Is.EqualTo(1));
            Assert.That(this.Db.Scalar<int>("PRAGMA legacy_alter_table"), Is.Zero);
        }
    }

    [Test]
    public void Rows_References_Indexes_Triggers_And_Views_Stay()
    {
        this.Db.RebuildTable<Node>(true);

        Assert.That(this.Diff(typeof(Node)), Is.EqualTo(new[] { "IndexNotInModel: Index IX_own of yaf_Node isn't in Node: (Name) WHERE \"OwnerID\" > 0. It's kept, it can be an index of the owner of the database" }));
        Assert.That(this.Db.Select<Node>().Select(node => (node.ID, node.ParentID, node.Name, node.Title, node.Points)), Is.EqualTo(new[] { (1, (int?)null, "root", string.Empty, 5), (2, 1, "child", string.Empty, 5) }));
        Assert.That(this.Db.Scalar<int>("SELECT COUNT(*) FROM \"yaf_Child\""), Is.EqualTo(2));
        Assert.That(this.Db.Scalar<int>("SELECT COUNT(*) FROM \"yaf_NodeView\""), Is.EqualTo(2));
        Assert.That(this.Db.Scalar<int>("SELECT COUNT(*) FROM \"Log\""), Is.Zero);
        Assert.That(this.Db.Column<string>("SELECT sql FROM sqlite_master WHERE sql LIKE '%yaform%'"), Is.Empty);
        Assert.That(this.Db.Scalar<string>("SELECT sql FROM sqlite_master WHERE name = 'IX_own'"), Does.Contain("WHERE \"OwnerID\" > 0"));

        // the key of the deleted row is not used again, and the trigger works
        Assert.That(this.Db.Insert(new Node { OwnerID = 1, ParentID = 2, Name = "root" }, true), Is.EqualTo(4));
        Assert.That(this.Db.Scalar<int>("SELECT COUNT(*) FROM \"Log\""), Is.EqualTo(1));

        // the foreign keys to and from the table work
        Assert.That(() => this.Db.Insert(new Node { OwnerID = 9 }), Throws.InstanceOf<Exception>());
        this.Db.Execute("DELETE FROM \"yaf_Node\" WHERE \"NodeID\" = 1");
        Assert.That(this.Db.Select<Node>(), Is.Empty);
        Assert.That(this.Db.Scalar<int>("SELECT COUNT(*) FROM \"yaf_Child\""), Is.Zero);
    }

    [Test]
    public void The_Last_Key_Of_An_Empty_Table_Stays()
    {
        this.Db.Execute("DELETE FROM \"yaf_Node\"");
        this.Db.RebuildTable<Node>(true);

        Assert.That(this.Db.Insert(new Node { OwnerID = 1 }, true), Is.EqualTo(4));
    }

    [Test]
    public void Columns_Are_Not_Lost_Without_Being_Asked_For()
    {
        Assert.That(() => this.Db.RebuildTable<Node>(), Throws.InvalidOperationException.With.Message.Contains("not in Node: Old"));
        Assert.That(() => this.Db.RebuildTable<ItemLink>(), Throws.InvalidOperationException.With.Message.Contains("not in the database"));
        Assert.That(this.Db.Scalar<int>("SELECT SUM(\"Old\") FROM \"yaf_Node\""), Is.EqualTo(3));
    }

    [Test]
    public void An_Error_Changes_Nothing()
    {
        var before = this.Db.Column<string>("SELECT sql FROM sqlite_master ORDER BY name");

        // the first row has no parent
        Assert.That(() => this.Db.RebuildTable<NodeWithRequiredParent>(true), Throws.InstanceOf<Exception>());

        // there is no owner 1
        this.Db.Execute("PRAGMA foreign_keys = OFF; DELETE FROM \"yaf_Owner\"; PRAGMA foreign_keys = ON");
        Assert.That(() => this.Db.RebuildTable<Node>(true), Throws.InvalidOperationException.With.Message.Contains("foreign keys do not allow all rows"));

        Assert.That(this.Db.Column<string>("SELECT sql FROM sqlite_master ORDER BY name"), Is.EqualTo(before));
        Assert.That(this.Db.Scalar<int>("SELECT COUNT(*) FROM \"yaf_Child\""), Is.EqualTo(2));
    }

    [Test]
    public void In_An_Open_Transaction()
    {
        using (this.Db.BeginTransaction())
        {
            Assert.That(() => this.Db.RebuildTable<Node>(true), Throws.InvalidOperationException.With.Message.Contains("foreign keys to it from"));
            Assert.That(this.Db.Scalar<int>("SELECT COUNT(*) FROM \"yaf_Child\""), Is.EqualTo(2));
        }

        this.Db.Execute("PRAGMA foreign_keys = OFF");

        using (var transaction = this.Db.BeginTransaction())
        {
            this.Db.RebuildTable<Node>(true);
            transaction.Rollback();
        }

        Assert.That(this.Db.ColumnExists<Node>("Old"), Is.True);

        using (var transaction = this.Db.BeginTransaction())
        {
            this.Db.RebuildTable<Node>(true);
            transaction.Commit();
        }

        this.Db.Execute("PRAGMA foreign_keys = ON");
        Assert.That(this.Db.ColumnExists<Node>("Old"), Is.False);
        Assert.That(this.Db.Scalar<int>("SELECT COUNT(*) FROM \"yaf_Child\""), Is.EqualTo(2));
    }

    /// <summary>
    /// The foreign keys only prevent it for a table that others refer to.
    /// </summary>
    [Test]
    public void A_Table_Without_References_In_An_Open_Transaction()
    {
        using (var transaction = this.Db.BeginTransaction())
        {
            this.Db.RebuildTable<Owner>();
            transaction.Commit();
        }

        Assert.That(this.Db.Single<Owner>()!.Name, Is.EqualTo("a"));
        Assert.That(this.Diff(typeof(Owner)), Is.Empty);
    }

    /// <summary>
    /// The new table refers to the old one until it has its name, so deleting the old one would change the copied rows.
    /// </summary>
    [Test]
    public void A_New_Foreign_Key_To_The_Same_Table_In_An_Open_Transaction()
    {
        this.Db.Execute(
            """
            CREATE TABLE "yaf_Tree" ("ID" INTEGER PRIMARY KEY, "ParentID" INTEGER NULL);
            INSERT INTO "yaf_Tree" VALUES (1, NULL), (2, 1), (3, 2);
            """);

        using (var transaction = this.Db.BeginTransaction())
        {
            Assert.That(() => this.Db.RebuildTable<TreeWithCascade>(), Throws.InvalidOperationException.With.Message.Contains("foreign keys to it from yaf_Tree"));
            Assert.That(() => this.Db.RebuildTable<TreeWithSetNull>(), Throws.InvalidOperationException.With.Message.Contains("foreign keys to it from yaf_Tree"));
            transaction.Commit();
        }

        Assert.That(this.Db.Column<int?>("SELECT \"ParentID\" FROM \"yaf_Tree\" ORDER BY \"ID\""), Is.EqualTo(new int?[] { null, 1, 2 }));

        this.Db.RebuildTable<TreeWithCascade>();
        Assert.That(this.Db.Column<int?>("SELECT \"ParentID\" FROM \"yaf_Tree\" ORDER BY \"ID\""), Is.EqualTo(new int?[] { null, 1, 2 }));
        Assert.That(this.Diff(typeof(TreeWithCascade)), Is.Empty);
    }

    /// <summary>
    /// Without a rule for deleted rows SQLite changes none, and rows without a parent are no problem.
    /// </summary>
    [Test]
    public void A_New_Foreign_Key_Without_A_Rule_In_An_Open_Transaction()
    {
        this.Db.Execute("CREATE TABLE \"yaf_Tree\" (\"ID\" INTEGER PRIMARY KEY, \"ParentID\" INTEGER NULL); INSERT INTO \"yaf_Tree\" VALUES (1, NULL), (2, NULL)");

        using (var transaction = this.Db.BeginTransaction())
        {
            this.Db.RebuildTable<Tree>();
            transaction.Commit();
        }

        Assert.That(this.Db.Count<Tree>(), Is.EqualTo(2));
        Assert.That(this.Diff(typeof(Tree)), Is.Empty);
    }

    /// <summary>
    /// The model knows nothing about checks, collations and expressions, they are read from the CREATE TABLE.
    /// </summary>
    [Test]
    public void Checks_Collations_And_Generated_Columns_Stay()
    {
        this.Db.Execute(
            """
            CREATE TABLE [yaf_Score] ( -- a comment, with a ( and CHECK (0)
              "ID" INTEGER PRIMARY KEY,
              Name VARCHAR(20) COLLATE NOCASE NULL CONSTRAINT "a ""b"" c" CHECK (length(Name) > 1 AND Name <> 'it''s ) CHECK (') /* COLLATE x */,
              `Points` INTEGER NOT NULL DEFAULT (1 + 1) CHECK("Points" >= 0 -- not )
                ),
              "Total" INTEGER GENERATED ALWAYS AS ("Points" * 2) STORED,
              Half INTEGER NOT NULL AS (Points / 2),
              CHECK (Points <> 13) CONSTRAINT c CHECK (Points < 100)
            );
            CREATE UNIQUE INDEX IX_name ON yaf_Score (Name);
            INSERT INTO yaf_Score (ID, Name, Points) VALUES (1, 'Bob', 10);
            """);
        Assert.That(this.Db.ColumnExists<Score>("Total"), Is.True);
        Assert.That(this.Diff(typeof(Score)).Where(change => change.StartsWith("AddColumn", StringComparison.Ordinal)), Has.One.Contains("Extra"));

        this.Db.RebuildTable<Score>();
        this.Db.RebuildTable<Score>();

        Assert.That(this.Diff(typeof(Score)).Where(change => !change.StartsWith("IndexNotInModel", StringComparison.Ordinal)), Is.Empty);
        this.Db.Execute("UPDATE yaf_Score SET Points = 20");
        var row = this.Db.Single<Score>(x => x.Name == "bOB")!;
        Assert.That((row.Points, row.Total, row.Half, row.Extra), Is.EqualTo((20L, 40, 10, 5)));

        foreach (var change in new[] { "Points = -1", "Points = 13", "Points = 100", "Name = 'x'", "Name = 'it''s ) CHECK ('" })
        {
            Assert.That(() => this.Db.Execute("UPDATE yaf_Score SET " + change), Throws.InstanceOf<Exception>(), change);
        }

        Assert.That(() => this.Db.Execute("INSERT INTO yaf_Score (Name) VALUES ('bob')"), Throws.InstanceOf<Exception>(), "the index has the collation of the column");
        Assert.That(this.Db.Scalar<string>("SELECT sql FROM sqlite_master WHERE name = 'yaf_Score'"), Does.Contain("CONSTRAINT \"a \"\"b\"\" c\" CHECK").And.Contain("CONSTRAINT c CHECK"));
    }

    [Test]
    public void Names_In_Brackets()
    {
        this.Db.Execute("CREATE TABLE [yaf_Score] ([ID] INTEGER PRIMARY KEY, [Points] INTEGER NOT NULL CHECK ([Points] > 0), [Old] INTEGER CHECK ([Old] > 0)); INSERT INTO yaf_Score VALUES (1, 10, 1)");
        this.Db.RebuildTable<PlainScore>(true);

        Assert.That(this.Db.Single<PlainScore>()!.Points, Is.EqualTo(10));
        Assert.That(this.Db.Scalar<string>("SELECT sql FROM sqlite_master WHERE name = 'yaf_Score'"), Does.Contain("CHECK ([Points] > 0)").And.Not.Contain("[Old]"));
        Assert.That(() => this.Db.Execute("UPDATE yaf_Score SET Points = -1"), Throws.InstanceOf<Exception>());
    }

    /// <summary>
    /// The class that reads the statement is internal, and SQLite never stores one with an error.
    /// </summary>
    [Test]
    public void A_Statement_Without_Fitting_Parentheses()
    {
        var type = this.Database.Dialect.GetType().Assembly.GetType("YAF.Orm.Sqlite.SqliteTableText", true)!;
        var text = Activator.CreateInstance(type, "CREATE VIRTUAL TABLE a USING b");

        Assert.That(type.GetProperty("Checks")!.GetValue(text), Is.Empty);
        Assert.That(() => Activator.CreateInstance(type, "CREATE TABLE a (b CHECK (b > 0)"), Throws.InnerException.TypeOf<FormatException>());
    }

    [Test]
    public void A_Kind_Of_Constraint_That_Is_Not_Known()
    {
        this.Db.BeforeExecute = command => command.CommandText = command.CommandText.Replace("'p'", "'x'");

        Assert.That(() => this.Diff(typeof(Node)), Throws.InvalidOperationException.With.Message.Contains("'x' is not known"));
    }

    [Test]
    public void A_Generated_Column_Is_Not_Lost_Without_Being_Asked_For()
    {
        this.Db.Execute(
            """
            CREATE TABLE yaf_Score (ID INTEGER PRIMARY KEY, Points INTEGER NOT NULL, Total INTEGER AS (Points * 2) STORED, Old INTEGER NULL CHECK ("Old" > 0),
              CHECK (Points > 0 OR Old > 5), CHECK (Points < 100));
            INSERT INTO yaf_Score (ID, Points, Old) VALUES (1, 10, 1);
            """);

        Assert.That(() => this.Db.RebuildTable<PlainScore>(), Throws.InvalidOperationException.With.Message.Contains("Total, Old"));
        Assert.That(this.Db.ColumnExists<PlainScore>("Total"), Is.True);

        // the checks with a deleted column are deleted with it
        this.Db.RebuildTable<PlainScore>(true);
        Assert.That(this.Db.ColumnExists<PlainScore>("Total"), Is.False);
        this.Db.Execute("UPDATE yaf_Score SET Points = -1");
        Assert.That(() => this.Db.Execute("UPDATE yaf_Score SET Points = 100"), Throws.InstanceOf<Exception>());
    }

    /// <summary>
    /// A property without the attribute Compute is written, so its column can't stay a generated one. It keeps its values.
    /// </summary>
    [Test]
    public void A_Generated_Column_Becomes_A_Usual_One()
    {
        this.Db.Execute("CREATE TABLE yaf_Score (ID INTEGER PRIMARY KEY, Points INTEGER AS (ID * 2) STORED); INSERT INTO yaf_Score (ID) VALUES (5)");

        this.Db.RebuildTable<PlainScore>();

        Assert.That(this.Db.Single<PlainScore>()!.Points, Is.EqualTo(10));
        this.Db.UpdateOnly(() => new PlainScore { Points = 3 });
        Assert.That(this.Db.Single<PlainScore>()!.Points, Is.EqualTo(3));
    }

    [Test]
    public void What_Can_Not_Be_Kept_Is_An_Error()
    {
        this.Db.Execute("CREATE TABLE yaf_Score (ID INTEGER PRIMARY KEY, Points INTEGER NOT NULL, Name TEXT, UNIQUE (Name COLLATE NOCASE))");
        var before = this.Db.Scalar<string>("SELECT sql FROM sqlite_master WHERE name = 'yaf_Score'");
        Assert.That(() => this.Db.RebuildTable<PlainScore>(true), Throws.TypeOf<NotSupportedException>().With.Message.Contains("collation"));
        Assert.That(this.Db.Scalar<string>("SELECT sql FROM sqlite_master WHERE name = 'yaf_Score'"), Is.EqualTo(before));

        this.Db.Execute("DROP TABLE yaf_Score; CREATE TABLE yaf_Score (ID INTEGER PRIMARY KEY, Points INTEGER NOT NULL, Old INTEGER, Total INTEGER AS (Old * 2), Half INTEGER, Extra INTEGER, Name TEXT)");
        Assert.That(() => this.Db.RebuildTable<Score>(true), Throws.InvalidOperationException.With.Message.Contains("Total").And.Message.Contains("Old"));
        Assert.That(this.Db.ColumnExists<Score>("Old"), Is.True);
    }

    [Test]
    public void A_Cancelled_Rebuild_Restores_The_Settings()
    {
        using var source = new CancellationTokenSource();
        this.Db.BeforeExecute = command =>
        {
            if (command.CommandText.StartsWith("DROP TABLE", StringComparison.Ordinal))
            {
                source.Cancel();
            }
        };

        Assert.That(async () => await this.Db.RebuildTableAsync<Node>(true, source.Token), Throws.InstanceOf<OperationCanceledException>());
        this.Db.BeforeExecute = null;

        Assert.That(this.Db.ColumnExists<Node>("Old"), Is.True);
        Assert.That(this.Db.Scalar<int>("SELECT COUNT(*) FROM \"yaf_Node\""), Is.EqualTo(2));
    }

    /// <summary>
    /// The setting of the connection is the one of the application.
    /// </summary>
    [Test]
    public void The_Setting_For_Old_Names_Stays()
    {
        this.Db.Execute("PRAGMA legacy_alter_table = ON");
        this.Db.RebuildTable<Node>(true);
        Assert.That(this.Db.Scalar<int>("PRAGMA legacy_alter_table"), Is.EqualTo(1));

        this.Db.Execute("PRAGMA legacy_alter_table = OFF");
    }

    /// <summary>
    /// An expression has no column. The index stays, the one with a deleted column does not.
    /// </summary>
    [Test]
    public void An_Index_With_An_Expression_Stays()
    {
        this.Db.Execute("CREATE INDEX IX_expression ON \"yaf_Node\" (lower(\"Name\"), \"OwnerID\")");
        this.Db.RebuildTable<Node>(true);

        Assert.That(this.Db.Column<string>("SELECT name FROM sqlite_master WHERE type = 'index'"), Does.Contain("IX_expression").And.Not.Contain("IX_old"));
    }

    /// <summary>
    /// SQLite only creates the table with the last keys for the first AUTOINCREMENT.
    /// </summary>
    [Test]
    public void A_Database_Without_Generated_Keys()
    {
        var connectionString = this.Driver.CreateEmptyDatabase();

        try
        {
            using var db = new Database(this.Driver.CreateDialect(), connectionString).Open();
            db.Execute("CREATE TABLE yaf_Score (ID INTEGER PRIMARY KEY, Points INTEGER NOT NULL); INSERT INTO yaf_Score VALUES (1, 10)");
            db.RebuildTable<PlainScore>();

            Assert.That(db.Single<PlainScore>()!.Points, Is.EqualTo(10));
        }
        finally
        {
            this.Driver.DeleteEmptyDatabase(connectionString);
        }
    }

    private class Node
    {
        [AutoIncrement]
        [Alias("NodeID")]
        public int ID { get; set; }

        [ForeignKey(typeof(Node), OnDelete = "CASCADE")]
        [Index]
        public int? ParentID { get; set; }

        [References(typeof(Owner))]
        public int OwnerID { get; set; }

        [StringLength(50)]
        public string? Name { get; set; }

        [Required]
        [Default("")]
        public string Title { get; set; } = string.Empty;

        [Default(5)]
        public int Points { get; set; } = 5;
    }

    [Alias("Node")]
    private class NodeWithRequiredParent
    {
        [AutoIncrement]
        [Alias("NodeID")]
        public int ID { get; set; }

        [Required]
        public int? ParentID { get; set; }
    }

    private class Score
    {
        [PrimaryKey]
        public int ID { get; set; }

        [StringLength(50)]
        public string? Name { get; set; }

        [Default(2)]
        public long Points { get; set; }

        [Compute]
        public int? Total { get; set; }

        [Compute]
        public int Half { get; set; }

        [Default(5)]
        public int Extra { get; set; }
    }

    [Alias("Score")]
    private class PlainScore
    {
        [PrimaryKey]
        public int ID { get; set; }

        public int Points { get; set; }
    }

    private class Tree
    {
        [PrimaryKey]
        public int ID { get; set; }

        [ForeignKey(typeof(Tree))]
        public int? ParentID { get; set; }
    }

    [Alias("Tree")]
    private class TreeWithCascade
    {
        [PrimaryKey]
        public int ID { get; set; }

        [ForeignKey(typeof(TreeWithCascade), OnDelete = "CASCADE")]
        public int? ParentID { get; set; }
    }

    [Alias("Tree")]
    private class TreeWithSetNull
    {
        [PrimaryKey]
        public int ID { get; set; }

        [ForeignKey(typeof(TreeWithSetNull), OnDelete = "SET NULL")]
        public int? ParentID { get; set; }
    }

    /// <summary>
    /// The transaction belongs to the application, it can go on after the error.
    /// </summary>
    [Test]
    public void An_Error_In_An_Open_Transaction_Changes_Nothing()
    {
        this.Db.Execute("CREATE TABLE \"yaf_Spot\" (\"ID\" INTEGER PRIMARY KEY, \"Name\" TEXT NULL); CREATE INDEX \"IX_spot\" ON \"yaf_Spot\" (\"Name\"); INSERT INTO \"yaf_Spot\" VALUES (1, NULL)");
        var before = this.Db.Column<string>("SELECT sql FROM sqlite_master ORDER BY name");

        using (var transaction = this.Db.BeginTransaction())
        {
            this.Db.Execute("INSERT INTO \"yaf_Spot\" VALUES (2, 'b')");
            Assert.That(() => this.Db.RebuildTable<Spot>(), Throws.Exception);
            Assert.That(this.Db.Column<string>("SELECT sql FROM sqlite_master ORDER BY name"), Is.EqualTo(before));

            this.Db.Execute("UPDATE \"yaf_Spot\" SET \"Name\" = 'a' WHERE \"ID\" = 1");
            this.Db.RebuildTable<Spot>();
            transaction.Commit();
        }

        Assert.That(this.Db.Select<Spot>().Select(x => x.Name), Is.EqualTo(new[] { "a", "b" }));
    }

    private class Spot
    {
        [PrimaryKey]
        public int ID { get; set; }

        [Required]
        public string Name { get; set; } = string.Empty;
    }
}
