// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

namespace YAF.Orm.Benchmarks;

/// <summary>
/// The databases and drivers of the benchmarks.
/// </summary>
public enum BenchmarkDatabase
{
    /// <summary>
    /// SQLite in memory with System.Data.SQLite.
    /// </summary>
    SystemDataSqlite,

    /// <summary>
    /// SQLite in memory with Microsoft.Data.Sqlite, only on .NET.
    /// </summary>
    MicrosoftDataSqlite,

    /// <summary>
    /// A server, see <see cref="SqlServerContainer"/>.
    /// </summary>
    SqlServer
}
