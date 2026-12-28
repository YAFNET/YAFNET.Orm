// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;

namespace YAF.Orm.Reading;

/// <summary>
/// Converts a value from the type of the database to the one of the result. The conversion is a part of the compiled row reader.
/// </summary>
internal static class ValueConversion
{
    private static readonly ConstructorInfo InvalidCast = typeof(InvalidCastException).GetConstructor([typeof(string)])!;

    /// <summary>
    /// Gets the expression of the converted value. A number that does not fit throws, a fraction is cut off like by a cast in C#.
    /// Without a conversion the expression throws, not this method: a NULL can be read as any type, and a driver has to give it some type.
    /// </summary>
    public static Expression Convert(Expression value, Type target)
    {
        var source = value.Type;

        if (source == target)
        {
            return value;
        }

        if (target == typeof(object))
        {
            return Expression.Convert(value, typeof(object));
        }

        if (IsNumber(source) && IsNumber(target))
        {
            return target == typeof(float)
                ? Call(nameof(ToSingle), Expression.Convert(value, typeof(double)))
                : Expression.ConvertChecked(value, target);
        }

        if (target == typeof(bool) && IsNumber(source))
        {
            return Expression.NotEqual(value, Expression.Default(source));
        }

        if (source == typeof(bool) && IsNumber(target))
        {
            return Expression.ConvertChecked(Expression.Condition(value, Expression.Constant(1), Expression.Constant(0)), target);
        }

        if (target == typeof(TimeSpan) && IsNumber(source))
        {
            return Call(nameof(ToTimeSpan), Expression.ConvertChecked(value, typeof(long)));
        }

        return ConvertSpecial(value, target)
               ?? Expression.Throw(Expression.New(InvalidCast, Expression.Constant($"The type {source} can't be read as {target}.")), target);
    }

    private static Expression? ConvertSpecial(Expression value, Type target)
    {
        var source = value.Type;

        if (target == typeof(string) && (IsNumber(source) || source == typeof(Guid)))
        {
            return Call(nameof(ToText), Expression.Convert(value, typeof(IFormattable)));
        }

        if (target == typeof(Guid))
        {
            if (source == typeof(string))
            {
                return Expression.Call(typeof(Guid), nameof(Guid.Parse), null, value);
            }

            return source == typeof(byte[]) ? Expression.New(typeof(Guid).GetConstructor([typeof(byte[])])!, value) : null;
        }

        if (target == typeof(char) && source == typeof(string))
        {
            return Call(nameof(ToCharacter), value);
        }

        if (target == typeof(DateTime) && source == typeof(DateTimeOffset))
        {
            return Expression.Property(value, nameof(DateTimeOffset.UtcDateTime));
        }

        return target == typeof(DateTimeOffset) && source == typeof(DateTime)
            ? Expression.New(typeof(DateTimeOffset).GetConstructor([typeof(DateTime)])!, value)
            : null;
    }

    /// <summary>
    /// Finds the value of an enum by its name.
    /// </summary>
    public static T ParseEnum<T>(string text)
        where T : struct
    {
        return Enum.TryParse<T>(text, out var value)
            ? value
            : throw new FormatException($"'{text}' is no {typeof(T).Name}.");
    }

    private static MethodCallExpression Call(string method, Expression value)
    {
        return Expression.Call(typeof(ValueConversion), method, null, value);
    }

    private static bool IsNumber(Type type)
    {
        return !type.IsEnum && Type.GetTypeCode(type) is >= TypeCode.SByte and <= TypeCode.Decimal;
    }

    /// <summary>
    /// The checked conversion gives infinity instead of an exception.
    /// </summary>
    private static float ToSingle(double value)
    {
        var result = (float)value;

        return float.IsInfinity(result) && !double.IsInfinity(value)
            ? throw new OverflowException($"{value.ToString(CultureInfo.InvariantCulture)} is too large for a float.")
            : result;
    }

    private static TimeSpan ToTimeSpan(long ticks)
    {
        return TimeSpan.FromTicks(ticks);
    }

    private static string ToText(IFormattable value)
    {
        return value.ToString(null, CultureInfo.InvariantCulture);
    }

    private static char ToCharacter(string text)
    {
        return text.Length == 1 ? text[0] : throw new FormatException($"'{text}' is not a single character.");
    }
}
