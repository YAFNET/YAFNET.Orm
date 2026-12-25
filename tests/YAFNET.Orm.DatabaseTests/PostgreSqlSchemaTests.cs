// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System.Data.Common;
using System.Linq;

using NUnit.Framework;

using YAF.Orm.Attributes;

namespace YAF.Orm.Tests;

/// <summary>
/// What only PostgreSQL has.
/// </summary>
[TestFixtureSource(typeof(Drivers), nameof(Drivers.PostgreSqlFixtures))]
public class PostgreSqlSchemaTests(TestDriver driver) : SchemaTest(driver)
{
    [Test]
    public void An_Index_With_A_Collation_Of_Its_Own_Is_Not_Replaced()
    {
        this.Db.Execute("CREATE COLLATION ci (provider = icu, locale = 'und-u-ks-level2', deterministic = false)");
        this.Db.Execute("CREATE TABLE \"yaf_Entry\" (\"ID\" BIGSERIAL PRIMARY KEY, \"Name\" TEXT NULL)");
        this.Db.Execute("CREATE UNIQUE INDEX own ON \"yaf_Entry\" (\"Name\" COLLATE ci)");
        this.Db.Execute("CREATE UNIQUE INDEX same ON \"yaf_Entry\" (\"Name\")");

        Assert.That(this.Diff(typeof(UniqueEntry)).Count(change => change.Contains("replaces it")), Is.EqualTo(1));
        this.Db.CreateMissingIndexes<UniqueEntry>();

        Assert.That(this.Db.GetIndexes<UniqueEntry>().Select(index => index.Name), Is.EquivalentTo(new[] { "yaf_Entry_pkey", "own", "uidx_uniqueentry_name" }));
        this.Db.Insert(new Entry { Name = "Bob" });
        Assert.That(() => this.Db.Insert(new Entry { Name = "bob" }), Throws.InstanceOf<DbException>());
    }

    [Test]
    public void A_Quoted_Type_Keeps_Its_Case()
    {
        this.Db.Execute("CREATE TYPE \"MyMood\" AS ENUM ('sad', 'Ok')");
        this.Db.CreateTable<Person>();

        Assert.That(this.Diff(typeof(Person)), Is.Empty);
        Assert.That(this.Db.GetColumns<Person>()[1].Type, Is.EqualTo("\"MyMood\""));
    }

    private class Entry
    {
        [AutoIncrement]
        public long ID { get; set; }

        public string? Name { get; set; }
    }

    [Alias("Entry")]
    private class UniqueEntry
    {
        [AutoIncrement]
        public long ID { get; set; }

        [Index(Unique = true)]
        public string? Name { get; set; }
    }

    private class Person
    {
        [PrimaryKey]
        public int ID { get; set; }

        [ColumnType(DatabaseKind.PostgreSql, "\"MyMood\"")]
        public string? Mood { get; set; }
    }
}
