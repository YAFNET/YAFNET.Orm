// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

using YAF.Orm.Models;
using YAF.Orm.Text;

namespace YAF.Orm.Schemas;

/// <summary>
/// The SQL of one database for tables, views and their parts. It has no state that changes. The statements get the names as they are in the
/// database and quote them.
/// </summary>
public abstract partial class SchemaDialect
{
    private const string Null = "NULL";

    /// <summary>
    /// The parts of a type outside of quotes. The values of an ENUM and a quoted name keep their case.
    /// </summary>
    private static readonly Regex TypePart = new(
        @"'(?:[^']|'')*'|""(?:[^""]|"""")*""|(?<keyword>[^'""]+)",
        RegexOptions.CultureInvariant,
        TimeSpan.FromSeconds(5));

    /// <summary>
    /// Initializes a new instance of the <see cref="SchemaDialect"/> class.
    /// </summary>
    /// <param name="dialect">The dialect it belongs to.</param>
    protected SchemaDialect(Dialect dialect)
    {
        this.Dialect = Guard.NotNull(dialect, nameof(dialect));
    }

    /// <summary>
    /// Gets the dialect.
    /// </summary>
    protected Dialect Dialect { get; }

    /// <summary>
    /// Gets the comparer for names that decides if two names are the same column, index or constraint.
    /// </summary>
    public virtual StringComparer NameComparer => StringComparer.OrdinalIgnoreCase;

    /// <summary>
    /// Gets the largest length of a name, measured with <see cref="MeasureName"/>.
    /// </summary>
    public virtual int MaxNameLength => int.MaxValue;

    /// <summary>
    /// Gets a value indicating whether a table can have a schema.
    /// </summary>
    public virtual bool HasSchemas => true;

    /// <summary>
    /// Gets a value indicating whether an existing column can become one with a generated value.
    /// </summary>
    public virtual bool CanChangeAutoIncrement => false;

    /// <summary>
    /// Gets a value indicating whether changes of the schema belong to a transaction and can be rolled back.
    /// </summary>
    public virtual bool HasTransactions => true;

    /// <summary>
    /// Gets a value indicating whether columns, keys and constraints of an existing table can be changed. If not, the table has to be built
    /// again.
    /// </summary>
    public virtual bool CanAlterTables => true;

    /// <summary>
    /// Gets a value indicating whether the statement that adds a column also adds its foreign key.
    /// </summary>
    public virtual bool AddsForeignKeyWithColumn => false;

    /// <summary>
    /// Gets a value indicating whether a new column that is required and has no default gets a value in the rows of the table.
    /// </summary>
    protected virtual bool FillsNewColumns => false;

    /// <summary>
    /// Gets the length of a name as the database counts it.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns>The length.</returns>
    public virtual int MeasureName(string name)
    {
        return Guard.NotNull(name, nameof(name)).Length;
    }

    /// <summary>
    /// Gets the name of a primary key with several columns.
    /// </summary>
    /// <param name="table">The name of the table.</param>
    /// <returns>The name.</returns>
    public virtual string GetPrimaryKeyName(string table)
    {
        return "PK_" + table;
    }

    /// <summary>
    /// Gets the name of a unique constraint.
    /// </summary>
    /// <param name="table">The name of the table.</param>
    /// <param name="properties">The names of the properties. Existing databases do not have the names of the columns here.</param>
    /// <returns>The name.</returns>
    public virtual string GetUniqueConstraintName(string table, IEnumerable<string> properties)
    {
        return "UC_" + table + "_" + string.Join("_", properties);
    }

    /// <summary>
    /// Gets the type of a column that is no text, in upper case and in the form in which the database reports it.
    /// </summary>
    /// <param name="type">int, long, decimal, double, bool, Guid, byte[] or DateTime.</param>
    /// <returns>The type, or null if it is not known.</returns>
    protected abstract string? GetColumnType(Type type);

    /// <summary>
    /// Gets the type of a column for texts, in upper case and in the form in which the database reports it.
    /// </summary>
    /// <param name="length">The largest number of characters, or null for the usual one.</param>
    /// <param name="isMaxText">True for the longest text.</param>
    /// <returns>The type.</returns>
    protected abstract string GetTextType(int? length, bool isMaxText);

    /// <summary>
    /// Changes a type to the form that is compared: the same type always has the same text.
    /// </summary>
    /// <param name="type">The type in upper case.</param>
    /// <returns>The changed type.</returns>
    protected virtual string NormalizeType(string type)
    {
        return type;
    }

    /// <summary>
    /// Gets the collation the library gives to a column.
    /// </summary>
    /// <param name="type">The type of the column.</param>
    /// <returns>The collation, or null for the one of the database.</returns>
    protected virtual string? GetCollation(string type)
    {
        return null;
    }

    /// <summary>
    /// Writes a default value. The database should report the same text, it is a part of the schema comparison.
    /// </summary>
    /// <param name="value">An int, long, decimal, double, bool, string, Guid, byte[] or a DateTime in UTC.</param>
    /// <returns>The SQL.</returns>
    protected virtual string FormatDefault(object value)
    {
        return value switch
        {
            decimal number => number.ToString(CultureInfo.InvariantCulture),
            double number => number.ToString("R", CultureInfo.InvariantCulture),
            _ => this.Dialect.QuoteValue(value)
        };
    }

    /// <summary>
    /// Gets the value of a default without quotes, parentheses and conversions, so that the texts of the model and of the database can be
    /// compared.
    /// </summary>
    /// <param name="sql">The SQL of the default.</param>
    /// <returns>The value, or null for NULL.</returns>
    protected virtual string? ReadDefault(string sql)
    {
        return DefaultText.Read(sql);
    }

    /// <summary>
    /// Changes a row of <see cref="GetColumnsQuery"/> to a column.
    /// </summary>
    /// <param name="row">The row.</param>
    /// <returns>The column.</returns>
    public virtual ColumnInfo ReadColumn(ColumnRow row)
    {
        Guard.NotNull(row, nameof(row));

        return new ColumnInfo(row.Name, row.DataType, this.NormalizeType(ToUpperCase(row.Type)), row.IsNullable)
        {
            MaxLength = row.MaxLength,
            Default = row.IsAutoIncrement ? null : row.DefaultValue,
            DefaultName = row.DefaultName,
            IsAutoIncrement = row.IsAutoIncrement,
            Collation = row.CollationName,
            Options = row.Options,
            IsComputed = row.IsComputed
        };
    }

    /// <summary>
    /// Gets the condition of an index from the text in <see cref="IndexRow.Condition"/>.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The condition without WHERE.</returns>
    public virtual string ReadIndexCondition(string text)
    {
        return text;
    }

    /// <summary>
    /// Gets the quoted name with its schema.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns>The quoted name.</returns>
    public string Quote(ObjectName name)
    {
        Guard.NotNull(name, nameof(name));

        return name.Schema is { Length: > 0 } schema
            ? this.Dialect.QuoteName(schema) + "." + this.Dialect.QuoteName(name.Name)
            : this.Dialect.QuoteName(name.Name);
    }

    /// <summary>
    /// Gets the quoted names of columns with commas between them.
    /// </summary>
    /// <param name="columns">The names.</param>
    /// <returns>The SQL.</returns>
    public string QuoteColumns(IEnumerable<string> columns)
    {
        return string.Join(", ", columns.Select(this.Dialect.QuoteName));
    }

    /// <summary>
    /// Gets a column as its model wants it.
    /// </summary>
    internal ColumnDefinition DefineColumn(ColumnModel column, bool isKey)
    {
        var type = column.GetDeclaredType(this.Dialect.Kind) is { } declared
            ? this.NormalizeType(ToUpperCase(declared))
            : this.GetType(column);
        var value = column.HasDefault ? this.Dialect.Normalize(column.ToStoredValue(column.DefaultValue)) : null;
        var hasEmptyDefault = value is string { Length: 0 };

        return new ColumnDefinition(
            this.CheckName(this.Dialect.Naming.GetColumnName(column.Name)),
            type,
            column.IsNullable && !isKey && !column.IsAutoIncrement,
            !column.HasDefault || hasEmptyDefault ? null : this.FormatDefaultOrNull(value),
            column.IsAutoIncrement)
        {
            Collation = this.GetCollation(type),
            HasEmptyDefault = hasEmptyDefault,
            IsComputed = column.IsComputed
        };
    }

    /// <summary>
    /// Compares the default of the model with the one of the database. DEFAULT NULL is the same as no default. Numbers can be written in
    /// several ways, but only if the model has one: a text with digits is another value with a zero in front of it.
    /// </summary>
    internal bool HasSameDefault(ColumnDefinition column, ColumnInfo current)
    {
        var wanted = column.Default == null ? null : this.ReadDefault(column.Default);
        var known = current.Default == null ? null : this.ReadDefault(current.Default);

        if (wanted == known || (column.HasEmptyDefault && known is { Length: 0 }))
        {
            return true;
        }

        return column.Default?.Contains("'") != true
               && IsNumber(wanted, out var first)
               && IsNumber(known, out var second)
               && first == second;
    }

    private string FormatDefaultOrNull(object? value)
    {
        return value == null ? Null : this.FormatDefault(value);
    }

    private string GetType(ColumnModel column)
    {
        var type = column.IsEnumText ? typeof(string) : ValueNormalizer.NormalizeType(column.ValueType);

        return type == typeof(string)
            ? this.GetTextType(column.MaxLength, column.IsMaxText)
            : this.GetColumnType(type)
              ?? throw new NotSupportedException($"The property {column.Property.Name} has the type {column.ValueType}, there is no column type for it.");
    }

    private static string ToUpperCase(string type)
    {
        return TypePart.Replace(type, match => match.Groups["keyword"].Success ? match.Value.ToUpperInvariant() : match.Value);
    }

    private static bool IsNumber(string? text, out decimal number)
    {
        return decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out number);
    }
}
