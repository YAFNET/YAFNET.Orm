// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Globalization;
using System.Linq.Expressions;

using YAF.Orm.Text;

namespace YAF.Orm.Expressions;

/// <content>
/// Operators with two operands.
/// </content>
internal sealed partial class ExpressionTranslator
{
    private Operand VisitBinary(BinaryExpression binary)
    {
        var isLogical = (Nullable.GetUnderlyingType(binary.Type) ?? binary.Type) == typeof(bool);

        switch (binary.NodeType)
        {
            case ExpressionType.AndAlso:
            case ExpressionType.And when isLogical:
                return this.VisitAnd(binary);
            case ExpressionType.OrElse:
            case ExpressionType.Or when isLogical:
                return this.VisitOr(binary);
            case ExpressionType.Equal:
            case ExpressionType.NotEqual:
            case ExpressionType.LessThan:
            case ExpressionType.LessThanOrEqual:
            case ExpressionType.GreaterThan:
            case ExpressionType.GreaterThanOrEqual:
                return this.Compare(binary.NodeType, binary.Left, binary.Right, binary);
            case ExpressionType.ExclusiveOr when isLogical:
                return this.Compare(ExpressionType.NotEqual, binary.Left, binary.Right, binary);
            case ExpressionType.Coalesce when binary.Conversion == null:
                return this.Coalesce(this.Visit(binary.Left), () => this.Visit(binary.Right), binary);
            case ExpressionType.And:
                return this.CombineBits(BitwiseOperator.And, binary);
            case ExpressionType.Or:
                return this.CombineBits(BitwiseOperator.Or, binary);
            case ExpressionType.ExclusiveOr:
                return this.CombineBits(BitwiseOperator.Xor, binary);
            case ExpressionType.Add or ExpressionType.AddChecked when binary.Type == typeof(string):
                return this.JoinTexts(binary);
            case ExpressionType.Add or ExpressionType.AddChecked:
                return this.Calculate(binary, " + ", Precedence.Additive, Precedence.Additive);
            case ExpressionType.Subtract or ExpressionType.SubtractChecked:
                return this.Calculate(binary, " - ", Precedence.Additive, Precedence.Multiplicative);
            case ExpressionType.Multiply or ExpressionType.MultiplyChecked:
                return this.Calculate(binary, " * ", Precedence.Multiplicative, Precedence.Atom);
            case ExpressionType.Modulo when (Nullable.GetUnderlyingType(binary.Type) ?? binary.Type) is var type && !IsIntegral(type):
                return Operand.OfValue(
                    this.dialect.ModuloFractions(
                        this.ToNumber(binary.Left, binary, Precedence.Atom),
                        this.ToNumber(binary.Right, binary, Precedence.Atom),
                        type == typeof(decimal)),
                    binary.Type,
                    Precedence.Multiplicative);
            case ExpressionType.Modulo:
                return this.Calculate(binary, " % ", Precedence.Multiplicative, Precedence.Atom);
            case ExpressionType.Divide when IsIntegral(Nullable.GetUnderlyingType(binary.Type) ?? binary.Type):
                return Operand.OfValue(
                    this.dialect.DivideIntegers(
                        this.ToNumber(binary.Left, binary, Precedence.Multiplicative),
                        this.ToNumber(binary.Right, binary, Precedence.Atom)),
                    binary.Type,
                    Precedence.Multiplicative);
            case ExpressionType.Divide when !this.IsRealNumber(binary.Left) && !this.IsRealNumber(binary.Right):
                return Operand.OfValue(
                    this.dialect.DivideFractions(
                        this.ToNumber(binary.Left, binary, Precedence.Multiplicative),
                        this.ToNumber(binary.Right, binary, Precedence.Atom)),
                    binary.Type,
                    Precedence.Multiplicative);
            case ExpressionType.Divide:
                return this.Calculate(binary, " / ", Precedence.Multiplicative, Precedence.Atom);
            default:
                throw Unsupported(binary);
        }
    }

    /// <summary>
    /// The right side is not looked at if the left side is known and decides, like in C#.
    /// </summary>
    private Operand VisitAnd(BinaryExpression binary)
    {
        var left = this.composer.ToCondition(this.Visit(binary.Left));

        return left.IsConstant && left.Constant is not true
            ? OperandComposer.OfBoolean(false)
            : OperandComposer.And(left, this.composer.ToCondition(this.Visit(binary.Right)));
    }

