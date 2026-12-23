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
/// Inserts 500 rows in a transaction, one statement for each row. The rows are deleted again, all candidates do this in the same way.
/// </summary>
public class InsertRows : Workload
{
    private const string Query =
        "INSERT INTO Message (TopicID, MemberID, Subject, Body, Posted, Edited, IsApproved, Flags, Rating, RowKey) "
        + "VALUES (@TopicID, @MemberID, @Subject, @Body, @Posted, @Edited, @IsApproved, @Flags, @Rating, @RowKey)";

    private readonly List<Message> messages = [.. SampleRows.Messages];

    /// <summary>
    /// Gets or sets a value indicating whether the rows stay in the table, so that they can be compared.
    /// </summary>
    public bool KeepsRows { get; set; }

    [Benchmark(Baseline = true)]
    public int AdoNet()
    {
        var count = 0;

        using (var transaction = this.Connection.BeginTransaction())
        using (var command = this.Connection.CreateCommand(Query))
        {
            command.Transaction = transaction;

            foreach (var message in this.messages)
            {
                command.Parameters.Clear();
                count += command.AddParameters(message, this.IsSqlite).ExecuteNonQuery();
            }

            transaction.Commit();
        }

        return count + this.DeleteNewRows();
    }

    [Benchmark]
    public int SlimRow()
    {
        return this.Db.InsertAll(this.messages) + this.DeleteNewRows();
    }

    [Benchmark]
    public int Dapper()
    {
        int count;

        using (var transaction = this.DapperDb.BeginTransaction())
        {
            count = SqlMapper.Execute(this.DapperDb, Query, this.messages, transaction);
            transaction.Commit();
        }

        return count + this.DeleteNewRows();
    }

#if !NET481

    [Benchmark]
    public int EfCore()
    {
        this.messages.ForEach(message => message.ID = 0);
        this.Context.AddRange(this.messages);
        var count = this.Context.SaveChanges();
        this.Context.ChangeTracker.Clear();

        return count + this.DeleteNewRows();
    }

#endif

    private int DeleteNewRows()
    {
        if (this.KeepsRows)
        {
            return 0;
        }

        using var command = this.Connection.CreateCommand("DELETE FROM Message WHERE ID > 500");

        return command.ExecuteNonQuery();
    }
}
