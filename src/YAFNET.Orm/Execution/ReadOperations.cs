// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

using YAF.Orm.Models;
using YAF.Orm.Reading;

namespace YAF.Orm.Execution;

/// <summary>
/// The reading methods that need more than one statement or change the result.
/// </summary>
internal static class ReadOperations
{
    /// <summary>
    /// Reads the first row, or gets the default value of the type if there is none.
    /// </summary>
    public static async ValueTask<T?> ReadFirstOrDefaultAsync<T>(this CommandExecutor executor, SqlStatement statement, RowShape shape = RowShape.Row)
    {
        return (await executor.ReadFirstAsync<T>(statement, shape).ConfigureAwait(false)).Value;
    }

    public static async ValueTask<bool> ExistsAsync(this CommandExecutor executor, Query query)
    {
        var statement = ReadStatements.ForExists(executor.Dialect, query);

        return (await executor.ReadFirstAsync<object>(statement, RowShape.FirstColumns).ConfigureAwait(false)).IsFound;
    }

    public static ValueTask<long> CountAsync(this CommandExecutor executor, Query query)
    {
        return executor.ReadFirstOrDefaultAsync<long>(ReadStatements.ForCount(executor.Dialect, query), RowShape.FirstColumns);
    }

    /// <summary>
    /// Reads the rows with the keys. Without a key no statement runs.
    /// </summary>
    public static async ValueTask<List<T>> ReadByIdsAsync<T>(this CommandExecutor executor, IEnumerable ids)
    {
        var key = KeyCondition.GetSingleKey(EntityModel.For<T>());
        object?[] values = [.. Guard.NotNull(ids, nameof(ids)).Cast<object?>()];

        return values.Length == 0
            ? []
            : await executor.ReadAsync<T>(ReadStatements.ByValues<T>(executor.Dialect, key, values).ToSql()).ConfigureAwait(false);
    }

    public static async ValueTask<HashSet<T>> ReadSetAsync<T>(this CommandExecutor executor, SqlStatement statement)
    {
        return [.. await executor.ReadAsync<T>(statement, RowShape.FirstColumns).ConfigureAwait(false)];
    }

    public static async ValueTask<Dictionary<TKey, TValue>> ReadDictionaryAsync<TKey, TValue>(this CommandExecutor executor, SqlStatement statement)
        where TKey : notnull
    {
        var rows = await executor.ReadAsync<(TKey Key, TValue Value)>(statement, RowShape.FirstColumns).ConfigureAwait(false);
        var result = new Dictionary<TKey, TValue>(rows.Count);

        foreach (var (key, value) in rows)
        {
            if (key is null)
            {
                throw new InvalidOperationException("A key of the dictionary is NULL.");
            }

            if (result.ContainsKey(key))
            {
                throw new InvalidOperationException($"The key '{key}' is in the result more than once. Use Lookup for several values of a key.");
            }

            result.Add(key, value);
        }

        return result;
    }

    public static async ValueTask<ILookup<TKey, TValue>> ReadLookupAsync<TKey, TValue>(this CommandExecutor executor, SqlStatement statement)
    {
        var rows = await executor.ReadAsync<(TKey Key, TValue Value)>(statement, RowShape.FirstColumns).ConfigureAwait(false);

        return rows.ToLookup(row => row.Key, row => row.Value);
    }

    /// <summary>
    /// Reads entities and fills their navigation properties, one level and with one query for each of them.
    /// </summary>
    public static async ValueTask<List<T>> LoadAsync<T>(this CommandExecutor executor, SqlStatement statement)
        where T : class
    {
        var loaders = ReferenceLoader.For(EntityModel.For<T>());
        var entities = await executor.ReadAsync<T>(statement).ConfigureAwait(false);

        if (entities.Count > 0)
        {
            foreach (var loader in loaders)
            {
                await loader.LoadAsync(executor, entities).ConfigureAwait(false);
            }
        }

        return entities;
    }

    public static async ValueTask<T?> LoadByIdAsync<T>(this CommandExecutor executor, object id)
        where T : class
    {
        return (await executor.LoadAsync<T>(ReadStatements.ById<T>(executor.Dialect, id).ToSql()).ConfigureAwait(false)).FirstOrDefault();
    }
}
