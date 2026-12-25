// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

using YAF.Orm.Models;

namespace YAF.Orm.Schemas;

/// <content>
/// The statements.
/// </content>
public abstract partial class SchemaDialect
{
    internal const string StatementSeparator = ";\n";

    /// <summary>
    /// Gets the SQL that creates the table of a class with its indexes. It needs no connection.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <returns>The statements, separated by semicolons.</returns>
    public string GetCreateTableSql<T>()
    {
        return this.GetCreateTableSql(typeof(T));
    }

    /// <summary>
    /// Gets the SQL that creates the table of a class with its indexes. It needs no connection.
    /// </summary>
    /// <param name="type">The class of the table.</param>
    /// <returns>The statements, separated by semicolons.</returns>
    public string GetCreateTableSql(Type type)
    {
        return string.Join(StatementSeparator, this.CreateTableStatements(this.DefineTable(type)));
    }

    /// <summary>
    /// Gets the table as a class describes it.
    /// </summary>
    /// <param name="type">The class of the table.</param>
    /// <returns>The table with the names in the database.</returns>
    public TableDefinition DefineTable(Type type)
    {
        return TableDefinitionBuilder.Build(this.Dialect, EntityModel.For(type));
    }

    /// <summary>
    /// Gets the SQL of a column in CREATE TABLE and ALTER TABLE.
    /// </summary>
    /// <param name="column">The column.</param>
    /// <param name="isKey">True if the column is the whole primary key.</param>
    /// <returns>The SQL.</returns>
    protected abstract string DefineColumn(ColumnDefinition column, bool isKey);

    /// <summary>
    /// Gets the statement that creates a table with its keys and constraints.
    /// </summary>
    /// <param name="table">The table.</param>
    /// <param name="name">The name of the new table. The names of the constraints do not depend on it.</param>
    /// <returns>The SQL.</returns>
    public virtual string CreateTable(TableDefinition table, ObjectName name)
    {
        var parts = new List<string>(Guard.NotNull(table, nameof(table)).Columns.Select(column => this.DefineColumn(column, table.IsSingleKey(column))));

        if (table.PrimaryKey.Columns.Count > 1)
        {
            parts.Add(this.DefinePrimaryKey(table.PrimaryKey));
        }

        parts.AddRange(table.UniqueConstraints.Select(this.DefineUniqueConstraint));
        parts.AddRange(table.ForeignKeys.Select(this.DefineForeignKey));
        parts.AddRange(this.DefineIndexes(table));

        return $"CREATE TABLE {this.Quote(name)} (\n  {string.Join(",\n  ", parts)}\n)";
    }

    /// <summary>
    /// Gets the indexes that are a part of CREATE TABLE.
    /// </summary>
    /// <param name="table">The table.</param>
    /// <returns>The SQL of each index, or nothing if they have statements of their own.</returns>
    protected virtual IEnumerable<string> DefineIndexes(TableDefinition table)
    {
        return [];
    }

    /// <summary>
    /// Gets the statements that create a table and its indexes.
    /// </summary>
    /// <param name="table">The table.</param>
    /// <returns>The statements.</returns>
    public virtual IReadOnlyList<string> CreateTableStatements(TableDefinition table)
    {
        return
        [
            this.CreateTable(Guard.NotNull(table, nameof(table)), table.Name),
            .. table.Indexes.Select(index => this.CreateIndex(table.Name, index))
        ];
    }

    /// <summary>
    /// Gets the statement that deletes a table.
    /// </summary>
    /// <param name="table">The table.</param>
    /// <returns>The SQL.</returns>
    public virtual string DropTable(ObjectName table)
    {
        return $"DROP TABLE {this.Quote(table)}";
    }

