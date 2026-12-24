// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;

namespace YAF.Orm.Benchmarks;

/// <summary>
/// Writes a result as text, so that results can be compared: the values with their type, a date with its kind.
/// </summary>
internal static class ResultText
{
    public static string Of(object? value)
    {
        return value switch
        {
            null => "null",
            DBNull => "NULL",
            string text => $"\"{text}\"",
            byte[] bytes => BitConverter.ToString(bytes),
            DateTime date => date.ToString("O", CultureInfo.InvariantCulture),
            double number => number.ToString("R", CultureInfo.InvariantCulture),
            IFormattable other => $"{value.GetType().Name} {other.ToString(null, CultureInfo.InvariantCulture)}",
            bool flag => flag.ToString(),
            ITuple tuple => $"({string.Join(", ", Enumerable.Range(0, tuple.Length).Select(index => Of(tuple[index])))})",
            IEnumerable rows => string.Join(Environment.NewLine, rows.Cast<object?>().Select(Of)),
            _ => string.Join(", ", value.GetType().GetProperties().Select(property => $"{property.Name}: {Of(property.GetValue(value))}"))
        };
    }
}
