// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System.Reflection;

using BenchmarkDotNet.Filters;
using BenchmarkDotNet.Running;

namespace SlimRow.Benchmarks;

/// <summary>
/// Leaves out what is not possible: EF Core has no provider for System.Data.SQLite.
/// </summary>
internal sealed class CandidateFilter : IFilter
{
    public static bool IsPossible(MethodInfo candidate, BenchmarkDatabase database)
    {
        return candidate.Name != "EfCore" || database != BenchmarkDatabase.SystemDataSqlite;
    }

    public bool Predicate(BenchmarkCase benchmarkCase)
    {
        return benchmarkCase.Parameters.Items.Count == 0
               || benchmarkCase.Parameters[nameof(Workload.Database)] is not BenchmarkDatabase database
               || IsPossible(benchmarkCase.Descriptor.WorkloadMethod, database);
    }
}
