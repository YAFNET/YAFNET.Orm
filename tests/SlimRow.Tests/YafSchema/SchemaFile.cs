// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace SlimRow.Tests;

/// <summary>
/// The schema of a new YAF.NET database, captured from the application.
/// </summary>
internal static class SchemaFile
{
    /// <summary>
    /// Reads the sections of a file. The key is the text of the heading up to the colon.
    /// </summary>
    public static Dictionary<string, List<string>> Read(string name)
    {
        using var stream = typeof(SchemaFile).Assembly.GetManifestResourceStream(name + ".schema.txt")
                           ?? throw new InvalidOperationException($"The file {name}.schema.txt is missing.");
        using var reader = new StreamReader(stream);
        var sections = new Dictionary<string, List<string>>();
        var current = new List<string>();

        foreach (var line in reader.ReadToEnd().Split('\n').Select(line => line.TrimEnd('\r')).Where(line => line.Trim().Length > 0))
        {
            if (line.StartsWith("# ", StringComparison.Ordinal))
            {
                current = [];
                sections[line.Substring(2).Split(':')[0]] = current;
            }
            else
            {
                current.Add(line);
            }
        }

        return sections;
    }

    /// <summary>
    /// Gets the lines that are different: - is only in the file, + only in the database. The order of the rows depends on the collation of the
    /// server and does not count.
    /// </summary>
    public static List<string> Compare(string section, IEnumerable<string> expected, IEnumerable<string> actual)
    {
        var missing = expected.ToList();
        var additional = new List<string>();

        foreach (var line in actual)
        {
            if (!missing.Remove(line))
            {
                additional.Add($"+ {section}: {line}");
            }
        }

        return [.. missing.Select(line => $"- {section}: {line}"), .. additional];
    }
}
