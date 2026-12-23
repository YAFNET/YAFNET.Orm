// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

namespace SlimRow;

/// <summary>
/// The supported databases.
/// </summary>
public enum DatabaseKind
{
    /// <summary>
    /// Microsoft SQL Server.
    /// </summary>
    SqlServer,

    /// <summary>
    /// MySQL and MariaDB.
    /// </summary>
    MySql,

    /// <summary>
    /// PostgreSQL.
    /// </summary>
    PostgreSql,

    /// <summary>
    /// SQLite.
    /// </summary>
    Sqlite
}
