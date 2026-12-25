// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections;
using System.Linq;
using System.Linq.Expressions;

using YAF.Orm.Text;

namespace YAF.Orm.Expressions;

/// <content>
/// Methods of texts, lists and nullable values.
/// </content>
internal sealed partial class ExpressionTranslator
{
    private Operand VisitCall(MethodCallExpression call)
    {
        var type = call.Method.DeclaringType!;

        if (type == typeof(Sql))
        {
            return this.VisitSqlFunction(call);
        }

        switch (call.Method.Name)
        {
            case nameof(object.Equals) when call.Object != null && call.Arguments.Count == 1:
                return this.Compare(ExpressionType.Equal, call.Object, call.Arguments[0], call);
            case nameof(object.Equals) when call.Object == null && call.Arguments.Count == 2:
                return this.Compare(ExpressionType.Equal, call.Arguments[0], call.Arguments[1], call);
            case nameof(Nullable<int>.GetValueOrDefault) when Nullable.GetUnderlyingType(type) is { } underlying:
                return this.Coalesce(
                    this.Visit(call.Object!),
                    () => call.Arguments.Count == 0
                        ? Operand.OfConstant(Activator.CreateInstance(underlying), underlying)
                        : this.Visit(call.Arguments[0]),
                    call);
            case nameof(Enumerable.Contains) when type != typeof(string):
                return this.VisitListContains(call);
            default:
                return type == typeof(string) ? this.VisitTextMethod(call) : throw Unsupported(call);
        }
    }

    private Operand VisitTextMethod(MethodCallExpression call)
    {
        switch (call.Method.Name)
        {
            case nameof(string.ToLower) or nameof(string.ToLowerInvariant) when call.Arguments.Count == 0:
                return Operand.OfValue(SqlFragment.Of("LOWER(", this.ToValue(call.Object!), ")"), typeof(string));
            case nameof(string.ToUpper) or nameof(string.ToUpperInvariant) when call.Arguments.Count == 0:
                return Operand.OfValue(SqlFragment.Of("UPPER(", this.ToValue(call.Object!), ")"), typeof(string));
            case nameof(string.Trim) when call.Arguments.Count == 0:
                return Operand.OfValue(this.dialect.Trim(this.ToValue(call.Object!)), typeof(string));
            case nameof(string.Substring):
                return Operand.OfValue(
                    this.dialect.Substring(
                        this.ToValue(call.Object!),
                        this.ToStart(call.Arguments[0], call),
                        call.Arguments.Count == 1 ? null : this.ToNumber(call.Arguments[1], call, Precedence.Lowest)),
                    typeof(string));
            case nameof(string.StartsWith) when call.Arguments.Count == 1:
                return this.Like(call, string.Empty, "%");
            case nameof(string.EndsWith) when call.Arguments.Count == 1:
                return this.Like(call, "%", string.Empty);
            case nameof(string.Contains) when call.Arguments.Count == 1:
                return this.Like(call, "%", "%");
            case nameof(string.IsNullOrEmpty):
                var value = this.Visit(call.Arguments[0]);

                return OperandComposer.Or(
                    this.IsNull(value),
                    Operand.OfCondition(SqlFragment.Of(this.composer.ToValue(value, Precedence.Additive), " = ''"), Precedence.Comparison));
            default:
                throw Unsupported(call);
        }
    }

    /// <summary>
    /// The first character has the position 0 in .NET and 1 in SQL.
    /// </summary>
    private SqlFragment ToStart(Expression expression, Expression whole)
    {
        return this.rows.Contains(expression)
            ? SqlFragment.Of(this.ToNumber(expression, whole, Precedence.Additive), " + 1")
            : new ParameterFragment((int)ValueReader.Read(expression)! + 1, typeof(int));
    }

    private Operand Like(MethodCallExpression call, string before, string after)
    {
        var text = this.composer.ToValue(this.VisitBeside(call.Object!, call.Arguments[0]), Precedence.Atom);
        var value = this.VisitBeside(call.Arguments[0], call.Object!);

        var pattern = value.IsConstant
            ? this.ToConstantPattern(value.Constant, before, after)
            : this.ToPattern(this.composer.ToValue(value), before, after);

        return Operand.OfCondition(
            this.dialect.Like(text, pattern, false),
            this.dialect.Like(text, pattern, true),
            Precedence.Comparison);
    }

