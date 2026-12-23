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
/// Reads a page of 20 rows from a join of three tables, each row has the three entities.
/// </summary>
[RunsOnServer]
public class JoinWithPaging : Workload
{
    private const int ForumId = 3;

    private const int Skip = 20;

    private const int Take = 20;

    private static readonly string Join =
        $"""
         SELECT {PlainReader.GetColumns<Message>("m.")}, {PlainReader.GetColumns<Topic>("t.")}, {PlainReader.GetColumns<Member>("u.")}
         FROM Message m INNER JOIN Topic t ON m.TopicID = t.ID INNER JOIN Member u ON m.MemberID = u.ID
         WHERE t.ForumID = @forumId ORDER BY m.Posted DESC
         """;

    private string Query => this.IsSqlite ? SqliteQuery : ServerQuery;

    private static readonly string SqliteQuery = Join + " LIMIT @take OFFSET @skip";

    private static readonly string ServerQuery = Join + " OFFSET @skip ROWS FETCH NEXT @take ROWS ONLY";

    [Benchmark(Baseline = true)]
    public List<(Message, Topic, Member)> AdoNet()
    {
        using var command = this.Connection.CreateCommand(this.Query)
            .AddParameter("@forumId", ForumId)
            .AddParameter("@take", Take)
            .AddParameter("@skip", Skip);

        return command.ReadAll(reader => (this.Plain.ReadMessage(reader), this.Plain.ReadTopic(reader, 11), this.Plain.ReadMember(reader, 17)));
    }

    [Benchmark]
    public List<(Message, Topic, Member)> SlimRow()
    {
        var forumId = ForumId;

        var query = this.Db.From<Message>()
            .Join<Topic>((m, t) => m.TopicID == t.ID)
            .Join<Member>((m, u) => m.MemberID == u.ID)
            .Where<Topic>(t => t.ForumID == forumId)
            .OrderByDescending(m => m.Posted)
            .Skip(Skip).Take(Take);

        return this.Db.SelectMulti<Message, Topic, Member>(query);
    }

    [Benchmark]
    public List<(Message, Topic, Member)> Dapper()
    {
        return this.DapperDb.Query<Message, Topic, Member, (Message, Topic, Member)>(
            this.Query,
            (m, t, u) => (m, t, u),
            new { forumId = ForumId, take = Take, skip = Skip },
            splitOn: "ID,ID").AsList();
    }

#if !NET481

    [Benchmark]
    public List<(Message, Topic, Member)> EfCore()
    {
        var forumId = ForumId;

        return (from m in this.Context.Messages
                join t in this.Context.Topics on m.TopicID equals t.ID
                join u in this.Context.Members on m.MemberID equals u.ID
                where t.ForumID == forumId
                orderby m.Posted descending
                select new ValueTuple<Message, Topic, Member>(m, t, u)).Skip(Skip).Take(Take).ToList();
    }

#endif
}
