// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace YAF.Orm.Schemas;

/// <summary>
/// Compares a table of the database with its model. The changes are in an order in which they can be made.
/// </summary>
internal sealed class SchemaComparer(SchemaDialect dialect, TableDefinition table, TableInfo current)
{
    private readonly ConstraintMatch match = new(dialect, table, current);

    /// <summary>
    /// The names of the constraints that are in the database when the next change is made.
    /// </summary>
    private readonly HashSet<string> constraintNames = new(current.Constraints.Select(constraint => constraint.Name).OfType<string>(), dialect.NameComparer);

    public static SchemaChange CreateTable(SchemaDialect dialect, TableDefinition table)
    {
        return new SchemaChange(
            SchemaChangeType.CreateTable,
            table.Name.Name,
            table.Name.Name,
            $"Table {table.Name} isn't in the database",
            [.. table.Columns.Select(column => column.Name)],
            Join(dialect.CreateTableStatements(table)));
    }

    public List<SchemaChange> Compare()
    {
        return
        [
            .. this.FindForeignKeysToDrop(),
            .. this.FindConstraintsToDrop(),
            .. this.FindIndexesToDrop(),
            .. table.Columns.SelectMany(this.CompareColumn),
            .. this.FindColumnsToDrop(),
            .. this.ComparePrimaryKey(),
            .. this.FindConstraintsToAdd(),
            .. table.ForeignKeys.Zip(this.match.ForeignKeys, this.CompareForeignKey).SelectMany(changes => changes),
            .. table.Indexes.SelectMany(this.CompareIndex),
            .. this.FindOtherIndexes()
        ];
    }

    private static string Join(IEnumerable<string> statements)
    {
        return string.Join(SchemaDialect.StatementSeparator, statements);
    }

    private static string DescribeColumns(IEnumerable<string> columns)
    {
        return $"({string.Join(", ", columns)})";
    }

    private static string DescribeIndex(IReadOnlyList<string> columns, bool isUnique)
    {
        return (isUnique ? "UNIQUE " : string.Empty) + DescribeColumns(columns);
    }

    private static string DescribeIndex(IndexInfo index)
    {
        return DescribeIndex(index.Columns, index.IsUnique)
               + (index.IncludedColumns.Count == 0 ? string.Empty : " INCLUDE " + DescribeColumns(index.IncludedColumns))
               + (index.Condition == null ? string.Empty : " WHERE " + index.Condition);
    }

    private static string DescribeType(string type, bool isAutoIncrement, bool isNullable, string? collation)
    {
        return type + (collation == null ? string.Empty : " COLLATE " + collation) + (isAutoIncrement ? " AUTOINCREMENT" : string.Empty)
               + (isNullable ? " NULL" : " NOT NULL");
    }

    private static string DescribeReference(IReadOnlyList<string> columns, ObjectName referencedTable, IReadOnlyList<string> referencedColumns, string? onDelete)
    {
        return $"{DescribeColumns(columns)} REFERENCES {referencedTable} {DescribeColumns(referencedColumns)}"
               + (onDelete == null ? string.Empty : " ON DELETE " + onDelete);
    }

    private static string DescribeForeignKey(ForeignKeyInfo key)
    {
        return DescribeReference(key.Columns, key.ReferencedTable, key.ReferencedColumns, key.OnDelete)
               + (key.OnUpdate == null ? string.Empty : " ON UPDATE " + key.OnUpdate);
    }

    private static string DescribeDefault(string? value)
    {
        return value == null ? "no default" : "DEFAULT " + value;
    }

    private SchemaChange Change(SchemaChangeType type, string name, string description, IReadOnlyList<string> columns, string? sql)
    {
        return new SchemaChange(type, table.Name.Name, name, description, columns, sql);
    }

    /// <summary>
    /// Gets the SQL of a change that some databases can only make with a new table.
    /// </summary>
    private string? IfTablesCanChange(params Func<string>[] statements)
    {
        return dialect.CanAlterTables ? Join(statements.Select(statement => statement())) : null;
    }

