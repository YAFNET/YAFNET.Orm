// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

using YAF.Orm.Attributes;

namespace YAF.Orm.Models;

/// <summary>
/// Builds the model of a class from its properties and attributes.
/// </summary>
internal static class EntityModelBuilder
{
    public static EntityModel Build(Type type)
    {
        if (typeof(Query).IsAssignableFrom(type))
        {
            throw new ArgumentException($"{type} is a query and no entity. Use Delete(query) to delete its rows, or Select(query) to read them.");
        }

        var properties = FindProperties(type);
        var references = properties.Where(property => Attribute.IsDefined(property, typeof(ReferenceAttribute), true)).ToList();
        var columnProperties = properties.Except(references).Where(IsColumn).ToList();

        if (columnProperties.Count == 0)
        {
            throw new InvalidOperationException($"{type} has no property that can be a column.");
        }

        var unsupported = columnProperties.Find(property => !IsSupported(property.PropertyType));

        if (unsupported != null)
        {
            throw new InvalidOperationException(
                $"The type {unsupported.PropertyType} of {type}.{unsupported.Name} can't be a column. Mark the property with Ignore or Reference.");
        }

        var key = FindPrimaryKey(type, columnProperties);
        var columns = columnProperties.Select(property => new ColumnModel(property, key.Contains(property))).ToList();

        var name = type.Name;
        var arity = name.IndexOf('`');

        if (arity > 0)
        {
            name = name.Substring(0, arity);
        }

        return new EntityModel(
            type,
            name,
            type.GetCustomAttribute<AliasAttribute>(false)?.Name ?? name,
            columns,
            [.. key.Select(property => columns.Single(column => column.Property == property))],
            [.. FindUniqueConstraints(type, columns)],
            [.. FindCompositeIndexes(type, columns)],
            references);
    }

    /// <summary>
    /// Gets the public properties, those of the base classes first. An override keeps the place of the property it overrides.
    /// </summary>
    public static List<PropertyInfo> FindProperties(Type type)
    {
        var hierarchy = new Stack<Type>();

        for (var current = type; current != null && current != typeof(object); current = current.BaseType)
        {
            hierarchy.Push(current);
        }

        var result = new List<PropertyInfo>();

        foreach (var level in hierarchy)
        {
            var declared = level
                .GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Where(property => property.GetIndexParameters().Length == 0)
                .OrderBy(property => property.MetadataToken);

            foreach (var property in declared)
            {
                var position = result.FindIndex(other => other.Name == property.Name);

                if (position < 0)
                {
                    result.Add(property);
                }
                else if (!IsPartialOverride(property, result[position]))
                {
                    result[position] = property;
                }
            }
        }

        return result;
    }

    /// <summary>
    /// An override of only the getter or only the setter has no other accessor, the overridden property has both.
    /// Both call the override.
    /// </summary>
    private static bool IsPartialOverride(PropertyInfo property, PropertyInfo overridden)
    {
        var accessor = property.GetMethod ?? property.SetMethod!;

        return accessor.GetBaseDefinition() != accessor
               && HasBothAccessors(overridden)
               && !HasBothAccessors(property);
    }

    private static bool HasBothAccessors(PropertyInfo property)
    {
        return property.GetMethod is { IsPublic: true } && property.SetMethod is { IsPublic: true };
    }

    private static bool IsColumn(PropertyInfo property)
    {
        return HasBothAccessors(property) && !Attribute.IsDefined(property, typeof(IgnoreAttribute), true);
    }

    private static bool IsSupported(Type propertyType)
    {
        var type = Nullable.GetUnderlyingType(propertyType) ?? propertyType;

        return type.IsEnum
               || type == typeof(int) || type == typeof(string) || type == typeof(bool) || type == typeof(DateTime)
               || type == typeof(short) || type == typeof(byte) || type == typeof(byte[]) || type == typeof(Guid)
               || type == typeof(long) || type == typeof(decimal) || type == typeof(double) || type == typeof(float)
               || type == typeof(TimeSpan) || type == typeof(DateTimeOffset);
    }

    private static List<PropertyInfo> FindPrimaryKey(Type type, List<PropertyInfo> properties)
    {
        if (type.GetCustomAttribute<CompositePrimaryKeyAttribute>(true) is { } composite)
        {
            return [.. composite.PropertyNames.Select(name => FindProperty(type, properties, name, nameof(CompositePrimaryKeyAttribute)))];
        }

        var marked = properties.Where(property => Attribute.IsDefined(property, typeof(PrimaryKeyAttribute), true)).ToList();

        if (marked.Count > 0)
        {
            return marked;
        }

        var generated = properties.Where(property => Attribute.IsDefined(property, typeof(AutoIncrementAttribute), true)).ToList();

        return generated.Count > 0
            ? generated
            : [.. properties.Where(property => string.Equals(property.Name, "Id", StringComparison.OrdinalIgnoreCase)).Take(1)];
    }

    private static IEnumerable<IReadOnlyList<ColumnModel>> FindUniqueConstraints(Type type, List<ColumnModel> columns)
    {
        return type.GetCustomAttributes<UniqueConstraintAttribute>(true)
            .Select(constraint => FindColumns(type, columns, constraint.PropertyNames, nameof(UniqueConstraintAttribute)));
    }

    private static IEnumerable<CompositeIndexModel> FindCompositeIndexes(Type type, List<ColumnModel> columns)
    {
        foreach (var index in type.GetCustomAttributes<CompositeIndexAttribute>(true))
        {
            var found = FindColumns(type, columns, index.PropertyNames, nameof(CompositeIndexAttribute));

            yield return found.Count > 1 && found.Distinct().Count() == found.Count
                ? new CompositeIndexModel(found, index.Unique)
                : throw new InvalidOperationException(
                    $"{nameof(CompositeIndexAttribute)} of {type} needs at least two different properties. For one property use the attribute Index.");
        }
    }

    private static IReadOnlyList<ColumnModel> FindColumns(Type type, List<ColumnModel> columns, IReadOnlyList<string> names, string attribute)
    {
        var properties = columns.ConvertAll(column => column.Property);

        return
        [
            .. names
                .Select(name => FindProperty(type, properties, name, attribute))
                .Select(property => columns.Single(column => column.Property == property))
        ];
    }

    private static PropertyInfo FindProperty(Type type, List<PropertyInfo> properties, string name, string attribute)
    {
        return properties.Find(property => property.Name == name)
               ?? throw new InvalidOperationException($"{attribute} of {type} names '{name}', but this is no property with a column.");
    }
}
