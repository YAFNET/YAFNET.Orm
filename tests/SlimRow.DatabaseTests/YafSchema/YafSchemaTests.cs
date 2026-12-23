// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System.Collections.Generic;
using System.Data.Common;
using System.Linq;

using NUnit.Framework;

using SlimRow.DatabaseTests.YafModels;
using SlimRow.Migrations;

namespace SlimRow.Tests;

/// <summary>
/// A new database has the same schema as one of the application.
/// </summary>
[TestFixtureSource(typeof(Drivers), nameof(Drivers.Fixtures))]
public class YafSchemaTests(TestDriver driver) : SchemaTest(driver)
{
    [Test]
    public void The_Tables_Of_Yaf_Have_The_Schema_Of_The_File()
    {
        foreach (var type in YafTables.InOrder.Append(typeof(MigrationRecord)))
        {
            CreateTable(this.Db, type);
        }

        Assert.That(this.Diff([.. YafTables.InOrder, typeof(MigrationRecord)]), Is.Empty);

        if (this.Kind == DatabaseKind.MySql)
        {
            // a later migration of the application does this
            this.Db.Execute("ALTER TABLE `yaf_Topic` MODIFY `Topic` TEXT CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci NULL");
        }

        using var connection = this.OpenRaw();

        Assert.That(
            this.CreateCatalog(connection).Read().SelectMany(section => SchemaFile.Compare(section.Key, this.GetExpected(section.Key), section.Value)),
            Is.Empty);
    }

    private CatalogText CreateCatalog(DbConnection connection)
    {
        return this.Kind switch
        {
            DatabaseKind.SqlServer => new SqlServerCatalogText(connection),
            DatabaseKind.PostgreSql => new PostgreSqlCatalogText(connection),
            _ => new MySqlCatalogText(connection)
        };
    }

    private List<string> GetExpected(string section)
    {
        var lines = SchemaFile.Read(this.Kind == DatabaseKind.PostgreSql ? "PostgreSQL" : this.Kind.ToString())[section];

        // the views belong to the application, in SQL Server they have indexes
        lines.RemoveAll(line => line.StartsWith("yaf_vaccess", System.StringComparison.Ordinal));

        return this.Driver == MySqlDriver.MySql ? MySqlCatalogText.ToMySql8(section, lines) : lines;
    }
}
