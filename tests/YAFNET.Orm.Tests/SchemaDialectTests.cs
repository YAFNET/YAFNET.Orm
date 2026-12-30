// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Linq;

using NUnit.Framework;

using YAF.Orm.Attributes;
using YAF.Orm.Schemas;

namespace YAF.Orm.Tests;

/// <summary>
/// The rules of each database for the change of a column, without a database.
/// </summary>
[TestFixture]
public class SchemaDialectTests
{
    private static readonly ObjectName Table = new(null, "T");

    [Test]
    public void Defaults_Of_Every_Type()
    {
        Assert.Multiple(() =>
        {
            Assert.That(
                Defaults(Check.SqlServer),
                Is.EqualTo(new[] { "(N'a''b')", "((5))", "((1))", "('2026-01-02T00:00:00.000')", "('0F8FAD5B-D9CB-469F-A165-70867728950E')", "((1.5))" }));
            Assert.That(
                Defaults(Check.PostgreSql),
                Is.EqualTo(new[] { "'a''b'", "5", "TRUE", "'2026-01-02 00:00:00'", "'0f8fad5b-d9cb-469f-a165-70867728950e'", "1.5" }));
        });

        static string?[] Defaults(Dialect dialect)
        {
            return [.. dialect.Schema.DefineTable(typeof(WithDefaults)).Columns.Skip(1).Select(column => column.Default)];
        }
    }

