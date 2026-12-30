// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq.Expressions;

using YAF.Orm.Models;
using YAF.Orm.Text;

namespace YAF.Orm.Expressions;

/// <summary>
/// Translates a lambda to SQL. Everything that does not depend on a row is read at once and becomes a parameter.
/// </summary>
internal sealed partial class ExpressionTranslator
{
    /// <summary>
    /// The methods that are LOWER and UPPER in SQL.
    /// </summary>
    private static readonly HashSet<string> CaseMethods =
    [
        nameof(string.ToLower), nameof(string.ToLowerInvariant), nameof(string.ToUpper), nameof(string.ToUpperInvariant)
    ];

    private readonly Dialect dialect;

    private readonly LambdaExpression lambda;

    private readonly TableSource?[] knownSources;

    private readonly RowDependency rows;

    private readonly OperandComposer composer;

    private string? currentAlias;

    private bool isOuter;

    /// <summary>
    /// Initializes a new instance of the <see cref="ExpressionTranslator"/> class.
    /// </summary>
    /// <param name="dialect">The dialect.</param>
    /// <param name="lambda">The lambda.</param>
    /// <param name="knownSources">The tables of the parameters, null for a parameter whose table is found by its type.</param>
    public ExpressionTranslator(Dialect dialect, LambdaExpression lambda, params TableSource?[] knownSources)
    {
        this.dialect = dialect;
        this.lambda = lambda;
        this.knownSources = knownSources;
        this.rows = new RowDependency(lambda);
        this.composer = new OperandComposer(dialect);
    }

    /// <summary>
    /// Gets a value indicating whether the SQL contains an aggregate, or a text that could contain one.
    /// </summary>
    public bool HasAggregate { get; private set; }

    /// <summary>
    /// Translates the lambda to a condition.
    /// </summary>
    public Operand ToCondition()
    {
        return this.composer.ToCondition(this.Visit(this.lambda.Body));
    }

    /// <summary>
    /// Translates a part of the lambda to the value of a column.
    /// </summary>
    public SqlFragment ToColumnValue(Expression expression, ColumnModel column)
    {
        var operand = this.Visit(expression);

        return operand.IsConstant
            ? KeyCondition.ToParameter(this.dialect, column, column.ToStoredValue(operand.Constant))
            : this.ToDateOf(column, operand, this.composer.ToValue(operand));
    }

    private static NotSupportedException Unsupported(Expression expression, string? reason = null)
    {
        return new NotSupportedException($"'{expression}' can't be translated to SQL{(reason == null ? string.Empty : ": " + reason)}.");
    }

    private static bool IsNumeric(Type type)
    {
        return type.IsEnum || Type.GetTypeCode(type) is >= TypeCode.SByte and <= TypeCode.Decimal;
    }

    private static bool IsIntegral(Type type)
    {
        return type.IsEnum || Type.GetTypeCode(type) is >= TypeCode.SByte and <= TypeCode.UInt64;
    }

    private static bool IsDate(Type type)
    {
        return type == typeof(DateTime) || type == typeof(DateTimeOffset);
    }

    private static void RejectEnumText(Operand operand, Expression expression)
    {
        if (operand.IsEnumText)
        {
            throw Unsupported(expression, $"{operand.Column} is stored as text, it can only be compared with == and !=");
        }
    }

    private Operand Visit(Expression expression)
    {
        if (!this.rows.Contains(expression))
        {
            return ToConstant(expression, ValueReader.Read(expression));
        }

        return expression switch
        {
            MemberExpression member => this.VisitMember(member),
            UnaryExpression unary => this.VisitUnary(unary),
            BinaryExpression binary => this.VisitBinary(binary),
            ConditionalExpression conditional => this.VisitConditional(conditional),
            MethodCallExpression call => this.VisitCall(call),
            ParameterExpression => throw Unsupported(expression, "a whole entity can only be selected"),
            _ => throw Unsupported(expression)
        };
    }

