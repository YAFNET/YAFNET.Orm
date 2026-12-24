// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System.Linq;

using NUnit.Framework;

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
}
