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
}
