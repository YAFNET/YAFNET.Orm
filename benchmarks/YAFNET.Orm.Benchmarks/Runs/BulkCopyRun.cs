// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Threading;

using YAF.Orm.MySql;
using YAF.Orm.PostgreSQL;
using YAF.Orm.SqlServer;
using YAF.Orm.Tests;

namespace YAF.Orm.Benchmarks;

/// <summary>
/// Compares BulkInsert and BulkCopy with 10,000 rows on the servers, each one in a new container that is removed at the end.
/// </summary>
internal static class BulkCopyRun
{
    private const int Rows = 10000;

    private const int Rounds = 9;

    private static readonly TimeSpan StartTimeout = TimeSpan.FromMinutes(3);

    public static void Run()
    {
        Console.WriteLine($"| {Rows} rows | BulkInsert (ms) | Middle half | BulkCopy (ms) | Middle half |");
        Console.WriteLine("|---|---:|---:|---:|---:|");

        Measure(
            new SqlServerDialect(),
            "--env MSSQL_SA_PASSWORD --env ACCEPT_EULA=Y mcr.microsoft.com/mssql/server:2025-latest",
            "MSSQL_SA_PASSWORD",
            1433,
            "Server=127.0.0.1,{0};User ID=sa;Password={1};TrustServerCertificate=True;Database=tempdb");
        Measure(
            new PostgreSqlDialect(),
            "--env POSTGRES_PASSWORD postgres:18-alpine",
            "POSTGRES_PASSWORD",
            5432,
            "Host=127.0.0.1;Port={0};Username=postgres;Password={1}");
        Measure(
            new MySqlDialect(),
            "--env MYSQL_ROOT_PASSWORD --env MYSQL_DATABASE=benchmark mysql:8.4 --local-infile=ON",
            "MYSQL_ROOT_PASSWORD",
            3306,
            "Server=127.0.0.1;Port={0};User ID=root;Password={1};Database=benchmark;AllowLoadLocalInfile=True");
    }

    private static void Measure(Dialect dialect, string options, string passwordVariable, int port, string connectionString)
    {
        var name = $"yaform-bulkcopy-{dialect.Kind.ToString().ToLowerInvariant()}-{Process.GetCurrentProcess().Id}";
        var password = $"Aa1!{Guid.NewGuid():N}";

        try
        {
            // Docker reads the value of a variable without = from its own environment
            DockerCommand.Run(
                $"run --detach --name {name} --publish 127.0.0.1::{port} {options}",
                new Dictionary<string, string> { [passwordVariable] = password });
            var address = DockerCommand.Run($"port {name} {port}/tcp").Split('\n')[0].Trim();

            using var db = Open(new Database(dialect, string.Format(connectionString, address.Substring(address.LastIndexOf(':') + 1), password)));
            db.CreateTable<Message>();
            var messages = Enumerable.Range(1, Rows).Select(SampleRows.CreateMessage).ToList();
            var inserts = new List<double>();
            var copies = new List<double>();

            // the first two rounds only warm up
            for (var i = -2; i < Rounds; i++)
            {
                var insert = Time(db, () => db.BulkInsert(messages));
                var copy = Time(db, () => db.BulkCopy(messages));

                if (i >= 0)
                {
                    inserts.Add(insert);
                    copies.Add(copy);
                }
            }

            Console.WriteLine($"| {dialect.ServerName} | {Describe(inserts)} | {Describe(copies)} |");
        }
        finally
        {
            DockerCommand.Run($"rm --force --volumes {name}");
        }
    }

    private static DatabaseConnection Open(Database database)
    {
        var watch = Stopwatch.StartNew();

        while (true)
        {
            try
            {
                return database.Open();
            }
            catch (Exception exception) when (watch.Elapsed < StartTimeout && (exception is DbException or TimeoutException or InvalidOperationException))
            {
                Thread.Sleep(500);
            }
        }
    }

    private static double Time(DatabaseConnection db, Func<int> insert)
    {
        var watch = Stopwatch.StartNew();
        var count = insert();
        var time = watch.Elapsed.TotalMilliseconds;

        if (count != Rows || db.Count<Message>() != Rows)
        {
            throw new InvalidOperationException($"{count} rows were inserted, not {Rows}.");
        }

        db.Execute("TRUNCATE TABLE " + db.Dialect.QuoteTable<Message>());

        return time;
    }

    private static string Describe(List<double> times)
    {
        var sorted = times.OrderBy(time => time).ToList();

        return string.Format(CultureInfo.InvariantCulture, "{0:0.0} | {1:0.0} - {2:0.0}", sorted[Rounds / 2], sorted[Rounds / 4], sorted[Rounds * 3 / 4]);
    }
}
