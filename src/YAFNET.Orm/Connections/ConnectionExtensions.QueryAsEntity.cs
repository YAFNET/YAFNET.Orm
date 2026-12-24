// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.ComponentModel;
using System.Data;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;

namespace YAF.Orm;

/// <content>
/// A query fits the type parameter of a method that writes an entity. These overloads make this an error of the compiler. They are not generic, so a
/// call with an entity or with a type argument never uses them. With a language version before C# 13 the priority is ignored; then the model of the
/// class throws an ArgumentException.
/// </content>
public static partial class ConnectionExtensions
{
#pragma warning disable S1133 // the methods are not old, Obsolete makes the call an error of the compiler

    private const string QueryIsNoEntity = "A query is no entity. Use Delete(query) to delete its rows, or Select(query) to read them.";

    /// <summary>
    /// A query is no entity, this call does not compile.
    /// </summary>
    /// <param name="db">The connection.</param>
    /// <param name="query">The query.</param>
    /// <param name="selectIdentity">Not used.</param>
    /// <returns>Nothing.</returns>
    /// <exception cref="ArgumentException">Always.</exception>
    [Obsolete(QueryIsNoEntity, true)]
    [EditorBrowsable(EditorBrowsableState.Never)]
    [OverloadResolutionPriority(1)]
    public static long Insert(this IDbConnection db, Query query, bool selectIdentity = false)
    {
        throw new ArgumentException(QueryIsNoEntity, nameof(query));
    }

    /// <summary>
    /// A query is no entity, this call does not compile.
    /// </summary>
    /// <param name="db">The connection.</param>
    /// <param name="query">The query.</param>
    /// <param name="selectIdentity">Not used.</param>
    /// <param name="token">Not used.</param>
    /// <returns>Nothing.</returns>
    /// <exception cref="ArgumentException">Always.</exception>
    [Obsolete(QueryIsNoEntity, true)]
    [EditorBrowsable(EditorBrowsableState.Never)]
    [OverloadResolutionPriority(1)]
    public static Task<long> InsertAsync(this IDbConnection db, Query query, bool selectIdentity = false, CancellationToken token = default)
    {
        throw new ArgumentException(QueryIsNoEntity, nameof(query));
    }

    /// <summary>
    /// A query is no entity, this call does not compile.
    /// </summary>
    /// <param name="db">The connection.</param>
    /// <param name="query">The query.</param>
    /// <returns>Nothing.</returns>
    /// <exception cref="ArgumentException">Always.</exception>
    [Obsolete(QueryIsNoEntity, true)]
    [EditorBrowsable(EditorBrowsableState.Never)]
    [OverloadResolutionPriority(1)]
    public static int Update(this IDbConnection db, Query query)
    {
        throw new ArgumentException(QueryIsNoEntity, nameof(query));
    }

    /// <summary>
    /// A query is no entity, this call does not compile.
    /// </summary>
    /// <param name="db">The connection.</param>
    /// <param name="query">The query.</param>
    /// <param name="token">Not used.</param>
    /// <returns>Nothing.</returns>
    /// <exception cref="ArgumentException">Always.</exception>
    [Obsolete(QueryIsNoEntity, true)]
    [EditorBrowsable(EditorBrowsableState.Never)]
    [OverloadResolutionPriority(1)]
    public static Task<int> UpdateAsync(this IDbConnection db, Query query, CancellationToken token = default)
    {
        throw new ArgumentException(QueryIsNoEntity, nameof(query));
    }

    /// <summary>
    /// A query is no entity, this call does not compile.
    /// </summary>
    /// <param name="db">The connection.</param>
    /// <param name="query">The query.</param>
    /// <returns>Nothing.</returns>
    /// <exception cref="ArgumentException">Always.</exception>
    [Obsolete(QueryIsNoEntity, true)]
    [EditorBrowsable(EditorBrowsableState.Never)]
    [OverloadResolutionPriority(1)]
    public static bool Upsert(this IDbConnection db, Query query)
    {
        throw new ArgumentException(QueryIsNoEntity, nameof(query));
    }

    /// <summary>
    /// A query is no entity, this call does not compile.
    /// </summary>
    /// <param name="db">The connection.</param>
    /// <param name="query">The query.</param>
    /// <param name="token">Not used.</param>
    /// <returns>Nothing.</returns>
    /// <exception cref="ArgumentException">Always.</exception>
    [Obsolete(QueryIsNoEntity, true)]
    [EditorBrowsable(EditorBrowsableState.Never)]
    [OverloadResolutionPriority(1)]
    public static Task<bool> UpsertAsync(this IDbConnection db, Query query, CancellationToken token = default)
    {
        throw new ArgumentException(QueryIsNoEntity, nameof(query));
    }

#pragma warning restore S1133
}