    /// <summary>
    /// Gets the statement that adds a column. If the rows need a value and the default of the model is an empty text, it is written.
    /// </summary>
    /// <param name="table">The table.</param>
    /// <param name="column">The column.</param>
    /// <param name="foreignKey">The foreign key of the column, or null. It is only used if <see cref="AddsForeignKeyWithColumn"/> is true.</param>
    /// <returns>The SQL.</returns>
    public virtual string AddColumn(ObjectName table, ColumnDefinition column, ForeignKeyDefinition? foreignKey)
    {
        Guard.NotNull(column, nameof(column));

        if (column.HasEmptyDefault && !column.IsNullable && !this.FillsNewColumns)
        {
            column = column with { Default = this.FormatDefault(string.Empty) };
        }

        return $"ALTER TABLE {this.Quote(table)} ADD {this.DefineColumn(column, false)}";
    }

    /// <summary>
    /// Gets the statements that change the type, the collation and NULL of a column. The default of the column stays.
    /// </summary>
    /// <param name="table">The table.</param>
    /// <param name="column">The column as it should be.</param>
    /// <param name="current">The column as it is. If it has another name, it is renamed.</param>
    /// <returns>The statements.</returns>
    public abstract IReadOnlyList<string> AlterColumn(ObjectName table, ColumnDefinition column, ColumnInfo current);

    /// <summary>
    /// Checks if the statements of <see cref="AlterColumn"/> are enough, or if an index or a constraint has to be removed first.
    /// </summary>
    /// <param name="column">The column as it should be.</param>
    /// <param name="current">The column as it is.</param>
    /// <param name="table">The table in the database.</param>
    /// <returns>True if they are enough.</returns>
    public virtual bool CanAlterColumn(ColumnDefinition column, ColumnInfo current, TableInfo table)
    {
        return this.CanChangeAutoIncrement
               || Guard.NotNull(column, nameof(column)).IsAutoIncrement == Guard.NotNull(current, nameof(current)).IsAutoIncrement;
    }

    /// <summary>
    /// Checks if a column can be added with the statement of <see cref="AddColumn"/>.
    /// </summary>
    /// <param name="column">The column.</param>
    /// <param name="foreignKey">Its foreign key, or null.</param>
    /// <returns>True if it can be added.</returns>
    public virtual bool CanAddColumn(ColumnDefinition column, ForeignKeyDefinition? foreignKey)
    {
        return true;
    }

    /// <summary>
    /// Checks if a column can be deleted with <see cref="DropColumn"/>. The indexes, unique constraints and foreign keys with a column that is not
    /// in the model are deleted before.
    /// </summary>
    /// <param name="column">The column.</param>
    /// <param name="table">The table in the database.</param>
    /// <returns>True if it can be deleted.</returns>
    public virtual bool CanDropColumn(ColumnInfo column, TableInfo table)
    {
        Guard.NotNull(column, nameof(column));

        return !Guard.NotNull(table, nameof(table)).Constraints.Any(constraint =>
            constraint.Kind is ConstraintKind.PrimaryKey or ConstraintKind.Check && constraint.Columns.Contains(column.Name, this.NameComparer));
    }

    /// <summary>
    /// Gets the statements that delete a column.
    /// </summary>
    /// <param name="table">The table.</param>
    /// <param name="name">The name of the column.</param>
    /// <param name="defaultName">The name of the constraint for its default, or null.</param>
    /// <returns>The statements.</returns>
    public virtual IReadOnlyList<string> DropColumn(ObjectName table, string name, string? defaultName)
    {
        return [$"ALTER TABLE {this.Quote(table)} DROP COLUMN {this.Dialect.QuoteName(name)}"];
    }

    /// <summary>
    /// Gets the statements that change the default of a column.
    /// </summary>
    /// <param name="table">The table.</param>
    /// <param name="column">The column as it should be.</param>
    /// <param name="current">The column as it is.</param>
    /// <returns>The statements.</returns>
    public virtual IReadOnlyList<string> AlterDefault(ObjectName table, ColumnDefinition column, ColumnInfo current)
    {
        Guard.NotNull(column, nameof(column));

        return
        [
            $"ALTER TABLE {this.Quote(table)} ALTER COLUMN {this.Dialect.QuoteName(column.Name)} "
            + (column.Default == null ? "DROP DEFAULT" : "SET DEFAULT " + column.Default)
        ];
    }

