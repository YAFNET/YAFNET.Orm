// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

namespace SlimRow.Tests;

/// <summary>
/// The naming of YAF: a prefix for the tables, and a schema on SQL Server.
/// </summary>
public class TestNaming(string? schema) : NamingStrategy
{
    public string Prefix { get; set; } = "yaf_";

    public override string GetTableName(string name)
    {
        return name == "UserRole" ? name : this.Prefix + name;
    }

    public override string? GetSchema(string tableName)
    {
        return schema;
    }
}
