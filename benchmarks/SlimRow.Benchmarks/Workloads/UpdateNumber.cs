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
/// Adds a number to a column.
/// </summary>
public class UpdateNumber : Workload
{
    private const string Query = "UPDATE Topic SET Views = Views + @views WHERE ID = @id";

    [Benchmark(Baseline = true)]
    public int AdoNet()
    {
        using var command = this.Connection.CreateCommand(Query)
            .AddParameter("@views", 1)
            .AddParameter("@id", 7);

        return command.ExecuteNonQuery();
    }

    [Benchmark]
    public int SlimRow()
    {
        var id = 7;

        return this.Db.UpdateAdd(() => new Topic { Views = 1 }, x => x.ID == id);
    }

    [Benchmark]
    public int Dapper()
    {
        return SqlMapper.Execute(this.DapperDb, Query, new { views = 1, id = 7 });
    }

#if !NET481

    [Benchmark]
    public int EfCore()
    {
        var id = 7;

        return this.Context.Topics.Where(x => x.ID == id).ExecuteUpdate(row => row.SetProperty(x => x.Views, x => x.Views + 1));
    }

#endif
}