    private Operand VisitOr(BinaryExpression binary)
    {
        var left = this.composer.ToCondition(this.Visit(binary.Left));

        return left.Constant is true
            ? OperandComposer.OfBoolean(true)
            : OperandComposer.Or(left, this.composer.ToCondition(this.Visit(binary.Right)));
    }

    private Operand Coalesce(Operand value, Func<Operand> getReplacement, Expression whole)
    {
        if (value.IsConstant)
        {
            return value.Constant == null ? getReplacement() : value;
        }

        var replacement = getReplacement();

        if (replacement is { IsConstant: true, Constant: null })
        {
            return value;
        }

        RejectEnumText(value, whole);
        RejectEnumText(replacement, whole);

        var other = this.composer.ToValue(this.Widen(replacement));

        return Operand.OfValue(
                SqlFragment.Of("COALESCE(", this.composer.ToValue(this.Widen(value)), ", ", this.ToDateOf(value.DateColumn, replacement, other), ")"),
                whole.Type)
            .WithDatabaseTypeOf(value.WithType(whole.Type));
    }

    private Operand CombineBits(BitwiseOperator operation, BinaryExpression binary)
    {
        return Operand.OfValue(
            this.dialect.CombineBits(
                operation,
                this.ToNumber(binary.Left, binary, Precedence.Atom),
                this.ToNumber(binary.Right, binary, Precedence.Atom)),
            binary.Type,
            Precedence.Special);
    }

    private Operand Calculate(BinaryExpression binary, string symbol, Precedence left, Precedence right)
    {
        return Operand.OfValue(
            SqlFragment.Of(this.ToNumber(binary.Left, binary, left), symbol, this.ToNumber(binary.Right, binary, right)),
            binary.Type,
            left);
    }

    /// <summary>
    /// Checks if a side of a division is written as a number with a fraction in every database: a value, or an integer that is widened.
    /// </summary>
    private bool IsRealNumber(Expression side)
    {
        var type = PropertyExpression.StripConversions(side).Type;

        return !this.rows.Contains(side) || IsIntegral(Nullable.GetUnderlyingType(type) ?? type);
    }

    private Operand JoinTexts(BinaryExpression binary)
    {
        return Operand.OfValue(
            this.dialect.Concat(this.ToText(binary.Left, binary), this.ToText(binary.Right, binary)),
            typeof(string),
            Precedence.Special);
    }

    /// <summary>
    /// A value of another type is changed to text, a null is an empty text like in C#. This is also done for a column that
    /// is required: it is NULL if an outer join finds no row.
    /// </summary>
    private SqlFragment ToText(Expression expression, Expression whole)
    {
        var operand = this.Visit(expression);

        if (operand.IsConstant)
        {
            return new ParameterFragment(System.Convert.ToString(operand.Constant, CultureInfo.InvariantCulture) ?? string.Empty, typeof(string));
        }

        if (operand.Type != typeof(string))
        {
            throw Unsupported(whole, "only texts can be joined");
        }

        return expression is BinaryExpression { NodeType: ExpressionType.Add }
            ? this.composer.ToValue(operand, Precedence.Atom)
            : SqlFragment.Of("COALESCE(", this.composer.ToValue(operand), ", '')");
    }

    private Operand Compare(ExpressionType operation, Expression leftExpression, Expression rightExpression, Expression whole)
    {
        var left = this.VisitBeside(leftExpression, rightExpression);
        var right = this.VisitBeside(rightExpression, leftExpression);
        var isEquality = operation is ExpressionType.Equal or ExpressionType.NotEqual;

        if (isEquality && (left.IsConstant || right.IsConstant))
        {
            var (constant, other) = right.IsConstant ? (right, left) : (left, right);

            if (constant.Constant == null)
            {
                return Negate(this.IsNull(other), operation == ExpressionType.NotEqual);
            }

            if (other is { IsConstant: true, Constant: null })
            {
                return OperandComposer.OfBoolean(operation == ExpressionType.NotEqual);
            }

            if (constant.Constant is bool expected && other.Type == typeof(bool))
            {
                return Negate(this.composer.ToCondition(other), expected != (operation == ExpressionType.Equal));
            }
        }

        CheckEnumText(left, right, isEquality, whole);

        if (!isEquality && IsDate(left.Type) && IsDate(right.Type))
        {
            return this.CompareDates(operation, left, right);
        }

        return Operand.OfCondition(
            SqlFragment.Of(this.ToComparable(left, right), GetSymbol(operation), this.ToComparable(right, left)),
            Precedence.Comparison);
    }

