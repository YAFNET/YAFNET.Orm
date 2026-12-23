// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

using BenchmarkDotNet.Attributes;

using Dapper;

#if !NET481
using Microsoft.EntityFrameworkCore;
#endif

namespace SlimRow.Benchmarks;

/// <summary>
/// Reads one row by its key with the asynchronous methods.
/// </summary>
[RunsOnServer]
public class ReadRowByIdAsync : Workload
{
    private const int Id = 250;

    private static readonly string Query = $"SELECT {PlainReader.GetColumns<Message>()} FROM Message WHERE ID = @id";

    [Benchmark(Baseline = true)]
    public async Task<Message?> AdoNet()
    {
        using var command = this.Connection.CreateCommand(Query).AddParameter("@id", Id);
        using var reader = await command.ExecuteReaderAsync();

        return await reader.ReadAsync() ? this.Plain.ReadMessage(reader) : null;
    }

    [Benchmark]
    public async Task<Message?> SlimRow()
    {
        return await this.Db.SingleByIdAsync<Message>(Id);
    }

    [Benchmark]
    public async Task<Message?> Dapper()
    {
        return await this.DapperDb.QueryFirstOrDefaultAsync<Message>(Query, new { id = Id });
    }

#if !NET481

    [Benchmark]
    public async Task<Message?> EfCore()
    {
        var id = Id;

        return await this.Context.Messages.FirstOrDefaultAsync(x => x.ID == id);
    }

#endif
}
