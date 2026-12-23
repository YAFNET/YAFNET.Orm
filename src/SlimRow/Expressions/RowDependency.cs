// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;

namespace SlimRow.Expressions;

/// <summary>
/// Finds the parts of a lambda that belong to the SQL. All others are values that can be read before.
/// </summary>
internal sealed class RowDependency : ExpressionVisitor
{
    private readonly LambdaExpression lambda;

    private readonly HashSet<Expression> dependent = [];

    private readonly HashSet<ParameterExpression> innerParameters = [];

    private readonly HashSet<ParameterExpression> outerParameters = [];

    private int outerDepth;

    private int lambdaDepth;

    private bool found;

    public RowDependency(LambdaExpression lambda)
    {
        this.lambda = lambda;
        this.Visit(lambda.Body);
    }

    /// <summary>
    /// Checks if an expression uses a row or a function of <see cref="Sql"/>.
    /// </summary>
    public bool Contains(Expression expression)
    {
        return this.dependent.Contains(expression);
    }

    /// <summary>
    /// Gets the position of a parameter under the parameters of the same type. Parameters that are only used in Sql.Outer belong
    /// to the outer query and are counted there.
    /// </summary>
    public int GetOrdinal(ParameterExpression parameter, bool isOuter)
    {
        return this.lambda.Parameters
            .TakeWhile(other => other != parameter)
            .Count(other => other.Type == parameter.Type
                            && (isOuter
                                ? this.outerParameters.Contains(other)
                                : this.innerParameters.Contains(other) || !this.outerParameters.Contains(other)));
    }

    public override Expression? Visit(Expression? node)
    {
        if (node == null)
        {
            return null;
        }

        var before = this.found;
        this.found = false;
        base.Visit(node);

        if (this.found)
        {
            this.dependent.Add(node);
        }

        this.found |= before;

        return node;
    }

    protected override Expression VisitParameter(ParameterExpression node)
    {
        if (this.lambda.Parameters.Contains(node))
        {
            this.found = true;
            (this.outerDepth > 0 ? this.outerParameters : this.innerParameters).Add(node);
        }

        return node;
    }

    /// <summary>
    /// The functions of <see cref="Sql"/> in a lambda inside of this one belong to another query, it is built when the value is read.
    /// </summary>
    protected override Expression VisitLambda<T>(Expression<T> node)
    {
        this.lambdaDepth++;
        base.VisitLambda(node);
        this.lambdaDepth--;

        return node;
    }

    protected override Expression VisitMethodCall(MethodCallExpression node)
    {
        var isSql = this.lambdaDepth == 0 && node.Method.DeclaringType == typeof(Sql);
        var isOuter = isSql && node.Method.Name == nameof(Sql.Outer);

        this.outerDepth += isOuter ? 1 : 0;
        base.VisitMethodCall(node);
        this.outerDepth -= isOuter ? 1 : 0;

        this.found |= isSql;

        return node;
    }
}
