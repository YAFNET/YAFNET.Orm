// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Globalization;
using System.Reflection;

using SlimRow.Attributes;

namespace SlimRow.Models;

/// <summary>
/// Converts the value of a <see cref="DefaultAttribute"/> to the type of the column.
/// </summary>
internal static class DefaultValueConverter
{
    public static object? Convert(DefaultAttribute attribute, PropertyInfo property)
    {
        if (attribute.Value == null)
        {
            return null;
        }

        var type = attribute.Type ?? Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;

        try
        {
            if (type == typeof(bool))
            {
                return ToBoolean(attribute.Value);
            }

            return type.IsEnum
                ? Enum.Parse(type, System.Convert.ToString(attribute.Value, CultureInfo.InvariantCulture)!)
                : System.Convert.ChangeType(attribute.Value, type, CultureInfo.InvariantCulture);
        }
        catch (Exception exception) when (exception is FormatException or InvalidCastException or OverflowException or ArgumentException)
        {
            throw new InvalidOperationException(
                $"The default value '{attribute.Value}' of {property.DeclaringType}.{property.Name} is no {type.Name}.",
                exception);
        }
    }

    private static bool ToBoolean(object value)
    {
        return System.Convert.ToString(value, CultureInfo.InvariantCulture) switch
        {
            "1" => true,
            "0" => false,
            var text => bool.Parse(text!)
        };
    }
}
