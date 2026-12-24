// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;

namespace YAF.Orm.Benchmarks;

/// <summary>
/// Measures the first and the second call of a candidate in a new process, and then its first call for a class it has not used before. The
/// process has opened the connection and used the driver already.
/// </summary>
internal static class ColdStart
{
    public const string ChildCommand = "coldstart-child";

    private const int Processes = 20;

    private static readonly Type[] Workloads = [typeof(ReadRowById), typeof(CapturedValues), typeof(JoinWithPaging)];

    /// <summary>
    /// Starts the processes, the candidates take turns.
    /// </summary>
    public static void Run()
    {
        var runs = (from workload in Workloads
                    from candidate in CandidateCheck.GetCandidates(workload)
                    from database in ((Workload)Activator.CreateInstance(workload)!).Databases
                    where CandidateFilter.IsPossible(candidate, database)
                    select (Workload: workload.Name, Candidate: candidate.Name, Database: database, Times: new[] { new List<double>(), new List<double>(), new List<double>() })).ToList();

        for (var i = 0; i < Processes; i++)
        {
            foreach (var run in runs)
            {
                var times = StartProcess($"{ChildCommand} {run.Workload} {run.Candidate} {run.Database}").Split(' ');

                for (var call = 0; call < times.Length; call++)
                {
                    run.Times[call].Add(double.Parse(times[call], CultureInfo.InvariantCulture));
                }
            }
        }

        Console.WriteLine("| Workload | Database | Candidate | First call (ms) | Middle half | Second call (ms) | Middle half | New class with 45 columns (ms) | Middle half |");
        Console.WriteLine("|---|---|---|---:|---:|---:|---:|---:|---:|");

        foreach (var run in runs.OrderBy(run => run.Workload).ThenBy(run => run.Database))
        {
            var cells = run.Times.Select(times => string.Format(
                CultureInfo.InvariantCulture,
                "{0:0.00} | {1:0.00} - {2:0.00}",
                Find(times, 0.5),
                Find(times, 0.25),
                Find(times, 0.75)));

            Console.WriteLine($"| {run.Workload} | {run.Database} | {run.Candidate} | {string.Join(" | ", cells)} |");
        }
    }

    /// <summary>
    /// Measures in this process.
    /// </summary>
    public static void RunChild(string workloadName, string candidateName, string database)
    {
        var workload = Open(Workloads.Single(type => type.Name == workloadName), database);
        var first = Measure(workload);
        var second = Measure(workload);
        workload.Close();

        // another class with a query of its own
        workload = Open(typeof(ReadWideRows), database);
        var next = Measure(workload);
        workload.Close();

        Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0} {1} {2}", first, second, next));

        double Measure(Workload current)
        {
            var candidate = CandidateCheck.GetCandidates(current.GetType()).Single(method => method.Name == candidateName);
            var watch = Stopwatch.StartNew();
            CandidateCheck.Run(current, candidate);

            return watch.Elapsed.TotalMilliseconds;
        }
    }

    /// <summary>
    /// Opens the connection and reads all tables, so that the driver is not measured.
    /// </summary>
    private static Workload Open(Type type, string database)
    {
        var workload = (Workload)Activator.CreateInstance(type)!;
        workload.Database = (BenchmarkDatabase)Enum.Parse(typeof(BenchmarkDatabase), database);
        workload.Open();
        workload.ReadTables();

        return workload;
    }

    private static double Find(List<double> times, double part)
    {
        return times.OrderBy(time => time).ElementAt((int)(times.Count * part));
    }

    private static string StartProcess(string arguments)
    {
#if NET481
        var start = new ProcessStartInfo(typeof(ColdStart).Assembly.Location, arguments);
#else
        var start = new ProcessStartInfo("dotnet", $"\"{typeof(ColdStart).Assembly.Location}\" {arguments}");
#endif
        start.UseShellExecute = false;
        start.CreateNoWindow = true;
        start.RedirectStandardOutput = true;

        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();

        return process.ExitCode == 0 ? output.Trim() : throw new InvalidOperationException($"The process {arguments} failed.");
    }
}
