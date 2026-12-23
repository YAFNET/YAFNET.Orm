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
/// Updates all columns of an entity.
/// </summary>
public class UpdateRow : Workload
{
    private const string Query =
        "UPDATE Message SET TopicID = @TopicID, MemberID = @MemberID, Subject = @Subject, Body = @Body, Posted = @Posted, "
        + "Edited = @Edited, IsApproved = @IsApproved, Flags = @Flags, Rating = @Rating, RowKey = @RowKey WHERE ID = @ID";

    private readonly Message message = SampleRows.CreateMessage(1);

    [Benchmark(Baseline = true)]
    public int AdoNet()
    {
        this.Change();
        using var command = this.Connection.CreateCommand(Query).AddParameters(this.message, this.IsSqlite).AddParameter("@ID", this.message.ID);

        return command.ExecuteNonQuery();
    }

    [Benchmark]
    public int SlimRow()
    {
        this.Change();

        return this.Db.Update(this.message);
    }

    [Benchmark]
    public int Dapper()
    {
        this.Change();

        return SqlMapper.Execute(this.DapperDb, Query, this.message);
    }

#if !NET481

    [Benchmark]
    public int EfCore()
    {
        this.Change();
        this.Context.Update(this.message);
        var count = this.Context.SaveChanges();
        this.Context.ChangeTracker.Clear();

        return count;
    }

#endif

    private void Change()
    {
        this.message.ID = 77;
        this.message.Flags++;
    }
}
