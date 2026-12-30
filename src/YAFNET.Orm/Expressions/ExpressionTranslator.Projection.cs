// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;

using YAF.Orm.Text;

namespace YAF.Orm.Expressions;

/// <content>
/// Lists of values for SELECT, GROUP BY and ORDER BY.
/// </content>
internal sealed partial class ExpressionTranslator
{
    /// <summary>
    /// Translates the lambda to the columns of a SELECT: a value, an entity, or an object with several of them.
    /// </summary>
    public List<SelectItem> ToSelectItems()
    {
        var result = new List<SelectItem>();
        var body = PropertyExpression.StripConversions(this.lambda.Body);

        switch (body)
        {
            case NewExpression creation when creation.Members != null || this.rows.Contains(creation):
                var parameters = creation.Constructor!.GetParameters();

                for (var i = 0; i < creation.Arguments.Count; i++)
                {
                    this.AddSelectItem(result, creation.Arguments[i], creation.Members == null ? parameters[i].Name : creation.Members[i].Name);
                }

                break;
            case MemberInitExpression { NewExpression.Arguments.Count: 0 } initializer:
                foreach (var binding in initializer.Bindings)
                {
                    var assignment = binding as MemberAssignment
                                     ?? throw Unsupported(initializer, $"{binding.Member.Name} is not a simple assignment");

                    this.AddSelectItem(result, assignment.Expression, assignment.Member.Name);
                }

                break;
            default:
                this.AddSelectItem(result, body, null);
                break;
        }

        return result.Count > 0 ? result : throw Unsupported(this.lambda, "it selects nothing");
    }

    /// <summary>
    /// Translates the lambda to one or more expressions for GROUP BY or ORDER BY, and tells which are dates.
    /// </summary>
    public List<(SqlFragment Sql, bool IsDate)> ToKeys()
    {
        var body = PropertyExpression.StripConversions(this.lambda.Body);

        return body is NewExpression { Members: not null } creation
            ? [.. creation.Arguments.Select(this.ToKey)]
            : [this.ToKey(body)];
    }

    private (SqlFragment Sql, bool IsDate) ToKey(Expression expression)
    {
        var operand = this.Visit(expression);

        return operand.IsConstant
            ? throw Unsupported(expression, "it is the same for all rows")
            : (this.composer.ToValue(operand), IsDate(operand.Type));
    }

    private void AddSelectItem(List<SelectItem> result, Expression expression, string? name)
    {
        if (this.FindSource(expression) is { } source)
        {
            result.AddRange(source.Model.Columns.Select(column => new SelectItem(new ColumnFragment(source.Reference, column), null)));
            return;
        }

        result.Add(new SelectItem(this.ToValue(expression), name));
    }
}
