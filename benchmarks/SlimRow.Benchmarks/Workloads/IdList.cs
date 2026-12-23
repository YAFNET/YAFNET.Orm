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
/// Reads the rows with one of 100 ids.
/// </summary>
public class IdList : Workload
{
    private static readonly int[] Ids = [.. Enumerable.Range(1, 100).Select(number => number * 5)];

    private static readonly string Query = $"SELECT {PlainReader.GetColumns<Message>()} FROM Message WHERE ID IN ";

    [Benchmark(Baseline = true)]
    public List<Message> AdoNet()
    {
        using var command = this.Connection.CreateCommand($"{Query}({string.Join(",", Ids.Select((_, index) => $"@p{index}"))})");

        for (var i = 0; i < Ids.Length; i++)
        {
            command.AddParameter($"@p{i}", Ids[i]);
        }

        return command.ReadAll(reader => this.Plain.ReadMessage(reader));
    }

    [Benchmark]
    public List<Message> SlimRow()
    {
        var ids = Ids;

        return this.Db.Select<Message>(x => Sql.In(x.ID, ids));
    }

    [Benchmark]
    public List<Message> Dapper()
    {
        return this.DapperDb.Query<Message>(Query + "@ids", new { ids = Ids }).AsList();
    }

#if !NET481

    [Benchmark]
    public List<Message> EfCore()
    {
        var ids = Ids;

        return this.Context.Messages.Where(x => ids.Contains(x.ID)).ToList();
    }

#endif
}
