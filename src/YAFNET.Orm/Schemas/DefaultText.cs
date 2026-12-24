// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;

namespace YAF.Orm.Schemas;

/// <summary>
/// Reads the SQL of a default value.
/// </summary>
internal static class DefaultText
{
    /// <summary>
    /// Removes parentheses around the value and the quotes of a text.
    /// </summary>
    /// <returns>The value, or null for NULL.</returns>
    public static string? Read(string sql)
    {
        var text = sql.Trim();

        while (IsInParentheses(text))
        {
            text = text.Substring(1, text.Length - 2).Trim();
        }

        if (string.Equals(text, "NULL", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var start = text.StartsWith("N'", StringComparison.OrdinalIgnoreCase) ? 1 : 0;

        return text.Length >= start + 2 && FindClosingQuote(text, start) == text.Length - 1
            ? text.Substring(start + 1, text.Length - start - 2).Replace("''", "'")
            : text;
    }

    private static bool IsInParentheses(string text)
    {
        if (text.Length < 2 || text[0] != '(')
        {
            return false;
        }

        var depth = 0;
        var i = 0;

        while (i < text.Length)
        {
            switch (text[i])
            {
                case '\'':
                    i = FindClosingQuote(text, i);

                    if (i < 0)
                    {
                        return false;
                    }

                    break;
                case '(':
                    depth++;
                    break;
                case ')' when --depth == 0:
                    return i == text.Length - 1;
            }

            i++;
        }

        return false;
    }

    /// <summary>
    /// Finds the end of a text, a quote in it is doubled.
    /// </summary>
    private static int FindClosingQuote(string text, int start)
    {
        if (start >= text.Length || text[start] != '\'')
        {
            return -1;
        }

        var i = start + 1;

        while (i < text.Length)
        {
            if (text[i] != '\'')
            {
                i++;
            }
            else if (i + 1 == text.Length || text[i + 1] != '\'')
            {
                return i;
            }
            else
            {
                i += 2;
            }
        }

        return -1;
    }
}
