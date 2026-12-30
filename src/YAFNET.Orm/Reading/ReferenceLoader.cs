// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;

using YAF.Orm.Execution;
using YAF.Orm.Models;
using YAF.Orm.Text;

namespace YAF.Orm.Reading;

/// <summary>
/// Fills a navigation property of several entities with one query.
/// </summary>
internal abstract class ReferenceLoader
{
    private static readonly ConcurrentDictionary<Type, IReadOnlyList<ReferenceLoader>> Loaders = new();

    /// <summary>
    /// Gets the loaders for the navigation properties of a class.
    /// </summary>
    public static IReadOnlyList<ReferenceLoader> For(EntityModel model)
    {
        return Loaders.GetOrAdd(model.Type, _ => CreateAll(model));
    }

    public abstract ValueTask LoadAsync<T>(CommandExecutor executor, IReadOnlyList<T> entities)
        where T : class;

    private static IReadOnlyList<ReferenceLoader> CreateAll(EntityModel model)
    {
        return [.. model.References.Select(property => Create(model, property))];
    }

    private static ReferenceLoader Create(EntityModel model, PropertyInfo property)
    {
        if (property.GetSetMethod() == null)
        {
            throw new InvalidOperationException($"The reference {model.Name}.{property.Name} has no public setter.");
        }

        var type = property.PropertyType;
        var isList = type.IsGenericType && type.IsAssignableFrom(typeof(List<>).MakeGenericType(type.GetGenericArguments()[0]));
        var target = EntityModel.For(isList ? type.GetGenericArguments()[0] : type);

        // the foreign key is in this table, or in the other one
        var own = isList ? null : FindForeignKey(model, target, property);
        var column = own ?? KeyCondition.GetSingleKey(model);
#pragma warning disable S2234 // the other direction: the foreign key of the target to this table
        var targetColumn = own != null
            ? KeyCondition.GetSingleKey(target)
            : FindForeignKey(target, model, null)
              ?? throw new InvalidOperationException(
                  $"The reference {model.Name}.{property.Name} needs a property with References or ForeignKey between {model.Name} and {target.Name}.");
#pragma warning restore S2234

        return (ReferenceLoader)Activator.CreateInstance(typeof(ReferenceLoader<>).MakeGenericType(target.Type), property, column, targetColumn, isList)!;
    }

    /// <summary>
    /// Finds the foreign key to a table. If there are several, the one with the name of the navigation property is used, for example
    /// Author and AuthorID.
    /// </summary>
    private static ColumnModel? FindForeignKey(EntityModel model, EntityModel target, PropertyInfo? property)
    {
        ColumnModel[] keys = [.. model.Columns.Where(column => column.ReferencedType == target.Type)];

        if (keys.Length < 2)
        {
            return keys.FirstOrDefault();
        }

        return (property == null
                   ? null
                   : Array.Find(keys, key => string.Equals(key.Property.Name, property.Name + "Id", StringComparison.OrdinalIgnoreCase)))
               ?? throw new InvalidOperationException(
                   $"{model.Name} has several foreign keys to {target.Name}: {string.Join(", ", keys.Select(key => key.Property.Name))}. It is not clear which one belongs to the reference{(property == null ? string.Empty : " " + property.Name)}.");
    }

    /// <summary>
    /// Compares keys, texts without upper and lower case.
    /// </summary>
    protected sealed class KeyComparer : IEqualityComparer<object>
    {
        public static KeyComparer Instance { get; } = new();

        bool IEqualityComparer<object>.Equals(object? x, object? y)
        {
            return x is string text ? string.Equals(text, y as string, StringComparison.OrdinalIgnoreCase) : Equals(x, y);
        }

        public int GetHashCode(object obj)
        {
            return obj is string text ? StringComparer.OrdinalIgnoreCase.GetHashCode(text) : obj.GetHashCode();
        }
    }
}

/// <summary>
/// Fills a navigation property of several entities, usually with one query.
/// </summary>
/// <typeparam name="TTarget">The class of the other table.</typeparam>
/// <param name="property">The navigation property.</param>
/// <param name="column">The column of the entities whose values are searched.</param>
/// <param name="targetColumn">The column of the other table that has these values.</param>
/// <param name="isList">True if the property is a list.</param>
internal sealed class ReferenceLoader<TTarget>(PropertyInfo property, ColumnModel column, ColumnModel targetColumn, bool isList) : ReferenceLoader
    where TTarget : class
{
    private readonly Action<object, object?> write = MemberWriter.For(property);

    public override async ValueTask LoadAsync<T>(CommandExecutor executor, IReadOnlyList<T> entities)
    {
        var found = new Dictionary<object, List<TTarget>>();

        foreach (var keys in Split(entities.Select(entity => ToKey(column, entity)).OfType<object>().Distinct(), executor.Dialect.MaxParameters))
        {
            var query = ReadStatements.ByValues<TTarget>(executor.Dialect, targetColumn, keys);
            var known = keys.ToDictionary(key => key, KeyComparer.Instance);

            foreach (var target in await executor.ReadAsync<TTarget>(query.ToSql()).ConfigureAwait(false))
            {
                // the database can find "de" for "DE", so the key in the query is not always the one of the row
                if (ToKey(targetColumn, target) is { } value && known.TryGetValue(value, out var key))
                {
                    if (!found.ContainsKey(key))
                    {
                        found.Add(key, []);
                    }

                    found[key].Add(target);
                }
            }
        }

        foreach (var entity in entities)
        {
            var matches = ToKey(column, entity) is { } key && found.TryGetValue(key, out var list) ? list : [];
            this.write(entity, isList ? matches.ToList() : matches.FirstOrDefault());
        }
    }

    /// <summary>
    /// Splits the keys for several queries. Usually it is one: only integers can be written without parameters, and texts that differ in upper and
    /// lower case only are not searched together, because it would not be clear for which of them a row was found.
    /// </summary>
    private static IEnumerable<List<object>> Split(IEnumerable<object> keys, int maxParameters)
    {
        var groups = keys
            .GroupBy(key => key, KeyComparer.Instance)
            .SelectMany(same => same.Select((key, number) => (Key: key, Number: number)))
            .GroupBy(item => item.Number, item => item.Key);

        foreach (var group in groups)
        {
            var rest = group.ToList();
            var size = rest.TrueForAll(ValueNormalizer.IsInteger) ? rest.Count : maxParameters;

            for (var start = 0; start < rest.Count; start += size)
            {
                yield return rest.GetRange(start, Math.Min(size, rest.Count - start));
            }
        }
    }

    /// <summary>
    /// The foreign key can have another integer type than the key.
    /// </summary>
    private static object? ToKey(ColumnModel column, object entity)
    {
        return ValueNormalizer.Normalize(column.GetValue(entity)) switch
        {
            int number => (long)number,
            var other => other
        };
    }
}
