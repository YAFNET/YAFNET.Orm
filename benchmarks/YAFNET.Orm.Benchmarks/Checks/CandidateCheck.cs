// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;

using BenchmarkDotNet.Attributes;

namespace YAF.Orm.Benchmarks;

/// <summary>
/// Checks that all candidates of a workload return the same and leave the same rows in the tables.
/// </summary>
internal static class CandidateCheck
{
    /// <summary>
    /// The first call builds what is cached, the second one uses it.
    /// </summary>
    private const int Calls = 3;

    /// <summary>
    /// Checks the workloads and writes a line for each of them.
    /// </summary>
    /// <exception cref="InvalidOperationException">A candidate has another result than plain ADO.NET.</exception>
    public static void Run(IEnumerable<Type> workloads)
    {
        foreach (var type in workloads)
        {
            foreach (var database in ((Workload)Activator.CreateInstance(type)!).Databases)
            {
                foreach (var isChanging in type == typeof(CapturedValues) ? new[] { false, true } : [false])
                {
                    Check(type, database, isChanging);
                }
            }
        }
    }

    /// <summary>
    /// Gets the methods of the candidates.
    /// </summary>
    public static MethodInfo[] GetCandidates(Type workload)
    {
        return [.. workload.GetMethods().Where(method => method.IsDefined(typeof(BenchmarkAttribute)))];
    }

    /// <summary>
    /// Runs a candidate, also an asynchronous one.
    /// </summary>
    public static object? Run(Workload workload, MethodInfo candidate)
    {
        var result = candidate.Invoke(workload, null);

        if (result is not Task task)
        {
            return result;
        }

        task.GetAwaiter().GetResult();

        return task.GetType().GetProperty("Result")!.GetValue(task);
    }

    private static void Check(Type type, BenchmarkDatabase database, bool isChanging)
    {
        var candidates = GetCandidates(type).Where(candidate => CandidateFilter.IsPossible(candidate, database)).ToList();
        var results = candidates.Select(candidate => GetResult(type, candidate, database, isChanging)).ToList();
        var expected = results[candidates.FindIndex(candidate => candidate.Name == nameof(ReadRows.AdoNet))];

        for (var i = 0; i < candidates.Count; i++)
        {
            if (results[i] != expected)
            {
                throw new InvalidOperationException(
                    $"{type.Name}.{candidates[i].Name} has another result than plain ADO.NET with {database}:{Environment.NewLine}{FindDifference(expected, results[i])}");
            }
        }

        Console.WriteLine($"{type.Name}, {database}: {string.Join(", ", candidates.Select(candidate => candidate.Name))} have the same result, {expected.Length} characters");
    }

    private static string GetResult(Type type, MethodInfo candidate, BenchmarkDatabase database, bool isChanging)
    {
        var workload = (Workload)Activator.CreateInstance(type)!;
        workload.Database = database;

        if (workload is CapturedValues condition)
        {
            condition.Changing = isChanging;
        }

        if (workload is InsertRows insert)
        {
            insert.KeepsRows = true;
        }

        workload.Open();

        try
        {
            var results = Enumerable.Range(0, Calls).Select(_ => ResultText.Of(Run(workload, candidate))).ToList();

            return string.Join(Environment.NewLine, results) + Environment.NewLine + workload.ReadTables();
        }
        finally
        {
            workload.Close();
        }
    }

    private static string FindDifference(string expected, string actual)
    {
        var expectedLines = expected.Split('\n');
        var actualLines = actual.Split('\n');
        var line = Enumerable.Range(0, Math.Min(expectedLines.Length, actualLines.Length)).FirstOrDefault(index => expectedLines[index] != actualLines[index]);

        return $"{expectedLines[line]}{Environment.NewLine}{actualLines[line]}";
    }
}
