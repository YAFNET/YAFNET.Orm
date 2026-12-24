// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Linq;
using System.Text.RegularExpressions;

namespace YAF.Orm.Tests;

internal sealed class SqliteCatalogText(DbConnection connection) : CatalogText(connection)
{
    public override IReadOnlyDictionary<string, List<string>> Read()
    {
        const string Tables = "FROM sqlite_master m JOIN ";
        const string Filter = " WHERE m.type = 'table' AND m.name NOT LIKE 'sqlite%'";

        return new Dictionary<string, List<string>>
        {
            ["columns"] = this.ReadSection($"SELECT m.name, c.name, c.type, c.\"notnull\", c.dflt_value, c.pk {Tables}pragma_table_info(m.name) c{Filter}"),
            ["foreign keys"] = this.ReadSection($"SELECT m.name, f.\"from\", f.\"table\", f.\"to\", f.on_delete {Tables}pragma_foreign_key_list(m.name) f{Filter}"),
            ["indexes"] = this.ReadSection(
                "SELECT m.name, l.name, l.\"unique\", l.origin, (SELECT GROUP_CONCAT(name) FROM (SELECT name FROM pragma_index_info(l.name) ORDER BY seqno)) "
                + $"{Tables}pragma_index_list(m.name) l{Filter}"),
            ["constraint names"] =
            [
                .. this.ReadSection($"SELECT m.name, m.sql FROM sqlite_master m{Filter}").SelectMany(row =>
                {
                    var end = row.IndexOf(" | ", StringComparison.Ordinal);

                    return Regex.Matches(row, @"CONSTRAINT ""?(\w+)""? (PRIMARY|UNIQUE|FOREIGN)").Cast<Match>()
                        .Select(match => $"{row.Substring(0, end)} | {match.Groups[2].Value} | {match.Groups[1].Value}");
                })
            ]
        };
    }
}
