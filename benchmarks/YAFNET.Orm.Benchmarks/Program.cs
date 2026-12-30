// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Linq;

using BenchmarkDotNet.Running;

namespace YAF.Orm.Benchmarks;

/// <summary>
/// Commands: "check" compares the results of all candidates, "coldstart" measures the first call in a new process, "bulkcopy" compares
/// BulkInsert and BulkCopy on the servers, "sqlserver" adds SQL Server in a container; everything else goes to BenchmarkDotNet, for example --filter '*'.
/// </summary>
internal static class Program
{
    private const string ServerOption = "sqlserver";

    private const string CheckOption = "check";

    private const string ColdStartOption = "coldstart";

    private const string BulkCopyOption = "bulkcopy";

    public static int Main(string[] args)
    {
        if (args.Length == 4 && args[0] == ColdStart.ChildCommand)
        {
            ColdStart.RunChild(args[1], args[2], args[3]);

            return 0;
        }

        if (args.FirstOrDefault() == BulkCopyOption)
        {
            BulkCopyRun.Run();

            return 0;
        }

        using var server = args.FirstOrDefault() == ServerOption ? SqlServerContainer.Start() : null;

        return Run([.. args.Skip(server == null ? 0 : 1)]);
    }

    private static int Run(string[] args)
    {
        Type[] workloads = [.. typeof(Program).Assembly.GetTypes().Where(type =>
            type.IsSubclassOf(typeof(Workload)) && (!SqlServerContainer.IsStarted || type.IsDefined(typeof(RunsOnServerAttribute), false)))];

        if (args.FirstOrDefault() == ColdStartOption)
        {
            ColdStart.Run();

            return 0;
        }

        CandidateCheck.Run(workloads);

        if (args.FirstOrDefault() == CheckOption)
        {
            return 0;
        }

        var types = SqlServerContainer.IsStarted ? workloads : [.. workloads, typeof(SqlText)];
        var summaries = BenchmarkSwitcher.FromTypes(types).Run(args, BenchmarkConfig.Create());

        return summaries.All(summary => !summary.HasCriticalValidationErrors && summary.Reports.All(report => report.Success)) ? 0 : 1;
    }
}
