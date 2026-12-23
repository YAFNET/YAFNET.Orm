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
/// Finds out if there is a row.
/// </summary>
public class RowExists : Workload
{
    private const string Query = "SELECT 1 FROM Message WHERE TopicID = @topicId LIMIT 1";

    [Benchmark(Baseline = true)]
    public bool AdoNet()
    {
        using var command = this.Connection.CreateCommand(Query).AddParameter("@topicId", 7);

        return command.ExecuteScalar() != null;
    }

    [Benchmark]
    public bool SlimRow()
    {
        var topicId = 7;

        return this.Db.Exists<Message>(x => x.TopicID == topicId);
    }

    [Benchmark]
    public bool Dapper()
    {
        return this.DapperDb.ExecuteScalar(Query, new { topicId = 7 }) != null;
    }

#if !NET481

    [Benchmark]
    public bool EfCore()
    {
        var topicId = 7;

        return this.Context.Messages.Any(x => x.TopicID == topicId);
    }

#endif
}
