// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Linq;

using NUnit.Framework;

using YAF.Orm.Schemas;

namespace YAF.Orm.Tests;

/// <summary>
/// The statements for changes of a table, without a database.
/// </summary>
[TestFixture]
public class SchemaStatementTests
{
    private static readonly ObjectName Table = new(null, "T");

    private static readonly KeyDefinition Key = new("K", ["A"]);

    [Test]
    public void Only_MySql_Can_Change_A_Generated_Key()
    {
        Assert.That(Check.All.Where(dialect => dialect.Schema.CanChangeAutoIncrement), Is.EqualTo(new[] { Check.MySql }));
    }

    [TestCaseSource(typeof(Drivers), nameof(Drivers.All))]
    public void Sqlite_Can_Not_Change_A_Table(SqliteDriver driver)
    {
        var schema = driver.CreateDialect().Schema;
        var column = new ColumnDefinition("A", "INTEGER", true, null, false);
        var known = new ColumnInfo("A", "integer", "INTEGER", true);
        Action[] changes =
        [
            () => schema.AlterColumn(Table, column, known),
            () => schema.AlterDefault(Table, column, known),
            () => schema.AddPrimaryKey(Table, Key),
            () => schema.AddUniqueConstraint(Table, Key),
            () => schema.AddForeignKey(Table, new ForeignKeyDefinition("F", ["A"], Table, ["B"], null)),
            () => schema.DropConstraint(Table, "K", ConstraintKind.Unique),
            () => schema.DropIndex(Table, new IndexInfo("I", ["A"], true) { IsConstraint = true }),
            () => schema.DropIndex(Table, new IndexInfo("I", ["A"], true) { IsPrimaryKey = true })
        ];

        Assert.Multiple(() =>
        {
            foreach (var change in changes)
            {
                Assert.That(change, Throws.TypeOf<NotSupportedException>().With.Message.Contains("RebuildTable"));
            }

            Assert.That(schema.DropIndex(Table, new IndexInfo("I", ["A"], true)), Is.EqualTo("DROP INDEX \"I\""));
        });
    }

    /// <summary>
    /// The index of a key or a constraint can only be deleted together with it.
    /// </summary>
    [Test]
    public void The_Index_Of_A_Constraint()
    {
        var plain = new IndexInfo("I", ["A"], true);
        var unique = plain with { IsConstraint = true };
        var primary = plain with { IsPrimaryKey = true };

        Assert.Multiple(() =>
        {
            Assert.That(Check.SqlServer.Schema.DropIndex(Table, plain), Is.EqualTo("DROP INDEX [I] ON [T]"));
            Assert.That(Check.SqlServer.Schema.DropIndex(Table, unique), Is.EqualTo("ALTER TABLE [T] DROP CONSTRAINT [I]"));
            Assert.That(Check.SqlServer.Schema.DropIndex(Table, primary), Is.EqualTo("ALTER TABLE [T] DROP CONSTRAINT [I]"));
            Assert.That(Check.PostgreSql.Schema.DropIndex(new ObjectName("s", "T"), plain), Is.EqualTo("DROP INDEX \"s\".\"I\""));
            Assert.That(Check.PostgreSql.Schema.DropIndex(Table, unique), Is.EqualTo("ALTER TABLE \"T\" DROP CONSTRAINT \"I\""));
            Assert.That(Check.PostgreSql.Schema.DropIndex(Table, primary), Is.EqualTo("ALTER TABLE \"T\" DROP CONSTRAINT \"I\""));
            Assert.That(Check.MySql.Schema.DropIndex(Table, plain), Is.EqualTo("ALTER TABLE `T` DROP INDEX `I`"));
            Assert.That(Check.MySql.Schema.DropIndex(Table, primary), Is.EqualTo("ALTER TABLE `T` DROP PRIMARY KEY"));
            Assert.That(Check.MySql.Schema.DropConstraint(Table, "C", ConstraintKind.Check), Is.EqualTo("ALTER TABLE `T` DROP CONSTRAINT `C`"));
        });
    }
}