    private static Operand ToConstant(Expression expression, object? value)
    {
        return value == null || ValueNormalizer.IsSupported(value.GetType())
            ? Operand.OfConstant(value, expression.Type)
            : throw Unsupported(expression, $"a value of the type {value.GetType()} has no type in the database");
    }

    private Operand VisitMember(MemberExpression member)
    {
        var instance = member.Expression!;

        if (this.FindSource(instance) is { } source)
        {
            var column = PropertyExpression.GetColumn(source.Model, member);

            return Operand.OfColumn(new ColumnFragment(source.Reference, column), column);
        }

        if (Nullable.GetUnderlyingType(instance.Type) != null)
        {
            var value = this.Visit(instance);

            return member.Member.Name == nameof(Nullable<int>.Value) ? value : OperandComposer.Not(this.IsNull(value));
        }

        // the only property of a text that is no indexer is its length
        return member.Member.DeclaringType == typeof(string)
            ? Operand.OfValue(this.dialect.Length(this.composer.ToValue(this.Visit(instance))), typeof(int))
            : throw Unsupported(member);
    }

    /// <summary>
    /// Finds the table if the expression is a row: a parameter of the lambda, also with Sql.Alias or Sql.Outer around it.
    /// </summary>
    private (SourceReference Reference, EntityModel Model)? FindSource(Expression expression)
    {
        expression = PropertyExpression.StripConversions(expression);

        if (expression is ParameterExpression parameter && this.lambda.Parameters.Contains(parameter))
        {
            var known = this.isOuter || this.knownSources.Length == 0
                ? null
                : this.knownSources[this.lambda.Parameters.IndexOf(parameter)];

            var reference = known != null
                ? SourceReference.To(known)
                : SourceReference.To(parameter.Type, this.rows.GetOrdinal(parameter, this.isOuter), this.isOuter);

            return (this.currentAlias == null ? reference : reference.WithAlias(this.currentAlias), EntityModel.For(parameter.Type));
        }

        if (expression is MethodCallExpression call && call.Method.DeclaringType == typeof(Sql))
        {
            return call.Method.Name switch
            {
                nameof(Sql.Alias) => this.WithAlias(call, () => this.FindSource(call.Arguments[0])),
                nameof(Sql.Outer) => this.WithOuter(() => this.FindSource(call.Arguments[0])),
                _ => null
            };
        }

        return null;
    }

    private T WithAlias<T>(MethodCallExpression call, Func<T> action)
    {
        if (this.rows.Contains(call.Arguments[1]))
        {
            throw Unsupported(call, "the alias must not depend on a row");
        }

        var before = this.currentAlias;
        this.currentAlias = (string)Guard.NotNull(ValueReader.Read(call.Arguments[1]), "alias");

        try
        {
            return action();
        }
        finally
        {
            this.currentAlias = before;
        }
    }

    private T WithOuter<T>(Func<T> action)
    {
        var before = this.isOuter;
        this.isOuter = true;

        try
        {
            return action();
        }
        finally
        {
            this.isOuter = before;
        }
    }

    private Operand VisitConditional(ConditionalExpression conditional)
    {
        var test = this.composer.ToCondition(this.Visit(conditional.Test));

        if (test.IsConstant)
        {
            return this.Visit(Equals(test.Constant, true) ? conditional.IfTrue : conditional.IfFalse);
        }

        var whenTrue = this.Visit(conditional.IfTrue);
        var whenFalse = this.Visit(conditional.IfFalse);
        RejectEnumText(whenTrue, conditional);
        RejectEnumText(whenFalse, conditional);

        return Operand.OfValue(
            this.composer.Case(test, this.composer.ToValue(this.Widen(whenTrue)), this.composer.ToValue(this.Widen(whenFalse))),
            conditional.Type);
    }