    /// <summary>
    /// Gets the name for a new constraint. A constraint with other columns can have the name of the model and stay, then the new one gets a number.
    /// The name of a unique constraint can't be the one of an index either.
    /// </summary>
    private string AddName(string name, bool isUnique = false)
    {
        var free = name;
        var number = 1;

        while ((isUnique && current.Indexes.Any(index => !index.IsConstraint && dialect.NameComparer.Equals(index.Name, free))) || !this.constraintNames.Add(free))
        {
            number++;
            free = dialect.LimitName($"{name}_{number.ToString(CultureInfo.InvariantCulture)}");
        }

        return free;
    }

    private void RemoveName(string? name)
    {
        if (name != null)
        {
            this.constraintNames.Remove(name);
        }
    }

    private IEnumerable<SchemaChange> CompareColumn(ColumnDefinition column)
    {
        var known = current.Columns.FirstOrDefault(other => dialect.NameComparer.Equals(other.Name, column.Name));

        if (known == null)
        {
            var foreignKey = this.FindForeignKeyOf(column);

            yield return this.Change(
                SchemaChangeType.AddColumn,
                column.Name,
                $"Column {table.Name}.{column.Name} isn't in the database: {DescribeType(column.Type, column.IsAutoIncrement, column.IsNullable, null)}",
                [column.Name],
                dialect.CanAddColumn(column, foreignKey) ? dialect.AddColumn(table.Name, column, foreignKey) : null);

            yield break;
        }

        var hasOtherCollation = column.Collation != null && !string.Equals(column.Collation, known.Collation, StringComparison.OrdinalIgnoreCase);

        if (hasOtherCollation || column.Type != known.Type || column.IsNullable != known.IsNullable || column.IsAutoIncrement != known.IsAutoIncrement)
        {
            var before = DescribeType(known.Type, known.IsAutoIncrement, known.IsNullable, hasOtherCollation ? known.Collation : null);
            var after = DescribeType(column.Type, column.IsAutoIncrement, column.IsNullable, hasOtherCollation ? column.Collation : null);

            yield return this.Change(
                SchemaChangeType.AlterColumn,
                known.Name,
                $"Column {table.Name}.{known.Name} is {before} in the database, {after} in {table.ModelName}",
                [known.Name],
                dialect.CanAlterTables && dialect.CanAlterColumn(column, known, current) ? Join(dialect.AlterColumn(table.Name, column, known)) : null);
        }

        if (!column.IsAutoIncrement && !dialect.HasSameDefault(column, known))
        {
            yield return this.Change(
                SchemaChangeType.AlterDefault,
                known.Name,
                $"Default of {table.Name}.{known.Name} is {DescribeDefault(known.Default)} in the database, {DescribeDefault(column.Default)} in {table.ModelName}",
                [known.Name],
                dialect.CanAlterTables ? Join(dialect.AlterDefault(table.Name, column, known)) : null);
        }
    }

    private IEnumerable<SchemaChange> FindColumnsToDrop()
    {
        return current.Columns
            .Where(column => !this.IsInModel(column.Name))
            .Select(column => this.Change(
                SchemaChangeType.DropColumn,
                column.Name,
                $"Column {table.Name}.{column.Name} isn't in {table.ModelName}: {DescribeType(column.Type, column.IsAutoIncrement, column.IsNullable, null)}",
                [column.Name],
                dialect.CanDropColumn(column, current) ? Join(dialect.DropColumn(table.Name, column.Name, column.DefaultName)) : null));
    }

