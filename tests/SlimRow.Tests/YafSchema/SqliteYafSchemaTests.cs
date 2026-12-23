// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System.Linq;

using NUnit.Framework;

using SlimRow.DatabaseTests.YafModels;
using SlimRow.Migrations;

namespace SlimRow.Tests;

/// <summary>
/// A new SQLite file has the same schema as one of the application.
/// </summary>
[TestFixtureSource(typeof(Drivers), nameof(Drivers.Fixtures))]
public class SqliteYafSchemaTests(TestDriver driver) : SchemaTest(driver)
{
    [Test]
    public void The_Tables_Of_Yaf_Have_The_Schema_Of_The_File()
    {
        foreach (var type in YafTables.InOrder.Append(typeof(MigrationRecord)))
        {
            CreateTable(this.Db, type);
        }

        var expected = SchemaFile.Read("Sqlite");

        // the quotes around a name are no part of it
        expected["constraint names"] = [.. expected["constraint names"].Select(line => line.Replace("\"", string.Empty))];

        using var connection = this.OpenRaw();
        var actual = new SqliteCatalogText(connection).Read();

        Assert.That(actual.SelectMany(section => SchemaFile.Compare(section.Key, expected[section.Key], section.Value)), Is.Empty);
        Assert.That(this.Diff([.. YafTables.InOrder, typeof(MigrationRecord)]), Is.Empty);
    }
}
