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
    /// A foreign key with the name of the one in the model is replaced, but not before a column is deleted.
    /// </summary>
    [TestCaseSource(typeof(Check), nameof(Check.Dialects))]
    public void Another_Foreign_Key_With_The_Same_Name(Dialect dialect)
    {
        var other = new ObjectName(null, "Other");
        var table = new TableDefinition(
            new ObjectName(null, "Test"),
            "Test",
            [new ColumnDefinition("A", "TEXT", true, null, false), new ColumnDefinition("B", "TEXT", true, null, false)],
            new KeyDefinition("PK_Test", ["A"]),
            [],
            [new ForeignKeyDefinition("FK_Test", ["A"], other, ["X"], null)],
            []);

        Assert.That(Types("B"), Is.EqualTo(new[] { SchemaChangeType.AlterForeignKey }));
        Assert.That(Types("Old"), Is.EqualTo(new[] { SchemaChangeType.DropForeignKey, SchemaChangeType.AddForeignKey }));

        SchemaChangeType[] Types(string column)
        {
            var current = new TableInfo(
                [new ColumnInfo("A", "text", "TEXT", true), new ColumnInfo("B", "text", "TEXT", true)],
                [new ConstraintInfo("PK", ConstraintKind.PrimaryKey, ["A"])],
                [new ForeignKeyInfo("FK_Test", [column], other, ["X"], null)],
                []);

            return Compare(dialect, table, current);
        }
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

    /// <summary>
    /// An index that has more than columns is replaced, and the text says what is known about it.
    /// </summary>
    [TestCaseSource(typeof(Check), nameof(Check.Dialects))]
    public void An_Index_With_Something_Special(Dialect dialect)
    {
        var name = new ObjectName(null, "Test");
        var table = new TableDefinition(name, "Test", [new ColumnDefinition("A", "TEXT", true, null, false)], new KeyDefinition("PK_Test", ["A"]), [], [], [new IndexDefinition("I", ["A"], false)]);
        var special = new IndexInfo("I", ["A"], false);

        Assert.Multiple(() =>
        {
            Assert.That(Describe(special with { IsPlain = true }), Is.Null);
            Assert.That(Describe(special with { IsPlain = true, IsUnique = true }), Does.Not.Contain("with another order"));
            Assert.That(Describe(special), Does.Contain("with another order"));
            Assert.That(Describe(special with { IncludedColumns = ["B"] }), Is.Not.Null.And.Not.Contain("with another order"));
            Assert.That(Describe(special with { Condition = "A > 5" }), Is.Not.Null.And.Not.Contain("with another order"));
        });

        string? Describe(IndexInfo index)
        {
            return Find(dialect, table, new TableInfo([new ColumnInfo("A", "text", "TEXT", true)], [new ConstraintInfo("PK", ConstraintKind.PrimaryKey, ["A"])], [], [index]))
                .SingleOrDefault(change => change.Type == SchemaChangeType.AlterIndex)?.Description;
        }
    }

    /// <summary>
    /// A foreign key with several columns can't be added together with one of them.
    /// </summary>
    [TestCaseSource(typeof(Check), nameof(Check.Dialects))]
    public void A_New_Column_Of_A_Foreign_Key(Dialect dialect)
    {
        var other = new ObjectName(null, "Other");
        var table = new TableDefinition(
            new ObjectName(null, "Test"),
            "Test",
            [new ColumnDefinition("A", "TEXT", true, null, false), new ColumnDefinition("B", "TEXT", true, null, false), new ColumnDefinition("C", "TEXT", true, null, false)],
            new KeyDefinition("PK_Test", ["A"]),
            [],
            [new ForeignKeyDefinition("FK_both", ["A", "B"], other, ["X", "Y"], null), new ForeignKeyDefinition("FK_A", ["A"], other, ["X"], null), new ForeignKeyDefinition("FK_C", ["C"], other, ["X"], null)],
            []);
        var current = new TableInfo([new ColumnInfo("A", "text", "TEXT", true)], [new ConstraintInfo("PK", ConstraintKind.PrimaryKey, ["A"])], [], []);
        var added = Find(dialect, table, current).Where(change => change.Type == SchemaChangeType.AddColumn).ToList();

        Assert.That(added.Select(change => change.Name), Is.EqualTo(new[] { "B", "C" }));
        Assert.That(added.Select(change => change.Sql!.Contains("REFERENCES")), Is.EqualTo(new[] { false, dialect.Kind == DatabaseKind.Sqlite }));
    }

    /// <summary>
    /// The model can have an empty text as default, SQL Server reports it in parentheses. An old table can have none.
    /// </summary>
    [TestCase("''", true)]
    [TestCase("(N'')", true)]
    [TestCase("'x'", false)]
    [TestCase(null, true)]
    public void An_Empty_Text_As_Default(string? known, bool isSame)
    {
        var column = new ColumnDefinition("A", "NVARCHAR(10)", true, null, false) { HasEmptyDefault = true };
        var table = new TableDefinition(new ObjectName(null, "Test"), "Test", [column], new KeyDefinition("PK_Test", ["A"]), [], [], []);
        var info = new TableInfo([new ColumnInfo("A", "nvarchar", "NVARCHAR(10)", true) { Default = known }], [new ConstraintInfo("PK", ConstraintKind.PrimaryKey, ["A"])], [], []);

        Assert.That(Compare(Check.SqlServer, table, info).Contains(SchemaChangeType.AlterDefault), Is.Not.EqualTo(isSame));
    }

    /// <summary>
    /// SQLite reports no names of constraints, and it can't change a table. The others have both.
    /// </summary>
    [TestCaseSource(typeof(Check), nameof(Check.Dialects))]
    public void Changes_With_And_Without_A_Name(Dialect dialect)
    {
        var other = new ObjectName(null, "Other");
        var table = new TableDefinition(
            new ObjectName(null, "Test"),
            "Test",
            [new ColumnDefinition("A", "BIGINT", false, "5", false), new ColumnDefinition("B", "INT", true, null, true)],
            new KeyDefinition("PK_Test", ["A"]),
            [new KeyDefinition("UC_new", ["A"]), new KeyDefinition("UC_index", ["B"])],
            [new ForeignKeyDefinition("FK_Test", ["A"], other, ["X"], "CASCADE")],
            []);

        foreach (var hasNames in dialect.Kind == DatabaseKind.Sqlite ? new[] { true, false } : [true])
        {
            var current = new TableInfo(
                [new ColumnInfo("A", "int", "INT", false), new ColumnInfo("B", "int", "INT", true)],
                [new ConstraintInfo(Name("PK_old"), ConstraintKind.PrimaryKey, ["B"]), new ConstraintInfo(Name("UC_old"), ConstraintKind.Unique, ["A", "B"])],
                [new ForeignKeyInfo(Name("FK_Test"), ["A"], other, ["X"], null), new ForeignKeyInfo(Name("FK_old"), ["B"], other, ["X"], null)],
                [new IndexInfo("UC_new", ["A", "B"], true) { IsConstraint = true }, new IndexInfo("UC_index", ["B", "A"], false) { IsPlain = true }]);
            var changes = Find(dialect, table, current).ToList();

            Assert.Multiple(() =>
            {
                Assert.That(One(SchemaChangeType.AlterPrimaryKey).Name, Is.EqualTo(hasNames ? "PK_old" : "PK_Test"));
                Assert.That(One(SchemaChangeType.AlterForeignKey).Name, Is.EqualTo("FK_Test"));
                Assert.That(One(SchemaChangeType.DropForeignKey).Name, Is.EqualTo(hasNames ? "FK_old" : "(B)"));
                Assert.That(One(SchemaChangeType.DropConstraint).Name, Is.EqualTo(hasNames ? "UC_old" : "(A, B)"));
                Assert.That(One(SchemaChangeType.AlterDefault).Sql == null, Is.EqualTo(dialect.Kind == DatabaseKind.Sqlite));
                Assert.That(
                    changes.Where(change => change.Type == SchemaChangeType.AddConstraint).Select(change => change.Name),
                    Is.EqualTo(new[] { "UC_new", "UC_index_2" }),
                    "an index has the name");

                // only MySQL can generate the values of a column later, and it needs an index for that
                Assert.That(changes.Single(change => change.Type == SchemaChangeType.AlterColumn && change.Name == "B").Sql, Is.Null.Or.Contains("AUTO_INCREMENT"));
            });

            string? Name(string name) => hasNames ? name : null;

            SchemaChange One(SchemaChangeType type) => changes.Single(change => change.Type == type);
        }
    }

    [TestCase("N", "N")]
    [TestCase("N''", "")]
    [TestCase("N'a'b", "N'a'b")]
    [TestCase("ab", "ab")]
    [TestCase("('a", "('a")]
    [TestCase("'a'", "a")]
    public void Texts_Of_Defaults(string sql, string expected)
    {
        // the class is internal
        var type = typeof(SchemaDialect).Assembly.GetType("YAF.Orm.Schemas.DefaultText", true)!;

        Assert.That(type.GetMethod("Read")!.Invoke(null, [sql]), Is.EqualTo(expected));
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
        return [.. Find(dialect, table, current).Select(change => change.Type)];
    }

    private static IEnumerable<SchemaChange> Find(Dialect dialect, TableDefinition table, TableInfo current)
    {
        // the class is internal
        var type = typeof(SchemaDialect).Assembly.GetType("YAF.Orm.Schemas.SchemaComparer", true)!;
        var comparer = Activator.CreateInstance(type, dialect.Schema, table, current);

        return ((IEnumerable)type.GetMethod("Compare")!.Invoke(comparer, [])!).Cast<SchemaChange>();
    }
}