    [Test]
    public void MySql_Keeps_The_Collation_And_The_Default()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Alter(Text("VARCHAR(20)"), Known()), Is.EqualTo("ALTER TABLE `T` MODIFY `A` VARCHAR(20) CHARACTER SET old COLLATE old NULL"));
            Assert.That(Alter(Text("VARCHAR(20)") with { Collation = "own" }, Known()), Is.EqualTo("ALTER TABLE `T` MODIFY `A` VARCHAR(20) CHARACTER SET own COLLATE own NULL"));
            Assert.That(Alter(Text("CHAR(20)"), Known()), Does.Contain("COLLATE old"));
            Assert.That(Alter(Text("LONGTEXT"), Known()), Does.Contain("COLLATE old"));
            Assert.That(Alter(Text("INT"), Known()), Is.EqualTo("ALTER TABLE `T` MODIFY `A` INT NULL"));
            Assert.That(Alter(Text("INT"), Known() with { Default = "5" }), Does.Contain("DEFAULT 5"));
            Assert.That(Alter(Text("INT"), Known() with { Default = "NULL" }), Does.Not.Contain("DEFAULT"));
            Assert.That(Alter(Text("INT") with { IsAutoIncrement = true }, Known() with { Default = "5" }), Does.Not.Contain("DEFAULT"));

            // the server reports ? for an emoji, only the model knows the default then
            Assert.That(Alter(Text("INT") with { Default = "'?'" }, Known() with { Default = "'?'" }), Does.Contain("DEFAULT '?'"));
            Assert.That(() => Alter(Text("INT"), Known() with { Default = "'?'" }), Throws.TypeOf<NotSupportedException>());
            Assert.That(() => Alter(Text("INT") with { Default = "'a'" }, Known() with { Default = "'?'" }), Throws.TypeOf<NotSupportedException>());
        });

        static string Alter(ColumnDefinition column, ColumnInfo current)
        {
            return Check.MySql.Schema.AlterColumn(Table, column, current).Single();
        }

        static ColumnInfo Known()
        {
            return new ColumnInfo("A", "varchar", "VARCHAR(10)", true) { Collation = "old" };
        }
    }

    [Test]
    public void MySql_Deletes_A_Foreign_Key_That_Is_Not_Known()
    {
        var current = new TableInfo([], [], [new ForeignKeyInfo("FK", ["A"], Table, ["B"], null)], [new IndexInfo("FK", ["A"], false), new IndexInfo("other", ["A"], false)]);

        Assert.That(Check.MySql.Schema.DropForeignKey(Table, "FK", current), Is.EqualTo("ALTER TABLE `T` DROP FOREIGN KEY `FK`, DROP INDEX `FK`"));
        Assert.That(Check.MySql.Schema.DropForeignKey(Table, "unknown", current), Is.EqualTo("ALTER TABLE `T` DROP FOREIGN KEY `unknown`"));
    }

    [Test]
    public void PostgreSql_Changes_Null_In_Both_Directions()
    {
        var column = Text("TEXT");
        var current = new ColumnInfo("A", "text", "TEXT", true);

        Assert.That(Check.PostgreSql.Schema.AlterColumn(Table, column, current with { IsNullable = false }), Is.EqualTo(new[] { "ALTER TABLE \"T\" ALTER COLUMN \"A\" DROP NOT NULL" }));
        Assert.That(Check.PostgreSql.Schema.AlterColumn(Table, column with { IsNullable = false }, current), Is.EqualTo(new[] { "ALTER TABLE \"T\" ALTER COLUMN \"A\" SET NOT NULL" }));
        Assert.That(Check.PostgreSql.Schema.AlterColumn(Table, column, current), Is.Empty);
    }

    [TestCase("NVARCHAR(20)", true)]
    [TestCase("NCHAR(20)", true)]
    [TestCase("VARCHAR(20)", true)]
    [TestCase("CHAR(20)", true)]
    [TestCase("TEXT", true)]
    [TestCase("NTEXT", true)]
    [TestCase("INT", false)]
    public void SqlServer_Keeps_The_Collation_Of_A_Text(string type, bool isText)
    {
        var current = new ColumnInfo("A", "nvarchar", "NVARCHAR(10)", true) { Collation = "old" };

        Assert.That(
            Check.SqlServer.Schema.AlterColumn(Table, Text(type), current),
            Is.EqualTo(new[] { $"ALTER TABLE [T] ALTER COLUMN [A] {type}{(isText ? " COLLATE old" : string.Empty)} NULL" }));
    }

    /// <summary>
    /// With an index or a constraint only a longer text is allowed, but not MAX.
    /// </summary>
    [TestCase("NVARCHAR(20)", true)]
    [TestCase("NVARCHAR(10)", true)]
    [TestCase("NVARCHAR(5)", false)]
    [TestCase("NVARCHAR(MAX)", false)]
    [TestCase("NVARCHAR", false)]
    [TestCase("INT", false)]
    public void SqlServer_Changes_A_Column_With_An_Index(string type, bool isAllowed)
    {
        var index = new IndexInfo("I", ["a"], false);

        Assert.Multiple(() =>
        {
            Assert.That(CanAlter(Text(type), Indexes(index)), Is.EqualTo(isAllowed), "index");
            Assert.That(CanAlter(Text(type), Constraint(ConstraintKind.Unique)), Is.EqualTo(isAllowed), "unique");
            Assert.That(CanAlter(Text(type), Constraint(ConstraintKind.Check)), Is.EqualTo(isAllowed), "check");
            Assert.That(CanAlter(Text(type) with { IsNullable = false }, Indexes(index)), Is.False, "NOT NULL");
        });
    }

    [Test]
    public void SqlServer_Changes_A_Column_That_Belongs_To_Something()
    {
        var longer = Text("NVARCHAR(20)");
        var number = Text("INT");
        var included = new IndexInfo("I", ["B"], false) { IncludedColumns = ["A"] };
        var none = new TableInfo([], [], [], []);

        Assert.Multiple(() =>
        {
            Assert.That(CanAlter(longer, Constraint(ConstraintKind.PrimaryKey)), Is.False);
            Assert.That(CanAlter(longer, Constraint(ConstraintKind.ForeignKey)), Is.False);
            Assert.That(CanAlter(longer, Indexes(new IndexInfo("I", ["B"], false) { Condition = "([A]>'a')" })), Is.False);
            Assert.That(CanAlter(longer, Indexes(new IndexInfo("I", ["B"], false) { Condition = "([B]>'a')" })), Is.True);

            Assert.That(CanAlter(longer, Indexes(included)), Is.True);
            Assert.That(CanAlter(longer with { IsNullable = false }, Indexes(included)), Is.False);
            Assert.That(CanAlter(longer, Indexes(included), Current() with { IsNullable = false }), Is.True);
            Assert.That(CanAlter(longer with { IsNullable = false }, Indexes(included), Current() with { IsNullable = false }), Is.True);
            Assert.That(CanAlter(number, Indexes(included)), Is.False);

            Assert.That(CanAlter(longer, Constraint(ConstraintKind.Default)), Is.True);
            Assert.That(CanAlter(number, Constraint(ConstraintKind.Default)), Is.False);
            Assert.That(CanAlter(number, none), Is.True);
            Assert.That(CanAlter(number with { IsAutoIncrement = true }, none), Is.False);

            // the length of a number is not known, but the type is the same
            var known = Current() with { Type = "INT", MaxLength = null };
            Assert.That(CanAlter(number, Indexes(included), known), Is.True);
            Assert.That(CanAlter(Text("INT(5)"), Indexes(included), known), Is.False);
        });
    }

    [Test]
    public void SqlServer_Knows_Numeric_As_Decimal()
    {
        Assert.That(
            Check.SqlServer.Schema.DefineTable(typeof(WithTypes)).Columns.Select(column => column.Type),
            Is.EqualTo(new[] { "INT", "DECIMAL(10,2)", "MONEY" }));
    }

    [Test]
    public void SqlServer_Uses_The_Schema_Of_The_User()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Tables(null), Does.Contain("schema_id = SCHEMA_ID() "));
            Assert.That(Tables(string.Empty), Does.Contain("schema_id = SCHEMA_ID() "));
            Assert.That(Tables("dbo"), Does.Contain("schema_id = SCHEMA_ID(@p0) "));
        });

        static string Tables(string? schema)
        {
            return ToText(Check.SqlServer.Schema.GetTablesQuery(schema));
        }
    }

    [Test]
    public void An_Empty_Schema_Is_None()
    {
        var dialect = new SqlServer.SqlServerDialect(new DialectOptions { Naming = new TestNaming(string.Empty) });

        Assert.That(dialect.From<Forum>().Select("1").ToSql().Text, Is.EqualTo("SELECT 1 FROM [yaf_Forum]"));
        Assert.That(dialect.Schema.Quote(new ObjectName(string.Empty, "a")), Is.EqualTo("[a]"));
        Assert.That(dialect.Schema.Quote(new ObjectName(null, "a")), Is.EqualTo("[a]"));
        Assert.That(dialect.Schema.Quote(new ObjectName("b", "a")), Is.EqualTo("[b].[a]"));
    }

    [TestCaseSource(typeof(Drivers), nameof(Drivers.All))]
    public void Sqlite_Defines_A_Key(SqliteDriver driver)
    {
        var schema = driver.CreateDialect().Schema;
        var key = new ColumnDefinition("A", "INTEGER", false, "5", false);
        var number = new ColumnDefinition("B", "INTEGER", true, null, true);
        var name = new KeyDefinition("PK", ["A"]);

        Assert.Multiple(() =>
        {
            Assert.That(schema.CreateTable(new TableDefinition(Table, "T", [key], name, [], [], []), Table), Does.Contain("\"A\" INTEGER DEFAULT 5 PRIMARY KEY"));
            Assert.That(
                () => schema.CreateTable(new TableDefinition(Table, "T", [key, number], name, [], [], []), Table),
                Throws.TypeOf<NotSupportedException>().With.Message.Contains("only the primary key"));
            Assert.That(schema.ReadIndexCondition("CREATE INDEX a ON b (c) WHERE c > 5"), Is.EqualTo("c > 5"));
            Assert.That(schema.ReadIndexCondition("CREATE INDEX a ON b (c)"), Is.EqualTo("CREATE INDEX a ON b (c)"));
        });
    }

    /// <summary>
    /// The names in a CREATE TABLE, the class is internal. SQLite stores no statement with an open quote.
    /// </summary>
    [TestCase("abc", "abc")]
    [TestCase("\"a\"\"b\"", "a\"b")]
    [TestCase("`a``b`", "a`b")]
    [TestCase("'a''b'", "a'b")]
    [TestCase("[a]", "a")]
    [TestCase("\"", "\"")]
    [TestCase("`", "`")]
    [TestCase("'", "'")]
    [TestCase("[", "[")]
    public void Sqlite_Reads_A_Quoted_Name(string text, string expected)
    {
        foreach (var driver in Drivers.All)
        {
            var type = driver.CreateDialect().GetType().Assembly.GetType("YAF.Orm.Sqlite.SqliteTableText+Token", true)!;

            Assert.That(type.GetProperty("Name")!.GetValue(Activator.CreateInstance(type, text, 0)), Is.EqualTo(expected));
        }
    }

    [TestCase("", null)]
    [TestCase("no action", null)]
    [TestCase("NO_ACTION", null)]
    [TestCase("RESTRICT", null)]
    [TestCase("cascade", "ON DELETE CASCADE")]
    [TestCase("SET NULL", "ON DELETE SET NULL")]
    [TestCase("SET DEFAULT", "ON DELETE SET DEFAULT")]
    public void Rules_For_Deleted_Rows(string rule, string? expected)
    {
        // the class is internal
        var normalize = typeof(SchemaDialect).Assembly.GetType("YAF.Orm.Schemas.ForeignKeyRule", true)!.GetMethod("Normalize")!;
        var known = (string?)normalize.Invoke(null, [rule]);

        Assert.That(known == null ? null : "ON DELETE " + known, Is.EqualTo(expected));
        Assert.That(normalize.Invoke(null, [null]), Is.Null);
        Assert.That(normalize.Invoke(null, ["other"]), Is.EqualTo("OTHER"));
    }

    [Test]
    public void A_Type_The_Database_Does_Not_Have()
    {
        Assert.That(() => new DialectWithoutTypes().Schema.DefineTable(typeof(WithDefaults)), Throws.TypeOf<NotSupportedException>().With.Message.Contains("there is no column type for it"));
    }

    [Test]
    public void Generated_Values_Of_A_Column()
    {
        var column = Text("INT");
        var current = new ColumnInfo("A", "int", "INT", true);
        var none = new TableInfo([], [], [], []);
        var schema = new SchemaWithoutTypes(new FakeDialect()) { CanGenerate = true };

        Assert.Multiple(() =>
        {
            Assert.That(schema.CanAlterColumn(column with { IsAutoIncrement = true }, current, none), Is.True);
            Assert.That(Check.PostgreSql.Schema.CanAlterColumn(column with { IsAutoIncrement = true }, current, none), Is.False);
            Assert.That(Check.PostgreSql.Schema.CanAlterColumn(column, current, none), Is.True);
        });
    }

    [Test]
    public void A_Column_Of_A_Key_Or_A_Check_Is_Not_Deleted()
    {
        Assert.Multiple(() =>
        {
            Assert.That(CanDrop("B", ConstraintKind.Unique), Is.False, "the primary key has the column");
            Assert.That(CanDrop("a", ConstraintKind.PrimaryKey), Is.False);
            Assert.That(CanDrop("a", ConstraintKind.Check), Is.False);
            Assert.That(CanDrop("a", ConstraintKind.Unique), Is.True, "it is deleted before");
            Assert.That(CanDrop("c", ConstraintKind.Check), Is.True);
        });

        static bool CanDrop(string name, ConstraintKind kind)
        {
            return Check.PostgreSql.Schema.CanDropColumn(new ColumnInfo(name, "text", "TEXT", true), Constraint(kind));
        }
    }

    private static string ToText(SqlFragment sql)
    {
        // the class is internal
        var type = typeof(Dialect).Assembly.GetType("YAF.Orm.Text.SqlWriter", true)!;

        return ((SqlStatement)type.GetMethod("ToStatement")!.Invoke(null, [Check.SqlServer, sql, null])!).Text;
    }

    private static ColumnDefinition Text(string type)
    {
        return new ColumnDefinition("A", type, true, null, false);
    }

    private static ColumnInfo Current()
    {
        return new ColumnInfo("A", "nvarchar", "NVARCHAR(10)", true) { MaxLength = 10 };
    }

    private static TableInfo Indexes(params IndexInfo[] indexes)
    {
        return new TableInfo([], [], [], indexes);
    }

    private static TableInfo Constraint(ConstraintKind kind)
    {
        return new TableInfo([], [new ConstraintInfo("C", kind, ["a"]), new ConstraintInfo("D", ConstraintKind.PrimaryKey, ["B"])], [], []);
    }

    private static bool CanAlter(ColumnDefinition column, TableInfo table, ColumnInfo? current = null)
    {
        return Check.SqlServer.Schema.CanAlterColumn(column, current ?? Current(), table);
    }

    private sealed class WithDefaults
    {
        [PrimaryKey]
        public int ID { get; set; }

        [Default("a'b")]
        public string? Text { get; set; }

        [Default(5)]
        public int Number { get; set; }

        [Default(typeof(bool), "1")]
        public bool IsOn { get; set; }

        [Default(typeof(DateTime), "2026-01-02")]
        public DateTime Date { get; set; }

        [Default(typeof(Guid), "0f8fad5b-d9cb-469f-a165-70867728950e")]
        public Guid Key { get; set; }

        [Default(1.5)]
        public double Fraction { get; set; }
    }

    private sealed class WithTypes
    {
        [PrimaryKey]
        public int ID { get; set; }

        [ColumnType(DatabaseKind.SqlServer, "numeric(10,2)")]
        public decimal Price { get; set; }

        [ColumnType(DatabaseKind.SqlServer, "money")]
        public decimal Money { get; set; }
    }

    private sealed class DialectWithoutTypes : FakeDialect
    {
        protected override SchemaDialect CreateSchemaDialect()
        {
            return new SchemaWithoutTypes(this);
        }
    }

    /// <summary>
    /// The schema of an application that does not know all types yet.
    /// </summary>
    private sealed class SchemaWithoutTypes(Dialect dialect) : SchemaDialect(dialect)
    {
        public bool CanGenerate { get; set; }

        public override bool CanChangeAutoIncrement => this.CanGenerate;

        public override SqlFragment GetTablesQuery(string? schema) => string.Empty;

        public override SqlFragment GetTableQuery(ObjectName table) => string.Empty;

        public override SqlFragment GetViewQuery(ObjectName view) => string.Empty;

        public override SqlFragment? GetFunctionsQuery(ObjectName function) => null;

        public override SqlFragment GetColumnsQuery(ObjectName table) => string.Empty;

        public override SqlFragment GetConstraintsQuery(ObjectName table) => string.Empty;

        public override SqlFragment GetForeignKeysQuery(ObjectName table) => string.Empty;

        public override SqlFragment GetIndexesQuery(ObjectName table) => string.Empty;

        public override IReadOnlyList<string> AlterColumn(ObjectName table, ColumnDefinition column, ColumnInfo current) => [];

        public override string DropIndex(ObjectName table, IndexInfo index) => string.Empty;

        protected override string? GetColumnType(Type type) => null;

        protected override string GetTextType(int? length, bool isMaxText) => "TEXT";

        protected override string DefineColumn(ColumnDefinition column, bool isKey) => column.Name;
    }
}
