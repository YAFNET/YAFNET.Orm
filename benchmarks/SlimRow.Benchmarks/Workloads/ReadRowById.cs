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
/// Reads one row by its key.
/// </summary>
[RunsOnServer]
public class ReadRowById : Workload
{
    private const int Id = 250;

    private static readonly string Query = $"SELECT {PlainReader.GetColumns<Message>()} FROM Message WHERE ID = @id";

    [Benchmark(Baseline = true)]
    public Message? AdoNet()
    {
        using var command = this.Connection.CreateCommand(Query).AddParameter("@id", Id);
        using var reader = command.ExecuteReader();

        return reader.Read() ? this.Plain.ReadMessage(reader) : null;
    }

    [Benchmark]
    public Message? SlimRow()
    {
        return this.Db.SingleById<Message>(Id);
    }

    [Benchmark]
    public Message? Dapper()
    {
        return this.DapperDb.QueryFirstOrDefault<Message>(Query, new { id = Id });
    }

#if !NET481

    [Benchmark]
    public Message? EfCore()
    {
        var id = Id;

        return this.Context.Messages.FirstOrDefault(x => x.ID == id);
    }

#endif
}
