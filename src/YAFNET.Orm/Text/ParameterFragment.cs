// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;

namespace YAF.Orm.Text;

/// <summary>
/// A value. It is written as a parameter, or as a literal if the text has to contain the values.
/// </summary>
internal sealed class ParameterFragment : SqlFragment
{
    public ParameterFragment(object? value, Type type, bool isListItem = false, bool isNamed = false)
    {
        this.Value = value;
        this.Type = Nullable.GetUnderlyingType(type) ?? type;
        this.IsListItem = isListItem;
        this.IsNamed = isNamed;
    }

    public object? Value { get; }

    public Type Type { get; }

    /// <summary>
    /// Gets a value indicating whether the value belongs to an IN list. Integers of a list are written as numbers if there are
    /// more values than the database allows parameters.
    /// </summary>
    public bool IsListItem { get; }

    /// <summary>
    /// Gets a value indicating whether the value comes from a parameter in a SQL text. If the text uses it several times, it is
    /// still one parameter.
    /// </summary>
    public bool IsNamed { get; }

    /// <summary>
    /// Gets the name with the leading @, or null if the parameter gets a number.
    /// </summary>
    public string? Name { get; init; }

    internal override void WriteTo(SqlWriter writer)
    {
        writer.WriteValue(this);
    }
}
