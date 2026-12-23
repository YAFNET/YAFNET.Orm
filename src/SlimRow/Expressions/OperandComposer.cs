// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;

using SlimRow.Text;

namespace SlimRow.Expressions;

/// <summary>
/// Puts translated expressions together: conditions, conversions between conditions and values, and parentheses.
/// </summary>
internal sealed class OperandComposer(Dialect dialect)
{
    private static readonly Operand True = Operand.OfConstant(true, typeof(bool));

    private static readonly Operand False = Operand.OfConstant(false, typeof(bool));

    public static Operand OfBoolean(bool value)
    {
        return value ? True : False;
    }

    /// <summary>
    /// Joins two conditions with AND. A side that is known disappears.
    /// </summary>
    public static Operand And(Operand left, Operand right)
    {
        if (left.IsConstant)
        {
            return IsTrue(left) ? right : False;
        }

        if (right.IsConstant)
        {
            return IsTrue(right) ? left : False;
        }

        return Operand.OfCondition(
            SqlFragment.Of(Wrap(left, Precedence.And), " AND ", Wrap(right, Precedence.And)),
            Precedence.And);
    }

    /// <summary>
    /// Joins two conditions with OR. A side that is known disappears.
    /// </summary>
    public static Operand Or(Operand left, Operand right)
    {
        if (left.IsConstant)
        {
            return IsTrue(left) ? True : right;
        }

        if (right.IsConstant)
        {
            return IsTrue(right) ? True : left;
        }

        return Operand.OfCondition(
            SqlFragment.Of(Wrap(left, Precedence.Or), " OR ", Wrap(right, Precedence.Or)),
            Precedence.Or);
    }

    public static Operand Not(Operand condition)
    {
        return condition.IsConstant
            ? OfBoolean(!IsTrue(condition))
            : condition.Negated ?? Operand.OfCondition(SqlFragment.Of("NOT ", Wrap(condition, Precedence.Atom)), Precedence.Not);
    }

    public static Operand IsNull(Operand value, SqlFragment sql)
    {
        // a condition that was changed to a value is a CASE, everything else keeps its own precedence
        sql = value.Kind != OperandKind.Condition && value.Precedence < Precedence.Atom ? SqlFragment.Of("(", sql, ")") : sql;

        return Operand.OfCondition(SqlFragment.Of(sql, " IS NULL"), SqlFragment.Of(sql, " IS NOT NULL"), Precedence.Comparison);
    }

    /// <summary>
    /// Puts parentheses around SQL that belongs together less than its surroundings need.
    /// </summary>
    public static SqlFragment Wrap(Operand operand, Precedence needed)
    {
        return operand.Precedence < needed ? SqlFragment.Of("(", operand.Sql, ")") : operand.Sql;
    }

    /// <summary>
    /// Gets the SQL of a condition. Not all databases accept TRUE.
    /// </summary>
    public static SqlFragment ToSql(Operand condition)
    {
        if (condition.IsConstant)
        {
            return IsTrue(condition) ? "1 = 1" : "1 = 0";
        }

        return condition.Sql;
    }

    /// <summary>
    /// Makes a value a condition.
    /// </summary>
    public Operand ToCondition(Operand operand)
    {
        if (operand.Kind != OperandKind.Value)
        {
            return operand;
        }

        if (operand.Type != typeof(bool))
        {
            throw new NotSupportedException($"A value of the type {operand.Type.Name} is not a condition.");
        }

        if (dialect.HasBooleanType)
        {
            return Operand.OfCondition(operand.Sql, operand.Precedence);
        }

        var sql = Wrap(operand, Precedence.Additive);

        return Operand.OfCondition(SqlFragment.Of(sql, " = 1"), SqlFragment.Of(sql, " = 0"), Precedence.Comparison);
    }

    /// <summary>
    /// Gets the SQL of a value. A condition that is not true, also because of a NULL, is false.
    /// </summary>
    public SqlFragment ToValue(Operand operand)
    {
        return operand.Kind switch
        {
            OperandKind.Constant => operand.Constant == null ? "NULL" : new ParameterFragment(operand.Constant, operand.Type),
            OperandKind.Condition => this.Case(operand, dialect.QuoteValue(true), dialect.QuoteValue(false)),
            _ => operand.Sql
        };
    }

    /// <summary>
    /// Gets the SQL of a value for the use in an operator.
    /// </summary>
    public SqlFragment ToValue(Operand operand, Precedence needed)
    {
        return operand.Kind is OperandKind.Constant or OperandKind.Condition ? this.ToValue(operand) : Wrap(operand, needed);
    }

    public SqlFragment Case(Operand condition, SqlFragment whenTrue, SqlFragment whenFalse)
    {
        return SqlFragment.Of("CASE WHEN ", ToSql(this.ToCondition(condition)), " THEN ", whenTrue, " ELSE ", whenFalse, " END");
    }

    private static bool IsTrue(Operand constant)
    {
        return constant.Constant is true;
    }
}
