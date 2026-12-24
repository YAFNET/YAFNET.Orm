// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Linq;

namespace YAF.Orm.Tests;

/// <summary>
/// Reads the catalog of a database with the driver only and writes it in the form of the schema files. It does not use the schema code of the
/// library, which could make the same mistake twice.
/// </summary>
public abstract class CatalogText(DbConnection connection)
{
    public abstract IReadOnlyDictionary<string, List<string>> Read();

    /// <summary>
    /// Reads a section: the values of a row are separated by |, NULL is a -.
    /// </summary>
    protected List<string> ReadSection(string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        using var reader = command.ExecuteReader();
        var rows = new List<string>();

        while (reader.Read())
        {
            rows.Add(string.Join(" | ", Enumerable.Range(0, reader.FieldCount).Select(i => reader.IsDBNull(i) ? "-" : Convert.ToString(reader.GetValue(i)))));
        }

        return rows;
    }
}
