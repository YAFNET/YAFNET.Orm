// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System.Data.Common;
using System.Linq;

using NUnit.Framework;

using YAF.Orm.Attributes;

namespace YAF.Orm.Tests;

/// <summary>
/// SQLite does not report the condition of an index, it is read from the CREATE INDEX.
/// </summary>
[TestFixtureSource(typeof(Drivers), nameof(Drivers.Fixtures))]
public class SqliteIndexTests(TestDriver driver) : SchemaTest(driver)
{
    [TestCase("CREATE INDEX i ON yaf_Item (Note) WHERE Points > 1", "Points > 1")]
    [TestCase("create index i on yaf_Item (Note)where(Points > 1)", "(Points > 1)")]
    [TestCase("CREATE INDEX \"a where 'b\" ON [yaf_Item] ([Note]) WHERE Note <> ' where '", "Note <> ' where '")]
    [TestCase("CREATE INDEX [where] ON `yaf_Item` (Note) -- where it's\n /* where [ */\nWHERE\n Points > 1\n AND Small = 2", "Points > 1\n AND Small = 2")]
    [TestCase("CREATE INDEX nowhere$ ON yaf_Item (Note, Points - 1, Points / 2) WHERE Note IS NOT NULL", "Note IS NOT NULL")]
    [TestCase("CREATE INDEX i ON yaf_Item (Note)", null)]
    [TestCase("CREATE INDEX [a where b] ON yaf_Item (Note)", null)]
    public void The_Condition_Of_An_Index(string sql, string? expected)
    {
        this.Db.CreateTable<Item>();
        var known = this.Db.GetIndexes<Item>().Select(index => index.Name).ToList();
        this.Db.Execute(sql);

        var index = this.Db.GetIndexes<Item>().Single(other => !known.Contains(other.Name));
        Assert.That(index.Condition, Is.EqualTo(expected));
        Assert.That(index.IncludedColumns, Is.Empty);
    }

    [Test]
    public void An_Index_With_A_Collation_Of_Its_Own_Is_Not_Replaced()
    {
        this.Db.Execute("CREATE TABLE yaf_Entry (ID INTEGER PRIMARY KEY, Name NVARCHAR(50) NULL)");
        this.Db.Execute("CREATE UNIQUE INDEX own ON yaf_Entry (Name COLLATE NOCASE)");
        this.Db.Execute("CREATE UNIQUE INDEX same ON yaf_Entry (Name)");

        Assert.That(this.Diff(typeof(Entry)).Count(change => change.Contains("replaces it")), Is.EqualTo(1));
        this.Db.CreateMissingIndexes<Entry>();

        Assert.That(this.Db.GetIndexes<Entry>().Select(index => index.Name), Is.EquivalentTo(new[] { "own", "uidx_entry_name" }));
        this.Db.Execute("INSERT INTO yaf_Entry (Name) VALUES ('Bob')");
        Assert.That(() => this.Db.Execute("INSERT INTO yaf_Entry (Name) VALUES ('bob')"), Throws.InstanceOf<DbException>());

        // somebody who names the columns wants to delete it
        Assert.That(this.Db.DropIndex<Entry>(x => x.Name), Is.True);
        Assert.That(this.Db.GetIndexes<Entry>(), Is.Empty);
    }

    private class Entry
    {
        [PrimaryKey]
        public int ID { get; set; }

        [StringLength(50)]
        [Index(Unique = true)]
        public string? Name { get; set; }
    }
}
