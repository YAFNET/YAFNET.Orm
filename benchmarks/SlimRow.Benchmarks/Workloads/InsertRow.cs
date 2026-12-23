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
/// Inserts a row and gets its new id.
/// </summary>
public class InsertRow : Workload
{
    private const string Query =
        "INSERT INTO Message (TopicID, MemberID, Subject, Body, Posted, Edited, IsApproved, Flags, Rating, RowKey) "
        + "VALUES (@TopicID, @MemberID, @Subject, @Body, @Posted, @Edited, @IsApproved, @Flags, @Rating, @RowKey); SELECT LAST_INSERT_ROWID()";

    private readonly Message message = SampleRows.CreateMessage(1);

    [Benchmark(Baseline = true)]
    public long AdoNet()
    {
        using var command = this.Connection.CreateCommand(Query).AddParameters(this.message, this.IsSqlite);

        return (long)command.ExecuteScalar()!;
    }

    [Benchmark]
    public long SlimRow()
    {
        return this.Db.Insert(this.message, true);
    }

    [Benchmark]
    public long Dapper()
    {
        return this.DapperDb.ExecuteScalar<long>(Query, this.message);
    }

#if !NET481

    [Benchmark]
    public long EfCore()
    {
        var entity = SampleRows.CreateMessage(1);
        this.Context.Add(entity);
        this.Context.SaveChanges();
        this.Context.ChangeTracker.Clear();

        return entity.ID;
    }

#endif
}
