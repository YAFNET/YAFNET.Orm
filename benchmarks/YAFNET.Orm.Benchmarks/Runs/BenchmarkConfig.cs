// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;

using BenchmarkDotNet.Columns;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Diagnosers;
using BenchmarkDotNet.Environments;
using BenchmarkDotNet.Exporters;
using BenchmarkDotNet.Exporters.Json;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Loggers;
using BenchmarkDotNet.Toolchains.InProcess.Emit;

using Perfolizer.Horology;

namespace YAF.Orm.Benchmarks;

/// <summary>
/// How long and how often is measured.
/// </summary>
internal static class BenchmarkConfig
{
    /// <summary>
    /// If this variable is 1, the benchmarks run in the process of the program and nothing is built. Two builds of the library can be compared
    /// this way: copy the output folder before the change and run both in turns.
    /// </summary>
    private const string InProcessVariable = "YAFNET_ORM_BENCHMARKS_INPROCESS";

    /// <summary>
    /// The logical processors to use, for a processor with cores of different speed. Without the variable all are used.
    /// </summary>
    private const string AffinityVariable = "YAFNET_ORM_BENCHMARKS_AFFINITY";

    public static IConfig Create()
    {
        // the power plan of the computer is not changed
        var job = Job.Default
            .WithPowerPlan(PowerPlan.UserPowerPlan)
            .WithIterationTime(TimeInterval.FromMilliseconds(150))
            .WithWarmupCount(20)
            .WithIterationCount(15);

        if (Environment.GetEnvironmentVariable(AffinityVariable) is { Length: > 0 } affinity)
        {
            job = job.WithAffinity(new IntPtr(Convert.ToInt64(affinity, 16)));
        }

        job = Environment.GetEnvironmentVariable(InProcessVariable) == "1"
            ? job.WithToolchain(InProcessEmitToolchain.Instance)
            : job.WithLaunchCount(2);

        return ManualConfig.CreateEmpty()
            .AddJob(job)
            .AddDiagnoser(MemoryDiagnoser.Default)
            .AddColumnProvider(DefaultColumnProviders.Instance)
            .AddLogger(ConsoleLogger.Default)
            .AddExporter(MarkdownExporter.GitHub)
            .AddExporter(JsonExporter.Brief)
            .AddFilter(new CandidateFilter())
            .WithOptions(ConfigOptions.DisableLogFile);
    }
}
