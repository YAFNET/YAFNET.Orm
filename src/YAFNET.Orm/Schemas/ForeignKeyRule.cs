// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;

namespace YAF.Orm.Schemas;

/// <summary>
/// The rules of a foreign key for deleted rows and changed keys. NO ACTION and RESTRICT are the same as no rule: the databases report one or the other.
/// </summary>
internal static class ForeignKeyRule
{
    /// <summary>
    /// Reads the rule of a model.
    /// </summary>
    public static string? Parse(string? rule)
    {
        var known = Normalize(rule);

        return known is null or "CASCADE" or "SET NULL" or "SET DEFAULT"
            ? known
            : throw new ArgumentException($"'{rule}' is no rule for deleted rows. Known are CASCADE, SET NULL, SET DEFAULT and NO ACTION.");
    }

    /// <summary>
    /// Reads the rule of a database.
    /// </summary>
    public static string? Normalize(string? rule)
    {
        var text = rule?.Trim().ToUpperInvariant().Replace('_', ' ');

        return string.IsNullOrEmpty(text) || text == "NO ACTION" || text == "RESTRICT" ? null : text;
    }
}
