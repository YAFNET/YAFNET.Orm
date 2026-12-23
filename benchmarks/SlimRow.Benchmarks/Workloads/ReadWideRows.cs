// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Linq;

using BenchmarkDotNet.Attributes;

using Dapper;

#if !NET481
using Microsoft.EntityFrameworkCore;
#endif

namespace SlimRow.Benchmarks;

/// <summary>
/// Reads 500 rows of an entity with 45 columns.
/// </summary>
public class ReadWideRows : Workload
{
    private static readonly string Query = $"SELECT {PlainReader.GetColumns<Profile>()} FROM Profile";

    [Benchmark(Baseline = true)]
    public List<Profile> AdoNet()
    {
        using var command = this.Connection.CreateCommand(Query);

        return command.ReadAll(reader => this.Plain.ReadProfile(reader));
    }

    [Benchmark]
    public List<Profile> SlimRow()
    {
        return this.Db.Select<Profile>();
    }

    [Benchmark]
    public List<Profile> Dapper()
    {
        return this.DapperDb.Query<Profile>(Query).AsList();
    }

#if !NET481

    [Benchmark]
    public List<Profile> EfCore()
    {
        return this.Context.Profiles.ToList();
    }

#endif
}