    private static string GetSymbol(ExpressionType operation)
    {
        return operation switch
        {
            ExpressionType.Equal => " = ",
            ExpressionType.NotEqual => " <> ",
            ExpressionType.LessThan => " < ",
            ExpressionType.LessThanOrEqual => " <= ",
            ExpressionType.GreaterThan => " > ",
            _ => " >= "
        };
    }

    /// <summary>
    /// Compares two dates with less or greater. If one is a column and the other one a value, the database can still use an index.
    /// </summary>
    private Operand CompareDates(ExpressionType operation, Operand left, Operand right)
    {
        var leftSql = this.ToDate(left, right);
        var rightSql = this.ToDate(right, left);
        var condition = Operand.OfCondition(
            SqlFragment.Of(this.dialect.ToSortableDate(leftSql), GetSymbol(operation), this.dialect.ToSortableDate(rightSql)),
            Precedence.Comparison);

        var isLess = operation is ExpressionType.LessThan or ExpressionType.LessThanOrEqual;
        var limit = (left, right) switch
        {
            ({ Column: not null }, { IsConstant: true, Constant: not null }) => this.dialect.LimitDates(leftSql, rightSql, isLess),
            ({ IsConstant: true, Constant: not null }, { Column: not null }) => this.dialect.LimitDates(rightSql, leftSql, !isLess),
            _ => null
        };

        return limit == null ? condition : OperandComposer.And(condition, Operand.OfCondition(limit, Precedence.Comparison));
    }

    /// <summary>
    /// Gets the SQL of a date. A value that is written twice is still one parameter.
    /// </summary>
    private SqlFragment ToDate(Operand operand, Operand other)
    {
        var sql = operand is { IsConstant: true, Constant: not null }
            ? new ParameterFragment(operand.Constant, operand.Type, isNamed: true)
            : this.composer.ToValue(operand, Precedence.Additive);

        return this.ToDateOf(other.DateColumn, operand, sql);
    }

    private static Operand Negate(Operand condition, bool isNegated)
    {
        return isNegated ? OperandComposer.Not(condition) : condition;
    }

    private static void CheckEnumText(Operand left, Operand right, bool isEquality, Expression whole)
    {
        if (!left.IsEnumText && !right.IsEnumText)
        {
            return;
        }

        var isComparable = left.IsConstant || right.IsConstant || left.Kind == OperandKind.Text || right.Kind == OperandKind.Text
                           || (left.IsEnumText && right.IsEnumText && left.Column!.ValueType == right.Column!.ValueType);

        if (!isEquality || !isComparable)
        {
            throw Unsupported(whole, "an enum that is stored as text can only be compared with == and !=, and with the same enum");
        }
    }

    private SqlFragment ToComparable(Operand operand, Operand other)
    {
        return operand is { IsConstant: true, Constant: not null } && other.IsEnumText
            ? new ParameterFragment(other.Column!.ToStoredValue(operand.Constant), typeof(string))
            : this.ToDateOf(other.DateColumn, operand, this.composer.ToValue(operand, Precedence.Additive));
    }

    /// <summary>
    /// Translates one side of a comparison. If the other side is LOWER or UPPER of the database, ToLower or ToUpper of a value has to
    /// change the same letters. SQLite only changes a to z.
    /// </summary>
    private Operand VisitBeside(Expression expression, Expression other)
    {
        if (!this.rows.Contains(expression)
            && this.rows.Contains(other)
            && GetCaseCall(expression) is { } call
            && GetCaseCall(other) is { } otherCall
            && IsUpper(call) == IsUpper(otherCall)
            && ValueReader.Read(call.Object!) is string text)
        {
            return Operand.OfConstant(this.dialect.ChangeCase(text, IsUpper(call)), typeof(string));
        }

        return this.Visit(expression);
    }

    private static MethodCallExpression? GetCaseCall(Expression expression)
    {
        return PropertyExpression.StripConversions(expression) is MethodCallExpression { Arguments.Count: 0 } call
               && call.Method.DeclaringType == typeof(string)
               && call.Method.Name is nameof(string.ToLower) or nameof(string.ToLowerInvariant)
                   or nameof(string.ToUpper) or nameof(string.ToUpperInvariant)
            ? call
            : null;
    }

    private static bool IsUpper(MethodCallExpression call)
    {
        return call.Method.Name.StartsWith(nameof(string.ToUpper), StringComparison.Ordinal);
    }
}
