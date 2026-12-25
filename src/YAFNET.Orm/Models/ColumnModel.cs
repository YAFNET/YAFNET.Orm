// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Linq;
using System.Reflection;

using YAF.Orm.Attributes;

namespace YAF.Orm.Models;

/// <summary>
/// A column of a table and the property it belongs to.
/// </summary>
public sealed class ColumnModel
{
    /// <summary>
    /// Is compiled when it is needed: an application has many entities that are only read at its start.
    /// </summary>
    private Func<object?, object?>? reader;

    private readonly ColumnTypeAttribute[] declaredTypes;

    internal ColumnModel(PropertyInfo property, bool isPrimaryKey)
    {
        this.Property = property;
        this.ValueType = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
        this.Name = Get<AliasAttribute>(property)?.Name ?? property.Name;
        this.declaredTypes = [.. property.GetCustomAttributes<ColumnTypeAttribute>(true)];
        this.IsPrimaryKey = isPrimaryKey;
        this.IsAutoIncrement = Has<AutoIncrementAttribute>(property);
        this.IsComputed = Has<ComputeAttribute>(property);
        this.IsRequired = Has<RequiredAttribute>(property) || Has<System.ComponentModel.DataAnnotations.RequiredAttribute>(property);
        this.IsMaxText = Has<MaxTextAttribute>(property);
        this.IsEnumText = this.ValueType.IsEnum && Has<EnumAsTextAttribute>(property);
        this.MaxLength = Get<StringLengthAttribute>(property)?.Length;
        this.IsNullable = !this.IsRequired && !isPrimaryKey
                          && (!property.PropertyType.IsValueType || this.ValueType != property.PropertyType);

        var defaultAttribute = Get<DefaultAttribute>(property);
        this.HasDefault = defaultAttribute != null;
        this.DefaultValue = defaultAttribute == null ? null : DefaultValueConverter.Convert(defaultAttribute, property);

        var index = Get<IndexAttribute>(property);
        this.Index = index == null ? null : new IndexModel(this, index.Unique, index.NonClustered);

        var foreignKey = Get<ForeignKeyAttribute>(property);
        this.ReferencedType = foreignKey?.Type ?? Get<ReferencesAttribute>(property)?.Type;
        this.OnDelete = foreignKey?.OnDelete;
    }

    /// <summary>
    /// Gets the property.
    /// </summary>
    public PropertyInfo Property { get; }

    /// <summary>
    /// Gets the name of the column before the naming strategy is applied.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Gets the type of the values, without <see cref="Nullable{T}"/>.
    /// </summary>
    public Type ValueType { get; }

    /// <summary>
    /// Gets a value indicating whether the column can be NULL.
    /// </summary>
    public bool IsNullable { get; }

    /// <summary>
    /// Gets a value indicating whether the property is marked as required, with the attribute of this library or the one of .NET.
    /// </summary>
    public bool IsRequired { get; }

    /// <summary>
    /// Gets a value indicating whether the column is the primary key or a part of it.
    /// </summary>
    public bool IsPrimaryKey { get; }

    /// <summary>
    /// Gets a value indicating whether the database generates the value.
    /// </summary>
    public bool IsAutoIncrement { get; }

    /// <summary>
    /// Gets a value indicating whether the column is computed by the database and never written.
    /// </summary>
    public bool IsComputed { get; }

    /// <summary>
    /// Gets a value indicating whether the column has the longest text type.
    /// </summary>
    public bool IsMaxText { get; }

    /// <summary>
    /// Gets a value indicating whether an enum is stored with its name.
    /// </summary>
    public bool IsEnumText { get; }

    /// <summary>
    /// Gets the length of a string column, or null if it was not given.
    /// </summary>
    public int? MaxLength { get; }

    /// <summary>
    /// Gets a value indicating whether the column has a DEFAULT. It can be DEFAULT NULL.
    /// </summary>
    public bool HasDefault { get; }

    /// <summary>
    /// Gets the value of the DEFAULT, converted to the type of the column.
    /// </summary>
    public object? DefaultValue { get; }

    /// <summary>
    /// Gets the index of the column, or null.
    /// </summary>
    public IndexModel? Index { get; }

    /// <summary>
    /// Gets the model a foreign key points to, or null.
    /// </summary>
    public Type? ReferencedType { get; }

    /// <summary>
    /// Gets the rule of the foreign key for deleted rows, or null.
    /// </summary>
    public string? OnDelete { get; }

    /// <summary>
    /// Reads the value of the property.
    /// </summary>
    /// <param name="entity">The entity.</param>
    /// <returns>The value as it is stored: the name of an enum if the column wants it, otherwise the value of the property.</returns>
    public object? GetValue(object entity)
    {
        return this.ToStoredValue((this.reader ??= MemberReader.For(this.Property))(entity));
    }

    /// <summary>
    /// Gets the type a <see cref="ColumnTypeAttribute"/> gives for a database.
    /// </summary>
    /// <param name="database">The database.</param>
    /// <returns>The type, or null for the usual one.</returns>
    public string? GetDeclaredType(DatabaseKind database)
    {
        return Array.Find(this.declaredTypes, attribute => attribute.Database == database)?.Type;
    }

    /// <inheritdoc />
    public override string ToString()
    {
        return this.Name;
    }

    /// <summary>
    /// Changes an enum, or the number of one, to its name if the column stores the name.
    /// </summary>
    internal object? ToStoredValue(object? value)
    {
        return value == null || !this.IsEnumText || value is string
            ? value
            : Enum.ToObject(this.ValueType, value).ToString();
    }

    private static T? Get<T>(PropertyInfo property)
        where T : Attribute
    {
        return property.GetCustomAttribute<T>(true);
    }

    private static bool Has<T>(PropertyInfo property)
        where T : Attribute
    {
        return Attribute.IsDefined(property, typeof(T), true);
    }
}
