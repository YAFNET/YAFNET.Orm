// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;

namespace YAF.Orm.Attributes;

/// <summary>
/// The DEFAULT of the column. The database uses it for a column that is missing in a statement, for example when a column is added to a table that
/// has rows.
/// </summary>
/// <remarks>
/// An INSERT of the library writes all columns that the database does not generate or compute. A property that is null is NULL in the row and not
/// the default. For a default value of new entities, set it in the class.
/// </remarks>
[AttributeUsage(AttributeTargets.Property)]
public sealed class DefaultAttribute : Attribute
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DefaultAttribute"/> class with a number.
    /// </summary>
    /// <param name="value">The number.</param>
    public DefaultAttribute(int value)
    {
        this.Value = value;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="DefaultAttribute"/> class with a number.
    /// </summary>
    /// <param name="value">The number.</param>
    public DefaultAttribute(double value)
    {
        this.Value = value;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="DefaultAttribute"/> class with a text.
    /// </summary>
    /// <param name="value">The text, or null for DEFAULT NULL.</param>
    public DefaultAttribute(string? value)
    {
        this.Value = value;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="DefaultAttribute"/> class with a value of another type.
    /// </summary>
    /// <param name="type">The type of the value, for example bool.</param>
    /// <param name="value">The value as text in the invariant culture; for bool 0, 1, true or false.</param>
    public DefaultAttribute(Type type, string value)
    {
        this.Type = type;
        this.Value = value;
    }

    /// <summary>
    /// Gets the type of the value if it was given.
    /// </summary>
    public Type? Type { get; }

    /// <summary>
    /// Gets the value as it was given.
    /// </summary>
    public object? Value { get; }
}
