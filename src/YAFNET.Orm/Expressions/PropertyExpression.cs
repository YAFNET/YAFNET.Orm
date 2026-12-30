// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;

using YAF.Orm.Models;

namespace YAF.Orm.Expressions;

/// <summary>
/// Reads lambdas that only name a property, for example x => x.Name.
/// </summary>
internal static class PropertyExpression
{
    public static ColumnModel FindColumn(LambdaExpression property)
    {
        Guard.NotNull(property, nameof(property));

        return StripConversions(property.Body) is MemberExpression { Expression: { } instance } member
               && StripConversions(instance) == property.Parameters[0]
            ? GetColumn(EntityModel.For(property.Parameters[0].Type), member)
            : throw new NotSupportedException($"'{property}' does not name a property of {property.Parameters[0].Type.Name}.");
    }

    /// <summary>
    /// Reads one property, or several in an anonymous object: x => new { x.A, x.B }.
    /// </summary>
    public static IReadOnlyList<ColumnModel> FindColumns(LambdaExpression properties)
    {
        Guard.NotNull(properties, nameof(properties));

        return StripConversions(properties.Body) is NewExpression list && list.Arguments.Count > 0
            ? [.. list.Arguments.Select(argument => FindColumn(Expression.Lambda(argument, properties.Parameters)))]
            : [FindColumn(properties)];
    }

    public static ColumnModel GetColumn(EntityModel model, MemberExpression member)
    {
        return model.FindColumn(member.Member.Name)
               ?? throw new NotSupportedException($"'{member}' can't be translated to SQL, {model.Name}.{member.Member.Name} is not a column.");
    }

    public static Expression StripConversions(Expression expression)
    {
        while (expression is UnaryExpression { NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked or ExpressionType.TypeAs, Method: null } conversion)
        {
            expression = conversion.Operand;
        }

        return expression;
    }
}
