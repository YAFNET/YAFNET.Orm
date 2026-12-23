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
/// Reads 50 rows of a join into a class that is no table.
/// </summary>
public class Projection : Workload
{
    private const string Query =
        """
        SELECT m.ID, m.Subject, m.Posted, u.Name AS Author, t.Views
        FROM Message m INNER JOIN Topic t ON m.TopicID = t.ID LEFT JOIN Member u ON m.MemberID = u.ID
        WHERE m.ID <= @last ORDER BY m.ID
        """;

    private const int Last = 50;

    [Benchmark(Baseline = true)]
    public List<MessageLine> AdoNet()
    {
        using var command = this.Connection.CreateCommand(Query).AddParameter("@last", Last);

        return command.ReadAll(reader => new MessageLine
        {
            ID = reader.GetInt32(0),
            Subject = reader.IsDBNull(1) ? null : reader.GetString(1),
            Posted = this.Plain.ReadDate(reader, 2),
            Author = reader.IsDBNull(3) ? null : reader.GetString(3),
            Views = reader.GetInt32(4)
        });
    }

    [Benchmark]
    public List<MessageLine> SlimRow()
    {
        var last = Last;

        var query = this.Db.From<Message>()
            .Join<Topic>((m, t) => m.TopicID == t.ID)
            .LeftJoin<Member>((m, u) => m.MemberID == u.ID)
            .Where(m => m.ID <= last)
            .OrderBy(m => m.ID)
            .Select<Message, Topic, Member>((m, t, u) => new { m.ID, m.Subject, m.Posted, Author = u.Name, t.Views });

        return this.Db.Select<MessageLine>(query);
    }

    [Benchmark]
    public List<MessageLine> Dapper()
    {
        return this.DapperDb.Query<MessageLine>(Query, new { last = Last }).AsList();
    }

#if !NET481

    [Benchmark]
    public List<MessageLine> EfCore()
    {
        var last = Last;

        return (from m in this.Context.Messages
                join t in this.Context.Topics on m.TopicID equals t.ID
                join member in this.Context.Members on m.MemberID equals member.ID into members
                from u in members.DefaultIfEmpty()
                where m.ID <= last
                orderby m.ID
                select new MessageLine { ID = m.ID, Subject = m.Subject, Posted = m.Posted, Author = u.Name, Views = t.Views }).ToList();
    }

#endif
}