    private ParameterFragment ToConstantPattern(object? constant, string before, string after)
    {
        return new ParameterFragment(constant == null ? null : before + this.dialect.EscapeLike(constant.ToString()!) + after, typeof(string));
    }

    private SqlFragment ToPattern(SqlFragment value, string before, string after)
    {
        var pattern = this.dialect.EscapeLike(value);

        if (after.Length > 0)
        {
            pattern = SqlFragment.Of("(", this.dialect.Concat(pattern, $"'{after}'"), ")");
        }

        return before.Length > 0 ? SqlFragment.Of("(", this.dialect.Concat($"'{before}'", pattern), ")") : pattern;
    }

    /// <summary>
    /// Finds the list and the item of Contains. It is a method of the list, an extension of IEnumerable or, for an array since C# 14, one
    /// of a span.
    /// </summary>
    private Operand VisitListContains(MethodCallExpression call)
    {
        Expression list;
        Expression item;

        if (call.Object != null && call.Arguments.Count == 1 && typeof(IEnumerable).IsAssignableFrom(call.Object.Type))
        {
            list = call.Object;
            item = call.Arguments[0];
        }
        else if (call.Object == null
                 && (call.Method.DeclaringType == typeof(Enumerable) || call.Method.DeclaringType!.FullName == "System.MemoryExtensions")
                 && (call.Arguments.Count == 2 || (call.Arguments.Count == 3 && this.IsNullValue(call.Arguments[2]))))
        {
            list = StripSpan(call.Arguments[0]);
            item = call.Arguments[1];
        }
        else
        {
            throw Unsupported(call);
        }

        return this.IsInList(item, list, call);
    }

    private bool IsNullValue(Expression expression)
    {
        return !this.rows.Contains(expression) && ValueReader.Read(expression) == null;
    }

    private static Expression StripSpan(Expression expression)
    {
        return expression switch
        {
            MethodCallExpression { Object: null, Arguments.Count: 1, Method.Name: "op_Implicit" or "AsSpan" } call => call.Arguments[0],
            UnaryExpression { Method.Name: "op_Implicit" } conversion => conversion.Operand,
            _ => expression
        };
    }

    private Operand IsInList(Expression itemExpression, Expression listExpression, Expression whole)
    {
        var item = this.Visit(itemExpression);
        var hasNull = false;

        SqlFragment[] values;

        if (!this.rows.Contains(listExpression))
        {
            if (ValueReader.Read(listExpression) is not IEnumerable list)
            {
                throw new ArgumentNullException(nameof(listExpression), $"The list of '{whole}' is null.");
            }

            var known = list.Cast<object?>().ToList();
            hasNull = known.RemoveAll(value => value is null or DBNull) > 0;
            values = [.. known.Select(value => this.ToListItem(value!, item, whole))];
        }
        else if (listExpression is NewArrayExpression { NodeType: ExpressionType.NewArrayInit } array)
        {
            RejectEnumText(item, whole);
            values = [.. array.Expressions.Select(expression => this.ToListItem(expression, item, whole))];
        }
        else
        {
            throw Unsupported(whole, "a list must not depend on a row");
        }

        var isNull = hasNull ? this.IsNull(item) : OperandComposer.OfBoolean(false);

        return values.Length == 0
            ? isNull
            : OperandComposer.Or(this.IsIn(item, new ListFragment(values)), isNull);
    }

    private SqlFragment ToListItem(Expression expression, Operand item, Expression whole)
    {
        var value = this.Visit(expression);
        RejectEnumText(value, whole);

        return this.ToDateOf(item.DateColumn, value, this.composer.ToValue(value));
    }

    private SqlFragment ToListItem(object value, Operand item, Expression whole)
    {
        if (!ValueNormalizer.IsSupported(value.GetType()))
        {
            throw Unsupported(whole, $"a value of the type {value.GetType()} has no type in the database");
        }

        var stored = item.IsEnumText ? item.Column!.ToStoredValue(value)! : value;

        return this.ToDateOf(item.DateColumn, Operand.OfConstant(stored, stored.GetType()), new ParameterFragment(stored, stored.GetType(), isListItem: true));
    }

    private Operand IsIn(Operand item, SqlFragment content)
    {
        var sql = this.composer.ToValue(item, Precedence.Atom);

        return Operand.OfCondition(
            SqlFragment.Of(sql, " IN (", content, ")"),
            SqlFragment.Of(sql, " NOT IN (", content, ")"),
            Precedence.Comparison);
    }
}