    private IEnumerable<SchemaChange> ComparePrimaryKey()
    {
        var known = current.PrimaryKey;

        if (known == null)
        {
            yield return this.Change(
                SchemaChangeType.AddPrimaryKey,
                table.PrimaryKey.Name,
                $"Table {table.Name} has no primary key in the database, {DescribeColumns(table.PrimaryKey.Columns)} in {table.ModelName}",
                table.PrimaryKey.Columns,
                this.IfTablesCanChange(() => dialect.AddPrimaryKey(table.Name, table.PrimaryKey)));
        }
        else if (!this.AreSame(known.Columns, table.PrimaryKey.Columns))
        {
            this.RemoveName(known.Name);
            this.constraintNames.Add(table.PrimaryKey.Name);

            yield return this.Change(
                SchemaChangeType.AlterPrimaryKey,
                known.Name ?? table.PrimaryKey.Name,
                $"Primary key of {table.Name} is {DescribeColumns(known.Columns)} in the database, {DescribeColumns(table.PrimaryKey.Columns)} in {table.ModelName}",
                known.Columns,
                this.IfTablesCanChange(() => Join(dialect.AlterPrimaryKey(table.Name, table.PrimaryKey, known.Name!))));
        }
    }

    private IEnumerable<SchemaChange> FindConstraintsToDrop()
    {
        foreach (var known in this.match.OtherUniqueConstraints)
        {
            this.RemoveName(known.Name);

            yield return this.Change(
                SchemaChangeType.DropConstraint,
                known.Name ?? DescribeColumns(known.Columns),
                $"Unique constraint {(known.Name == null ? string.Empty : known.Name + " ")}of {table.Name} isn't in {table.ModelName}: {DescribeColumns(known.Columns)}",
                known.Columns,
                this.IfTablesCanChange(() => dialect.DropConstraint(table.Name, known.Name!, ConstraintKind.Unique)));
        }
    }

    private IEnumerable<SchemaChange> FindConstraintsToAdd()
    {
        foreach (var wanted in table.UniqueConstraints.Where((_, i) => this.match.UniqueConstraints[i] == null))
        {
            var constraint = wanted with { Name = this.AddName(wanted.Name, true) };

            yield return this.Change(
                SchemaChangeType.AddConstraint,
                constraint.Name,
                $"Unique constraint {constraint.Name} of {table.Name} isn't in the database: {DescribeColumns(constraint.Columns)}",
                constraint.Columns,
                this.IfTablesCanChange(() => dialect.AddUniqueConstraint(table.Name, constraint)));
        }
    }

    private IEnumerable<SchemaChange> FindForeignKeysToDrop()
    {
        foreach (var known in this.match.OtherForeignKeys)
        {
            this.RemoveName(known.Name);

            yield return this.Change(
                SchemaChangeType.DropForeignKey,
                known.Name ?? DescribeColumns(known.Columns),
                $"Foreign key {(known.Name == null ? string.Empty : known.Name + " ")}of {table.Name} isn't in {table.ModelName}: {DescribeForeignKey(known)}",
                known.Columns,
                this.IfTablesCanChange(() => dialect.DropForeignKey(table.Name, known.Name!, current)));
        }
    }

    private IEnumerable<SchemaChange> CompareForeignKey(ForeignKeyDefinition wanted, ForeignKeyInfo? known)
    {
        var description = DescribeReference(wanted.Columns, wanted.ReferencedTable, wanted.ReferencedColumns, wanted.OnDelete);

        if (known == null)
        {
            if (!this.IsAddedWithColumn(wanted))
            {
                var key = wanted with { Name = this.AddName(wanted.Name) };

                yield return this.Change(
                    SchemaChangeType.AddForeignKey,
                    key.Name,
                    $"Foreign key {key.Name} of {table.Name} isn't in the database: {description}",
                    key.Columns,
                    this.IfTablesCanChange(() => dialect.AddForeignKey(table.Name, key)));
            }
        }
        else if (!this.match.IsSame(wanted, known) || !ConstraintMatch.HasSameRules(wanted, known))
        {
            this.RemoveName(known.Name);
            var key = wanted with { Name = this.AddName(wanted.Name) };
            var name = known.Name ?? wanted.Name;

            yield return this.Change(
                SchemaChangeType.AlterForeignKey,
                name,
                $"Foreign key {name} of {table.Name} is {DescribeForeignKey(known)} in the database, {description} in {table.ModelName}",
                known.Columns,
                this.IfTablesCanChange(
                    () => dialect.DropForeignKey(table.Name, known.Name!, current),
                    () => dialect.AddForeignKey(table.Name, key)));
        }
    }

