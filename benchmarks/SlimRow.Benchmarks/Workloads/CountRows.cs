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
/// Counts the rows of a condition.
/// </summary>
public class CountRows : Workload
{
    private const string Query = "SELECT COUNT(*) FROM Message WHERE TopicID = @topicId";

    [Benchmark(Baseline = true)]
    public long AdoNet()
    {
        using var command = this.Connection.CreateCommand(Query).AddParameter("@topicId", 7);

        return Convert.ToInt64(command.ExecuteScalar());
    }

    [Benchmark]
    public long SlimRow()
    {
        var topicId = 7;

        return this.Db.Count<Message>(x => x.TopicID == topicId);
    }

    [Benchmark]
    public long Dapper()
    {
        return this.DapperDb.ExecuteScalar<long>(Query, new { topicId = 7 });
    }

#if !NET481

    [Benchmark]
    public long EfCore()
    {
        var topicId = 7;

        return this.Context.Messages.LongCount(x => x.TopicID == topicId);
    }

#endif
}
