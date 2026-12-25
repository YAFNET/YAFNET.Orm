// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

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
    public void A_Quoted_Type_Keeps_Its_Case()
    {
        this.Db.Execute("CREATE TYPE \"MyMood\" AS ENUM ('sad', 'Ok')");
        this.Db.CreateTable<Person>();

        Assert.That(this.Diff(typeof(Person)), Is.Empty);
        Assert.That(this.Db.GetColumns<Person>()[1].Type, Is.EqualTo("\"MyMood\""));
    }

    private class Person
    {
        [PrimaryKey]
        public int ID { get; set; }

        [ColumnType(DatabaseKind.PostgreSql, "\"MyMood\"")]
        public string? Mood { get; set; }
    }
}
