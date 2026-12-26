// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

using NUnit.Framework;

using YAF.Orm.Schemas;

namespace YAF.Orm.Tests;

/// <summary>
/// Differences a model can't have, for example foreign keys with several columns. The comparison is called without a model and a database.
/// </summary>
public class SchemaComparerTests
{
    [TestCaseSource(typeof(Check), nameof(Check.Dialects))]
    public void The_Order_Of_The_Pairs_Has_No_Meaning(Dialect dialect)
    {
        Assert.That(Compare(dialect, ["B", "A"], ["Y", "X"]), Is.Empty);
        Assert.That(Compare(dialect, ["A", "B"], ["X", "Y"]), Is.Empty);
    }

    [TestCaseSource(typeof(Check), nameof(Check.Dialects))]
    public void Swapped_Pairs_Are_Another_Key(Dialect dialect)
    {
        Assert.That(Compare(dialect, ["B", "A"], ["X", "Y"]), Is.EqualTo(new[] { SchemaChangeType.DropForeignKey, SchemaChangeType.AddForeignKey }));
    }

    [TestCaseSource(typeof(Check), nameof(Check.Dialects))]
    public void A_Part_Of_The_Columns_Is_Another_Key(Dialect dialect)
    {
        Assert.That(Compare(dialect, ["A"], ["X"]), Is.EqualTo(new[] { SchemaChangeType.DropForeignKey, SchemaChangeType.AddForeignKey }));
        Assert.That(Compare(dialect, ["A", "B", "C"], ["X", "Y", "Z"]), Is.EqualTo(new[] { SchemaChangeType.DropForeignKey, SchemaChangeType.AddForeignKey }));
    }

    /// <summary>
    /// Only PostgreSQL has names that differ in upper and lower case.
    /// </summary>
    [TestCaseSource(typeof(Check), nameof(Check.Dialects))]
    public void Upper_And_Lower_Case(Dialect dialect)
    {
        Assert.That(Compare(dialect, ["a", "b"], ["x", "y"]).Any(), Is.EqualTo(dialect.Kind == DatabaseKind.PostgreSql));
    }

    /// <summary>
    /// PostgreSQL adds the type to a default. The time to find it must not grow with the square of the length.
    /// </summary>
    [Test]
    public void A_Long_Default_With_Colons()
    {
        var text = $"'x::{new string('a', 40000)}-'";
        var name = new ObjectName(null, "Test");
        var table = new TableDefinition(name, "Test", [new ColumnDefinition("A", "TEXT", true, text, false)], new KeyDefinition("PK_Test", ["A"]), [], [], []);
        var current = new TableInfo([new ColumnInfo("A", "text", "TEXT", true) { Default = text + "::text" }], [new ConstraintInfo("PK", ConstraintKind.PrimaryKey, ["A"])], [], []);

        Assert.That(Compare(Check.PostgreSql, table, current), Is.Empty);
    }

    /// <summary>
    /// Compares a table that has the foreign key (A, B) REFERENCES Other (X, Y).
    /// </summary>
    /// <summary>
    /// A text that can't be read is compared as it is.
    /// </summary>
    [TestCaseSource(typeof(Check), nameof(Check.Dialects))]
    public void A_Default_With_An_Open_Quote_Or_Parenthesis(Dialect dialect)
    {
        var name = new ObjectName(null, "Test");
        var table = new TableDefinition(name, "Test", [new ColumnDefinition("A", "TEXT", true, "('a", false)], new KeyDefinition("PK_Test", ["A"]), [], [], []);

        Assert.That(Compare(dialect, table, Current("('a")), Is.Empty);
        Assert.That(Compare(dialect, table, Current("('b")), Is.Not.Empty);
        Assert.That(Compare(dialect, table, Current("(a")), Is.Not.Empty);

        static TableInfo Current(string text)
        {
            return new TableInfo([new ColumnInfo("A", "text", "TEXT", true) { Default = text }], [new ConstraintInfo("PK", ConstraintKind.PrimaryKey, ["A"])], [], []);
        }
    }

    private static SchemaChangeType[] Compare(Dialect dialect, IReadOnlyList<string> columns, IReadOnlyList<string> referencedColumns)
    {
        var other = new ObjectName(null, "Other");
        var table = new TableDefinition(
            new ObjectName(null, "Test"),
            "Test",
            [],
            new KeyDefinition("PK_Test", ["A"]),
            [],
            [new ForeignKeyDefinition("FK_Test", ["A", "B"], other, ["X", "Y"], null)],
            []);
        var current = new TableInfo(
            [],
            [new ConstraintInfo("PK", ConstraintKind.PrimaryKey, ["A"])],
            [new ForeignKeyInfo("FK_old", columns, other, referencedColumns, null)],
            []);

        return Compare(dialect, table, current);
    }

    private static SchemaChangeType[] Compare(Dialect dialect, TableDefinition table, TableInfo current)
    {
        // the class is internal
        var type = typeof(SchemaDialect).Assembly.GetType("YAF.Orm.Schemas.SchemaComparer", true)!;
        var comparer = Activator.CreateInstance(type, dialect.Schema, table, current);

        return [.. ((IEnumerable)type.GetMethod("Compare")!.Invoke(comparer, [])!).Cast<SchemaChange>().Select(change => change.Type)];
    }
}