    /// <summary>
    /// Gets the statement that adds a primary key.
    /// </summary>
    /// <param name="table">The table.</param>
    /// <param name="key">The key.</param>
    /// <returns>The SQL.</returns>
    public virtual string AddPrimaryKey(ObjectName table, KeyDefinition key)
    {
        return $"ALTER TABLE {this.Quote(table)} ADD {this.DefinePrimaryKey(key)}";
    }

    /// <summary>
    /// Gets the statements that replace the primary key.
    /// </summary>
    /// <param name="table">The table.</param>
    /// <param name="key">The new key.</param>
    /// <param name="currentName">The name of the old key.</param>
    /// <returns>The statements.</returns>
    public virtual IReadOnlyList<string> AlterPrimaryKey(ObjectName table, KeyDefinition key, string currentName)
    {
        return [this.DropConstraint(table, currentName, ConstraintKind.PrimaryKey), this.AddPrimaryKey(table, key)];
    }

    /// <summary>
    /// Gets the statement that deletes a foreign key.
    /// </summary>
    /// <param name="table">The table.</param>
    /// <param name="name">The name of the key.</param>
    /// <param name="current">The table in the database.</param>
    /// <returns>The SQL.</returns>
    public virtual string DropForeignKey(ObjectName table, string name, TableInfo current)
    {
        return this.DropConstraint(table, name, ConstraintKind.ForeignKey);
    }

    /// <summary>
    /// Gets the statement that adds a unique constraint.
    /// </summary>
    /// <param name="table">The table.</param>
    /// <param name="key">The constraint.</param>
    /// <returns>The SQL.</returns>
    public virtual string AddUniqueConstraint(ObjectName table, KeyDefinition key)
    {
        return $"ALTER TABLE {this.Quote(table)} ADD {this.DefineUniqueConstraint(key)}";
    }

    /// <summary>
    /// Gets the statement that adds a foreign key.
    /// </summary>
    /// <param name="table">The table.</param>
    /// <param name="key">The key.</param>
    /// <returns>The SQL.</returns>
    public virtual string AddForeignKey(ObjectName table, ForeignKeyDefinition key)
    {
        return $"ALTER TABLE {this.Quote(table)} ADD {this.DefineForeignKey(key)}";
    }

    /// <summary>
    /// Gets the statement that deletes a constraint of any kind.
    /// </summary>
    /// <param name="table">The table.</param>
    /// <param name="name">The name of the constraint.</param>
    /// <param name="kind">The kind.</param>
    /// <returns>The SQL.</returns>
    public virtual string DropConstraint(ObjectName table, string name, ConstraintKind kind)
    {
        return $"ALTER TABLE {this.Quote(table)} DROP CONSTRAINT {this.Dialect.QuoteName(name)}";
    }

    /// <summary>
    /// Gets the statement that creates an index.
    /// </summary>
    /// <param name="table">The table.</param>
    /// <param name="index">The index.</param>
    /// <returns>The SQL.</returns>
    public virtual string CreateIndex(ObjectName table, IndexDefinition index)
    {
        Guard.NotNull(index, nameof(index));

        return $"CREATE {(index.IsUnique ? "UNIQUE " : string.Empty)}INDEX {this.Dialect.QuoteName(index.Name)} ON {this.Quote(table)} ({this.QuoteColumns(index.Columns)})";
    }

    /// <summary>
    /// Gets the statement that deletes an index. If it belongs to a constraint, the constraint is deleted.
    /// </summary>
    /// <param name="table">The table.</param>
    /// <param name="index">The index.</param>
    /// <returns>The SQL.</returns>
    public abstract string DropIndex(ObjectName table, IndexInfo index);

    /// <summary>
    /// Gets the statements that replace an index by one with the same name.
    /// </summary>
    /// <param name="table">The table.</param>
    /// <param name="index">The new index.</param>
    /// <param name="current">The index in the database.</param>
    /// <returns>The statements.</returns>
    public virtual IReadOnlyList<string> ReplaceIndex(ObjectName table, IndexDefinition index, IndexInfo current)
    {
        return [this.DropIndex(table, current), this.CreateIndex(table, index)];
    }

