// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

namespace YAF.Orm.SqlServer;

/// <summary>
/// The versions of SQL Server. The number is the compatibility level that belongs to it.
/// </summary>
public enum SqlServerVersion
{
    /// <summary>
    /// SQL Server 2012, the oldest version the library knows.
    /// </summary>
    Sql2012 = 110,

    /// <summary>
    /// SQL Server 2016.
    /// </summary>
    Sql2016 = 130,

    /// <summary>
    /// SQL Server 2017.
    /// </summary>
    Sql2017 = 140,

    /// <summary>
    /// SQL Server 2019.
    /// </summary>
    Sql2019 = 150,

    /// <summary>
    /// SQL Server 2022.
    /// </summary>
    Sql2022 = 160,

    /// <summary>
    /// SQL Server 2025.
    /// </summary>
    Sql2025 = 170
}
