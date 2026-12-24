// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using BenchmarkDotNet.Attributes;

using YAF.Orm.SqlServer;

namespace YAF.Orm.Benchmarks;

/// <summary>
/// Builds the SQL of queries without a database. The other candidates get their SQL as text, there is nothing to compare with.
/// </summary>
public class SqlText
{
    private readonly SqlServerDialect dialect = new();

    private int topicId = 7;

    [Benchmark]
    public string Condition()
    {
        var id = this.topicId;

        return this.dialect.From<Message>().Where(x => x.TopicID == id && x.IsApproved && (x.Flags & 4) != 4).ToSql().Text;
    }

    [Benchmark]
    public string Join()
    {
        var id = this.topicId;

        return this.dialect.From<Message>()
            .Join<Topic>((m, t) => m.TopicID == t.ID)
            .Join<Member>((m, u) => m.MemberID == u.ID)
            .Where<Topic>(t => t.ForumID == id)
            .OrderByDescending(m => m.Posted)
            .Skip(20).Take(20)
            .Select<Message, Topic, Member>((m, t, u) => new { m.ID, m.Subject, m.Posted, Author = u.Name, t.Views })
            .ToSql().Text;
    }
}