    private Operand VisitUnary(UnaryExpression unary)
    {
        switch (unary.NodeType)
        {
            case ExpressionType.Convert or ExpressionType.ConvertChecked or ExpressionType.TypeAs:
                return this.Convert(this.Visit(unary.Operand), unary);
            case ExpressionType.Not when (Nullable.GetUnderlyingType(unary.Type) ?? unary.Type) == typeof(bool):
                return OperandComposer.Not(this.composer.ToCondition(this.Visit(unary.Operand)));
            case ExpressionType.Not or ExpressionType.OnesComplement:
                return Operand.OfValue(
                    this.dialect.InvertBits(this.ToNumber(unary.Operand, unary, Precedence.Atom)),
                    unary.Type,
                    Precedence.Special);
            case ExpressionType.Negate or ExpressionType.NegateChecked:
                return Operand.OfValue(
                    SqlFragment.Of("-", this.ToNumber(unary.Operand, unary, Precedence.Atom)),
                    unary.Type,
                    Precedence.Special);
            case ExpressionType.UnaryPlus:
                return this.Visit(unary.Operand);
            default:
                throw Unsupported(unary);
        }
    }

    /// <summary>
    /// Most conversions change nothing in the database. An integer needs one to be divided with a fraction.
    /// </summary>
    private Operand Convert(Operand operand, UnaryExpression conversion)
    {
        var target = Nullable.GetUnderlyingType(conversion.Type) ?? conversion.Type;
        var source = operand.Type;

        if (target == source || target.IsAssignableFrom(source))
        {
            return operand;
        }

        if (!IsNumeric(source) || !IsNumeric(target))
        {
            throw Unsupported(conversion);
        }

        if (operand.IsConstant)
        {
            // only a conditional operator with a known condition gives a constant here
            return Operand.OfConstant(operand.Constant == null ? null : ChangeNumber(operand.Constant, target), target);
        }

        if (IsIntegral(source) == IsIntegral(target))
        {
            return operand.WithType(target, operand.IsNarrow || (IsLong(target) && !IsLong(source)));
        }

        if (IsIntegral(target))
        {
            throw Unsupported(conversion, "the databases do not agree how a fraction is cut off");
        }

        RejectEnumText(operand, conversion);

        return Operand.OfValue(this.dialect.WidenInteger(this.composer.ToValue(operand), target == typeof(decimal)), target);
    }

    private static bool IsLong(Type type)
    {
        return Type.GetTypeCode(type) is TypeCode.Int64 or TypeCode.UInt64;
    }

    /// <summary>
    /// Makes an integer a long in the database before something is calculated with it. A column that is only compared stays as it is, so that
    /// an index can be used.
    /// </summary>
    private Operand Widen(Operand operand)
    {
        // a constant is never narrow, and an enum that is stored as text is rejected before
        return operand.IsNarrow
            ? Operand.OfValue(this.dialect.WidenToLong(this.composer.ToValue(operand)), operand.Type)
            : operand;
    }

    private static object ChangeNumber(object value, Type target)
    {
        return target.IsEnum
            ? Enum.ToObject(target, value)
            : System.Convert.ChangeType(value, target, CultureInfo.InvariantCulture);
    }

    private Operand IsNull(Operand value)
    {
        return value.IsConstant
            ? OperandComposer.OfBoolean(value.Constant == null)
            : OperandComposer.IsNull(value, this.composer.ToValue(value));
    }

    private SqlFragment ToNumber(Expression expression, Expression whole, Precedence needed)
    {
        var operand = this.Visit(expression);

        if (!IsNumeric(operand.Type))
        {
            throw Unsupported(whole);
        }

        RejectEnumText(operand, whole);

        return this.composer.ToValue(this.Widen(operand), needed);
    }

    /// <summary>
    /// Gets a date in the type of a column it is stored in or compared with. SQL that was written as text is not changed.
    /// </summary>
    private SqlFragment ToDateOf(ColumnModel? column, Operand value, SqlFragment sql)
    {
        var isKnown = value.Constant != null || value.DateColumn != null;

        return isKnown && column != null && IsDate(column.ValueType) ? this.dialect.ConvertDate(sql, value.DateColumn, column) : sql;
    }

    private SqlFragment ToValue(Expression expression)
    {
        return this.composer.ToValue(this.Visit(expression));
    }
}
