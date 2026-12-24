// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Diagnostics;
using System.Threading;

using YAF.Orm.Tests;

namespace YAF.Orm.Benchmarks;

/// <summary>
/// A SQL Server in a new container. It is removed at the end. The processes of the benchmarks find it with an environment variable.
/// </summary>
internal sealed class SqlServerContainer : IDisposable
{
    private const string Variable = "YAFNET_ORM_BENCHMARKS_SQLSERVER";

    private static readonly TimeSpan StartTimeout = TimeSpan.FromMinutes(3);

    private readonly string name = $"yaform-benchmarks-{Process.GetCurrentProcess().Id}";

    private SqlServerContainer()
    {
    }

    /// <summary>
    /// Gets a value indicating whether the benchmarks run on the server and not on SQLite.
    /// </summary>
    public static bool IsStarted => !string.IsNullOrEmpty(Environment.GetEnvironmentVariable(Variable));

    public static string ConnectionString =>
        Environment.GetEnvironmentVariable(Variable) ?? throw new InvalidOperationException("The benchmarks were started without the option for SQL Server.");

    /// <summary>
    /// Starts the server and creates the tables.
    /// </summary>
    public static SqlServerContainer Start()
    {
        var result = new SqlServerContainer();

        try
        {
            result.Run();

            return result;
        }
        catch
        {
            result.Dispose();

            throw;
        }
    }

    public void Dispose()
    {
        Environment.SetEnvironmentVariable(Variable, null);
        DockerCommand.Run($"rm --force --volumes {this.name}");
    }

    private static void WaitForServer(string connectionString)
    {
        var watch = Stopwatch.StartNew();

        while (true)
        {
            try
            {
                using var connection = BenchmarkDriver.Create(BenchmarkDatabase.SqlServer, connectionString);
                connection.Open();

                return;
            }
            catch (Exception exception) when (exception is DbException or InvalidOperationException)
            {
                if (watch.Elapsed > StartTimeout)
                {
                    throw new TimeoutException($"The server did not answer within {StartTimeout.TotalMinutes} minutes.", exception);
                }

                Thread.Sleep(500);
            }
        }
    }

    private void Run()
    {
        var password = $"Aa1!{Guid.NewGuid():N}";

        // Docker reads the value of a variable without = from its own environment
        DockerCommand.Run(
            $"run --detach --name {this.name} --publish 127.0.0.1::1433 --env MSSQL_SA_PASSWORD --env ACCEPT_EULA=Y mcr.microsoft.com/mssql/server:2025-latest",
            new Dictionary<string, string> { ["MSSQL_SA_PASSWORD"] = password });

        var address = DockerCommand.Run($"port {this.name} 1433/tcp").Split('\n')[0].Trim();
        var connectionString = $"Server=127.0.0.1,{address.Substring(address.LastIndexOf(':') + 1)};User ID=sa;Password={password};TrustServerCertificate=True;Database=tempdb";
        WaitForServer(connectionString);

        // the connection stays in the pool; tempdb keeps the tables until the server stops
        using var connection = BenchmarkDriver.Create(BenchmarkDatabase.SqlServer, connectionString);
        connection.Open();
        BenchmarkTables.Create(connection, false);

        Environment.SetEnvironmentVariable(Variable, connectionString);
    }
}
