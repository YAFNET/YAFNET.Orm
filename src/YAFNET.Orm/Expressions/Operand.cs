// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;

using YAF.Orm.Models;

namespace YAF.Orm.Expressions;

/// <summary>
/// The result of a translated expression: SQL, or a value that is not SQL yet.
/// </summary>
internal sealed class Operand
{
    private Operand(OperandKind kind, Precedence precedence, SqlFragment? sql, Type type, object? constant)
    {
        this.Kind = kind;
        this.Precedence = precedence;
        this.SqlOrNull = sql;
        this.Type = Nullable.GetUnderlyingType(type) ?? type;
        this.Constant = constant;
    }

    public OperandKind Kind { get; }

    public Precedence Precedence { get; }

    /// <summary>
    /// Gets the SQL. A constant has none, it has to be made a value or a condition before.
    /// </summary>
    public SqlFragment Sql => this.SqlOrNull!;

    /// <summary>
    /// Gets the type without nullable.
    /// </summary>
    public Type Type { get; }

    public object? Constant { get; }

    /// <summary>
    /// Gets the column if the operand is nothing else.
    /// </summary>
    public ColumnModel? Column { get; private set; }

    /// <summary>
    /// Gets a shorter form of the negated condition, for example NOT IN.
    /// </summary>
    public Operand? Negated { get; private set; }

    /// <summary>
    /// Gets the column whose type the SQL has if it is a date, also after MAX, MIN or COALESCE.
    /// </summary>
    public ColumnModel? DateColumn { get; private set; }

    /// <summary>
    /// Gets a value indicating whether the .NET type is a long, and the type in the database perhaps a smaller one.
    /// </summary>
    public bool IsNarrow { get; private set; }

    public bool IsConstant => this.Kind == OperandKind.Constant;

    /// <summary>
    /// Gets a value indicating whether an enum is stored with its name. It is a text for the database.
    /// </summary>
    public bool IsEnumText => this.Column is { IsEnumText: true };

    private SqlFragment? SqlOrNull { get; }

    public static Operand OfConstant(object? value, Type type)
    {
        return new Operand(OperandKind.Constant, Precedence.Atom, null, type, value is DBNull ? null : value);
    }

    public static Operand OfValue(SqlFragment sql, Type type, Precedence precedence = Precedence.Atom)
    {
        return new Operand(OperandKind.Value, precedence, sql, type, null);
    }

    public static Operand OfColumn(SqlFragment sql, ColumnModel column)
    {
        return new Operand(OperandKind.Value, Precedence.Atom, sql, column.ValueType, null) { Column = column, DateColumn = column };
    }

    public static Operand OfCondition(SqlFragment sql, Precedence precedence)
    {
        return new Operand(OperandKind.Condition, precedence, sql, typeof(bool), null);
    }

    public static Operand OfCondition(SqlFragment sql, SqlFragment negated, Precedence precedence)
    {
        var result = OfCondition(sql, precedence);
        result.Negated = OfCondition(negated, precedence);
        result.Negated.Negated = result;

        return result;
    }

    /// <summary>
    /// SQL that was written as text. As a bool it can be a value or a condition, the author of the text decides this.
    /// </summary>
    public static Operand OfText(SqlFragment sql, Type type)
    {
        return new Operand(OperandKind.Text, Precedence.Lowest, sql, type, null);
    }

    /// <summary>
    /// The same SQL with another .NET type.
    /// </summary>
    public Operand WithType(Type type, bool isNarrow = false)
    {
        return new Operand(this.Kind, this.Precedence, this.SqlOrNull, type, this.Constant)
        {
            Column = this.Column,
            DateColumn = this.DateColumn,
            Negated = this.Negated,
            IsNarrow = isNarrow
        };
    }

    /// <summary>
    /// Takes over what is known about the type in the database, for a function that gives one of its values.
    /// </summary>
    public Operand WithDatabaseTypeOf(Operand value)
    {
        this.DateColumn = value.DateColumn;
        this.IsNarrow = value.IsNarrow;

        return this;
    }
}
