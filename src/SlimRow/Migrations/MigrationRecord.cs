// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;

using SlimRow.Attributes;

namespace SlimRow.Migrations;

/// <summary>
/// A migration that was run, a row of the table Migration. Existing databases have this table, its columns can't change.
/// </summary>
[Alias("Migration")]
public class MigrationRecord
{
    /// <summary>
    /// Gets or sets the key.
    /// </summary>
    [AutoIncrement]
    public int Id { get; set; }

    /// <summary>
    /// Gets or sets the name of the class.
    /// </summary>
    public string? Name { get; set; }

    /// <summary>
    /// Gets or sets the description.
    /// </summary>
    [ColumnType(DatabaseKind.MySql, "TEXT")]
    public string? Description { get; set; }

    /// <summary>
    /// Gets or sets the time of the first start in UTC.
    /// </summary>
    public DateTime CreatedDate { get; set; }

    /// <summary>
    /// Gets or sets the time of the end in UTC. It is null if the migration failed.
    /// </summary>
    public DateTime? CompletedDate { get; set; }

    /// <summary>
    /// Gets or sets the connection string. The library leaves it empty, it can contain a password.
    /// </summary>
    public string? ConnectionString { get; set; }

    /// <summary>
    /// Gets or sets the name of a connection. The library does not use it.
    /// </summary>
    public string? NamedConnection { get; set; }

    /// <summary>
    /// Gets or sets the statements and the texts the migration has written.
    /// </summary>
    [MaxText]
    public string? Log { get; set; }

    /// <summary>
    /// Gets or sets the type of the exception.
    /// </summary>
    public string? ErrorCode { get; set; }

    /// <summary>
    /// Gets or sets the message of the exception.
    /// </summary>
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// Gets or sets the exception with its call stack.
    /// </summary>
    [MaxText]
    public string? ErrorStackTrace { get; set; }

    /// <summary>
    /// Gets or sets other data. The library does not use it.
    /// </summary>
    [MaxText]
    public string? Meta { get; set; }
}
