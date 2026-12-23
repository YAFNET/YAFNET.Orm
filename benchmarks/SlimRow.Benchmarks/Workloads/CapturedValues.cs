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
/// Reads about 10 rows with a condition whose values are captured variables.
/// </summary>
public class CapturedValues : Workload
{
    private static readonly string Query =
        $"SELECT {PlainReader.GetColumns<Message>()} FROM Message WHERE TopicID = @topicId AND Flags >= @flags AND IsApproved = 1 AND Body <> @body";

    private int calls;

    /// <summary>
    /// Gets or sets a value indicating whether each call has other values.
    /// </summary>
    [Params(false, true)]
    public bool Changing { get; set; }

    [Benchmark(Baseline = true)]
    public List<Message> AdoNet()
    {
        var (topicId, flags, body) = this.NextValues();

        using var command = this.Connection.CreateCommand(Query)
            .AddParameter("@topicId", topicId)
            .AddParameter("@flags", flags)
            .AddParameter("@body", body);

        return command.ReadAll(reader => this.Plain.ReadMessage(reader));
    }

    [Benchmark]
    public List<Message> SlimRow()
    {
        var (topicId, flags, body) = this.NextValues();

        return this.Db.Select<Message>(x => x.TopicID == topicId && x.Flags >= flags && x.IsApproved && x.Body != body);
    }

    [Benchmark]
    public List<Message> Dapper()
    {
        var (topicId, flags, body) = this.NextValues();

        return this.DapperDb.Query<Message>(Query, new { topicId, flags, body }).AsList();
    }

#if !NET481

    [Benchmark]
    public List<Message> EfCore()
    {
        var (topicId, flags, body) = this.NextValues();

        return this.Context.Messages.Where(x => x.TopicID == topicId && x.Flags >= flags && x.IsApproved && x.Body != body).ToList();
    }

#endif

    private (int TopicId, int Flags, string Body) NextValues()
    {
        var number = this.Changing ? this.calls++ : 7;

        return ((number % 50) + 1, number % 3, this.Changing ? number.ToString() : "7");
    }
}
