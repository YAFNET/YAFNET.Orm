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
/// Reads the largest value of a column.
/// </summary>
public class ScalarValue : Workload
{
    private const string Query = "SELECT MAX(Flags) FROM Message WHERE TopicID = @topicId";

    [Benchmark(Baseline = true)]
    public int AdoNet()
    {
        using var command = this.Connection.CreateCommand(Query).AddParameter("@topicId", 7);

        return Convert.ToInt32(command.ExecuteScalar());
    }

    [Benchmark]
    public int SlimRow()
    {
        var topicId = 7;

        return this.Db.Scalar<Message, int>(x => Sql.Max(x.Flags), x => x.TopicID == topicId);
    }

    [Benchmark]
    public int Dapper()
    {
        return this.DapperDb.ExecuteScalar<int>(Query, new { topicId = 7 });
    }

#if !NET481

    [Benchmark]
    public int EfCore()
    {
        var topicId = 7;

        return this.Context.Messages.Where(x => x.TopicID == topicId).Max(x => x.Flags);
    }

#endif
}
