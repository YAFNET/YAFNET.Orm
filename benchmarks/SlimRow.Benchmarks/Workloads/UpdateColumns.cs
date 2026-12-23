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
/// Updates two columns of a row.
/// </summary>
public class UpdateColumns : Workload
{
    private const string Query = "UPDATE Message SET Subject = @subject, Flags = @flags WHERE ID = @id";

    private int calls;

    [Benchmark(Baseline = true)]
    public int AdoNet()
    {
        using var command = this.Connection.CreateCommand(Query)
            .AddParameter("@subject", "New subject")
            .AddParameter("@flags", this.calls++)
            .AddParameter("@id", 77);

        return command.ExecuteNonQuery();
    }

    [Benchmark]
    public int SlimRow()
    {
        var (subject, flags, id) = ("New subject", this.calls++, 77);

        return this.Db.UpdateOnly(() => new Message { Subject = subject, Flags = flags }, x => x.ID == id);
    }

    [Benchmark]
    public int Dapper()
    {
        return SqlMapper.Execute(this.DapperDb, Query, new { subject = "New subject", flags = this.calls++, id = 77 });
    }

#if !NET481

    [Benchmark]
    public int EfCore()
    {
        var (subject, flags, id) = ("New subject", this.calls++, 77);

        return this.Context.Messages.Where(x => x.ID == id).ExecuteUpdate(row => row.SetProperty(x => x.Subject, subject).SetProperty(x => x.Flags, flags));
    }

#endif
}