    private IEnumerable<SchemaChange> CompareIndex(IndexDefinition index)
    {
        var known = current.Indexes.FirstOrDefault(other => dialect.NameComparer.Equals(other.Name, index.Name));

        if (known == null)
        {
            yield return this.Change(
                SchemaChangeType.CreateIndex,
                index.Name,
                $"Index {index.Name} of {table.Name} isn't in the database",
                index.Columns,
                dialect.CreateIndex(table.Name, index));
        }
        else if (!known.IsPlain || known.IsUnique != index.IsUnique || !this.AreSame(known.Columns, index.Columns))
        {
            var isDescribed = known.IsPlain || known.IncludedColumns.Count > 0 || known.Condition != null;
            var special = isDescribed ? string.Empty : " with another order, an expression, a part of a column or a special type";

            yield return this.Change(
                SchemaChangeType.AlterIndex,
                known.Name,
                $"Index {known.Name} of {table.Name} is {DescribeIndex(known)}{special} in the database, "
                + $"{DescribeIndex(index.Columns, index.IsUnique)} in {table.ModelName}",
                known.Columns,
                Join([dialect.DropIndex(table.Name, known), dialect.CreateIndex(table.Name, index)]));
        }
    }

    private IEnumerable<IndexInfo> GetIndexesNotInModel(bool hasUnknownColumn)
    {
        return current.Indexes.Where(index =>
            !index.IsPrimaryKey
            && !index.IsConstraint
            && !table.Indexes.Any(other => dialect.NameComparer.Equals(other.Name, index.Name))
            && !this.match.IsUniqueConstraint(index)
            && index.Columns.Concat(index.IncludedColumns).Any(column => !this.IsInModel(column)) == hasUnknownColumn);
    }

    private IEnumerable<SchemaChange> FindIndexesToDrop()
    {
        return this.GetIndexesNotInModel(true).Select(index => this.Change(
            SchemaChangeType.DropIndex,
            index.Name,
            $"Index {index.Name} of {table.Name} isn't in {table.ModelName}: {DescribeIndex(index)}",
            index.Columns,
            dialect.DropIndex(table.Name, index)));
    }

    private IEnumerable<SchemaChange> FindOtherIndexes()
    {
        foreach (var index in this.GetIndexesNotInModel(false))
        {
            var replacement = table.Indexes.FirstOrDefault(other => IndexMatch.CanReplace(dialect, other, index));

            yield return this.Change(
                SchemaChangeType.IndexNotInModel,
                index.Name,
                $"Index {index.Name} of {table.Name} isn't in {table.ModelName}: {DescribeIndex(index)}. "
                + (replacement == null
                    ? "It's kept, it can be an index of the owner of the database"
                    : $"It has the columns of {replacement.Name}, CreateMissingIndexes replaces it"),
                index.Columns,
                null);
        }
    }

    private bool IsInModel(string column)
    {
        return table.Columns.Any(other => dialect.NameComparer.Equals(other.Name, column));
    }

    private ForeignKeyDefinition? FindForeignKeyOf(ColumnDefinition column)
    {
        return table.ForeignKeys.FirstOrDefault(key => key.Columns.Count == 1 && key.Columns[0] == column.Name);
    }

    /// <summary>
    /// SQLite adds a foreign key together with its column.
    /// </summary>
    private bool IsAddedWithColumn(ForeignKeyDefinition key)
    {
        return dialect.AddsForeignKeyWithColumn
               && !current.Columns.Any(column => dialect.NameComparer.Equals(column.Name, key.Columns[0]))
               && table.Columns.Any(column => column.Name == key.Columns[0] && dialect.CanAddColumn(column, key));
    }

    private bool AreSame(IReadOnlyList<string> first, IReadOnlyList<string> second)
    {
        return first.SequenceEqual(second, dialect.NameComparer);
    }
}
