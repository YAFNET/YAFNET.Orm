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
/// Reads 500 rows of an entity with 11 columns.
/// </summary>
[RunsOnServer]
public class ReadRows : Workload
{
    private static readonly string Query = $"SELECT {PlainReader.GetColumns<Message>()} FROM Message";

    [Benchmark(Baseline = true)]
    public List<Message> AdoNet()
    {
        using var command = this.Connection.CreateCommand(Query);

        return command.ReadAll(reader => this.Plain.ReadMessage(reader));
    }

    [Benchmark]
    public List<Message> SlimRow()
    {
        return this.Db.Select<Message>();
    }

    [Benchmark]
    public List<Message> Dapper()
    {
        return this.DapperDb.Query<Message>(Query).AsList();
    }

#if !NET481

    [Benchmark]
    public List<Message> EfCore()
    {
        return this.Context.Messages.ToList();
    }

#endif
}