    /// <summary>
    /// Gets the statement that creates a view.
    /// </summary>
    /// <param name="view">The view.</param>
    /// <param name="select">The SELECT.</param>
    /// <param name="isIndexed">True if the view gets an index later. Only SQL Server needs to know it.</param>
    /// <returns>The SQL.</returns>
    public virtual string CreateView(ObjectName view, string select, bool isIndexed)
    {
        return $"CREATE VIEW {this.Quote(view)} AS {select}";
    }

    /// <summary>
    /// Gets the statement that deletes a view.
    /// </summary>
    /// <param name="view">The view.</param>
    /// <returns>The SQL.</returns>
    public virtual string DropView(ObjectName view)
    {
        return $"DROP VIEW {this.Quote(view)}";
    }

    /// <summary>
    /// Gets the statement that creates the unique clustered index of a view.
    /// </summary>
    /// <param name="view">The view.</param>
    /// <param name="index">The index.</param>
    /// <returns>The SQL.</returns>
    public virtual string CreateViewIndex(ObjectName view, IndexDefinition index)
    {
        throw new NotSupportedException($"A view can't have an index in {this.Dialect.ServerName}.");
    }

    /// <summary>
    /// Creates a table again and keeps its rows. Only a database that can't change its tables needs it.
    /// </summary>
    /// <param name="session">The connection.</param>
    /// <param name="table">The table as it should be.</param>
    /// <param name="dropColumns">True to delete the columns that are not in the model.</param>
    /// <returns>The end of the operation.</returns>
    public virtual ValueTask RebuildTableAsync(SchemaSession session, TableDefinition table, bool dropColumns)
    {
        throw new NotSupportedException($"{this.Dialect.ServerName} can change a table, it does not have to be built again.");
    }

    /// <summary>
    /// Gets the SQL of a primary key. The database gives a name to a key with one column.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <returns>The SQL.</returns>
    protected virtual string DefinePrimaryKey(KeyDefinition key)
    {
        Guard.NotNull(key, nameof(key));

        return (key.Columns.Count > 1 ? $"CONSTRAINT {this.Dialect.QuoteName(key.Name)} " : string.Empty) + $"PRIMARY KEY ({this.QuoteColumns(key.Columns)})";
    }

    /// <summary>
    /// Gets the SQL of a unique constraint.
    /// </summary>
    /// <param name="key">The constraint.</param>
    /// <returns>The SQL.</returns>
    protected string DefineUniqueConstraint(KeyDefinition key)
    {
        Guard.NotNull(key, nameof(key));

        return $"CONSTRAINT {this.Dialect.QuoteName(key.Name)} UNIQUE ({this.QuoteColumns(key.Columns)})";
    }

    /// <summary>
    /// Gets the SQL of a foreign key.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <returns>The SQL.</returns>
    protected string DefineForeignKey(ForeignKeyDefinition key)
    {
        Guard.NotNull(key, nameof(key));

        return $"CONSTRAINT {this.Dialect.QuoteName(key.Name)} FOREIGN KEY ({this.QuoteColumns(key.Columns)}) {this.DefineReference(key)}";
    }

    /// <summary>
    /// Gets the SQL of the referenced table of a foreign key.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <returns>The SQL.</returns>
    protected string DefineReference(ForeignKeyDefinition key)
    {
        Guard.NotNull(key, nameof(key));

        return $"REFERENCES {this.Quote(key.ReferencedTable)} ({this.QuoteColumns(key.ReferencedColumns)})"
               + (key.OnDelete == null ? string.Empty : " ON DELETE " + key.OnDelete);
    }

    /// <summary>
    /// Gets the SQL for NULL and the default.
    /// </summary>
    /// <param name="column">The column.</param>
    /// <returns>The SQL with a space in front.</returns>
    protected static string DefineNullAndDefault(ColumnDefinition column)
    {
        Guard.NotNull(column, nameof(column));

        return (column.IsNullable ? " NULL" : " NOT NULL") + (column.Default == null ? string.Empty : " DEFAULT " + column.Default);
    }
}
