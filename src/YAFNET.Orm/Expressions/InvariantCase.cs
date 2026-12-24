// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System.Linq.Expressions;
using System.Reflection;

namespace YAF.Orm.Expressions;

/// <summary>
/// Uses the invariant culture for ToLower and ToUpper of a value. With a Turkish culture the lower case of I is not i, the database
/// would not find the text.
/// </summary>
internal sealed class InvariantCase : ExpressionVisitor
{
    private static readonly InvariantCase Rewriter = new();

    private static readonly MethodInfo ToLower = typeof(string).GetMethod(nameof(string.ToLowerInvariant))!;

    private static readonly MethodInfo ToUpper = typeof(string).GetMethod(nameof(string.ToUpperInvariant))!;

    private InvariantCase()
    {
    }

    public static Expression Rewrite(Expression expression)
    {
        return Rewriter.Visit(expression);
    }

    /// <summary>
    /// Checks for ToLower() and ToUpper(). A call that names its culture is not changed.
    /// </summary>
    public static bool IsCultureCall(MethodInfo method)
    {
        return method.DeclaringType == typeof(string)
               && method.Name is nameof(string.ToLower) or nameof(string.ToUpper)
               && method.GetParameters().Length == 0;
    }

    public static string Change(string text, MethodInfo method)
    {
        return method.Name == nameof(string.ToUpper) ? text.ToUpperInvariant() : text.ToLowerInvariant();
    }

    protected override Expression VisitMethodCall(MethodCallExpression node)
    {
        if (!IsCultureCall(node.Method))
        {
            return base.VisitMethodCall(node);
        }

        return Expression.Call(this.Visit(node.Object), node.Method.Name == nameof(string.ToUpper) ? ToUpper : ToLower);
    }
}
