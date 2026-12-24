// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;

namespace YAF.Orm.Attributes;

/// <summary>
/// The type of the column in one database, if it is not the usual one of the property. The other databases are not affected.
/// </summary>
/// <param name="database">The database.</param>
/// <param name="type">The type as the database reports it, for example LONGBLOB.</param>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = true)]
public sealed class ColumnTypeAttribute(DatabaseKind database, string type) : Attribute
{
    /// <summary>
    /// Gets the database.
    /// </summary>
    public DatabaseKind Database { get; } = database;

    /// <summary>
    /// Gets the type.
    /// </summary>
    public string Type { get; } = type;
}
