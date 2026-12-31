// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Globalization;
using System.Reflection;

using YAF.Orm.Attributes;

namespace YAF.Orm.Models;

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
            var text = System.Convert.ToString(attribute.Value, CultureInfo.InvariantCulture)!;

            if (type.IsEnum)
            {
                return Enum.Parse(type, text);
            }

            if (type == typeof(Guid))
            {
                return Guid.Parse(text);
            }

            if (type == typeof(TimeSpan))
            {
                return TimeSpan.Parse(text, CultureInfo.InvariantCulture);
            }

            if (type == typeof(DateTimeOffset))
            {
                // without an offset it is in UTC, not in the time zone of the computer
                return DateTimeOffset.Parse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal);
            }

            return type == typeof(bool)
                ? ToBoolean(text)
                : System.Convert.ChangeType(attribute.Value, type, CultureInfo.InvariantCulture);
        }
        catch (Exception exception) when (exception is FormatException or InvalidCastException or OverflowException or ArgumentException)
        {
            throw new InvalidOperationException(
                $"The default value '{attribute.Value}' of {property.DeclaringType}.{property.Name} is no {type.Name}.",
                exception);
        }
    }

    private static bool ToBoolean(string text)
    {
        return text switch
        {
            "1" => true,
            "0" => false,
            _ => bool.Parse(text)
        };
    }
}
