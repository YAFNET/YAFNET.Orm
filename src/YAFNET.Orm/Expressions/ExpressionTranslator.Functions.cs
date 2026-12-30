// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Linq.Expressions;

using YAF.Orm.Queries;
using YAF.Orm.Text;

namespace YAF.Orm.Expressions;

/// <content>
/// The functions of <see cref="Sql"/>.
/// </content>
internal sealed partial class ExpressionTranslator
{
    private Operand VisitSqlFunction(MethodCallExpression call)
    {
        var argument = call.Arguments[0];

        switch (call.Method.Name)
        {
            case nameof(Sql.Count) when !call.Method.IsGenericMethod && !this.rows.Contains(argument):
                return this.Aggregate("COUNT(", this.ReadSql(argument), typeof(int));
            case nameof(Sql.Count):
                return this.Aggregate("COUNT(", this.ToValue(argument), typeof(int));
            case nameof(Sql.CountDistinct):
                return this.Aggregate("COUNT(DISTINCT ", this.ToValue(argument), typeof(int));
            case nameof(Sql.Sum):
                var sum = this.Aggregate("SUM(", this.ToNumber(argument, call, Precedence.Lowest), call.Type);

                return IsLong(sum.Type) ? Operand.OfValue(this.dialect.ToLongSum(sum.Sql), sum.Type) : sum;
            case nameof(Sql.Avg):
                return this.Average(argument, call);
            case nameof(Sql.Join):
                return this.JoinTexts(argument, call);
            case nameof(Sql.Max):
                return this.FindExtreme("MAX(", argument, call);
            case nameof(Sql.Min):
                return this.FindExtreme("MIN(", argument, call);
            case nameof(Sql.In) when call.Arguments[1].Type is var type && typeof(Query).IsAssignableFrom(type):
                var item = this.Visit(argument);

                return this.IsIn(item, this.ToSubquery(call.Arguments[1], true, call));
            case nameof(Sql.In):
                return this.IsInList(argument, call.Arguments[1], call);
            case nameof(Sql.Query):
                return Operand.OfValue(SqlFragment.Of("(", this.ToSubquery(argument, false, call), ")"), call.Type);
            case nameof(Sql.Outer):
                return this.WithOuter(() => this.Visit(argument));
            case nameof(Sql.Alias):
                return this.WithAlias(call, () => this.Visit(argument));
            case nameof(Sql.Raw) when !this.rows.Contains(argument):
                this.HasAggregate = true;

                return Operand.OfText(this.ReadSql(argument), call.Type);
            default:
                throw Unsupported(call);
        }
    }

    private SqlFragment ReadSql(Expression argument)
    {
        return SqlTextParser.ToPart((string)Guard.NotNull(ValueReader.Read(argument), "sql"), this.dialect.TextSyntax);
    }

    private Operand Aggregate(string function, SqlFragment argument, Type type)
    {
        this.HasAggregate = true;

        return Operand.OfValue(SqlFragment.Of(function, argument, ")"), type);
    }

    /// <summary>
    /// SQL Server cuts off the fraction of an average of integers, so they get one before.
    /// </summary>
    private Operand Average(Expression argument, MethodCallExpression call)
    {
        var operand = this.Visit(argument);
        RejectEnumText(operand, call);
        var value = this.composer.ToValue(operand);

        return this.Aggregate("AVG(", IsIntegral(operand.Type) ? this.dialect.WidenInteger(value, false) : value, call.Type);
    }

    /// <summary>
    /// The separator can't be a column: MySQL only accepts a literal.
    /// </summary>
    private Operand JoinTexts(Expression argument, MethodCallExpression call)
    {
        if (this.rows.Contains(call.Arguments[1]))
        {
            throw Unsupported(call, "the separator must not depend on a row");
        }

        var text = this.composer.ToValue(this.Visit(argument));
        this.HasAggregate = true;

        return Operand.OfValue(this.dialect.JoinTexts(text, (string?)ValueReader.Read(call.Arguments[1]) ?? string.Empty), typeof(string));
    }

    /// <summary>
    /// Not all databases have MAX and MIN for a bool, so it is done with 1 and 0. The largest name of an enum is not its largest value.
    /// </summary>
    private Operand FindExtreme(string function, Expression argument, MethodCallExpression call)
    {
        var operand = this.Visit(argument);
        RejectEnumText(operand, call);

        if (IsDate(operand.Type))
        {
            var sortable = this.Aggregate(function, this.dialect.ToSortableDate(this.composer.ToValue(operand)), call.Type);
            var date = this.dialect.FromSortableDate(sortable.Sql);

            return (date == sortable.Sql ? sortable : Operand.OfValue(date, call.Type, Precedence.Special)).WithDatabaseTypeOf(operand);
        }

        if (operand.Type != typeof(bool))
        {
            return this.Aggregate(function, this.composer.ToValue(operand), call.Type).WithDatabaseTypeOf(operand);
        }

        var number = this.Aggregate(function, this.composer.Case(operand, "1", "0"), typeof(int));

        return Operand.OfCondition(SqlFragment.Of(number.Sql, " = 1"), SqlFragment.Of(number.Sql, " = 0"), Precedence.Comparison);
    }

    private SubqueryFragment ToSubquery(Expression expression, bool isList, Expression whole)
    {
        if (this.rows.Contains(expression))
        {
            throw Unsupported(whole, "the query uses a row of the outer query, use Sql.Outer for its columns");
        }

        var query = (Query)Guard.NotNull(ValueReader.Read(expression), "query");

        return query.Dialect.Kind == this.dialect.Kind
            ? new SubqueryFragment(query.State.Clone(), isList)
            : throw new ArgumentException($"A query for {query.Dialect.ServerName} can't be used in one for {this.dialect.ServerName}.");
    }
}
