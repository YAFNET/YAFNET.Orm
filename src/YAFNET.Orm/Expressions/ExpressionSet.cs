// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System.Collections.Generic;
using System.Linq.Expressions;

namespace YAF.Orm.Expressions;

/// <summary>
/// A set of the nodes of a lambda. The first hash code of a new object is slow and most lambdas are small, so a few nodes are searched one
/// after the other.
/// </summary>
internal sealed class ExpressionSet
{
    private const int MaxSearched = 32;

    private readonly List<Expression> few = [];

    private HashSet<Expression>? many;

    public void Add(Expression expression)
    {
        if (this.many != null)
        {
            this.many.Add(expression);
            return;
        }

        this.few.Add(expression);

        if (this.few.Count > MaxSearched)
        {
            this.many = [.. this.few];
        }
    }

    public bool Contains(Expression expression)
    {
        if (this.many != null)
        {
            return this.many.Contains(expression);
        }

#pragma warning disable S3267 // called for every part of a lambda, Any would create a delegate each time
        foreach (var other in this.few)
#pragma warning restore S3267
        {
            if (other == expression)
            {
                return true;
            }
        }

        return false;
    }
}
