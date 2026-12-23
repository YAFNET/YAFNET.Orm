// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;

using Microsoft.Data.Sqlite;

namespace SlimRow.Tests;

/// <summary>
/// A database in memory that runs the generated SQL.
/// </summary>
internal sealed class SqliteDatabase : IDisposable
{
    private readonly SqliteConnection connection = new("Data Source=:memory:;Foreign Keys=False");

    public SqliteDatabase()
    {
        this.connection.Open();
        this.Execute("""
            CREATE TABLE "yaf_User" ("UserID" INTEGER PRIMARY KEY AUTOINCREMENT, "BoardID" INTEGER NOT NULL, "Name" NVARCHAR(255) NOT NULL,
              "Email" NVARCHAR(255), "Flags" INTEGER NOT NULL, "IsActive" INTEGER NOT NULL, "IsDirty" INTEGER, "Joined" VARCHAR(8000) NOT NULL,
              "LastVisit" VARCHAR(8000), "ProviderKey" CHAR(36) NOT NULL, "RankID" INTEGER, "Points" DECIMAL(18,2), "Rights" INTEGER NOT NULL,
              "Level" NVARCHAR(20));
            CREATE TABLE "yaf_Forum" ("ForumID" INTEGER PRIMARY KEY AUTOINCREMENT, "ParentID" INTEGER, "Name" NVARCHAR(50) NOT NULL);
            CREATE TABLE "yaf_Topic" ("TopicID" INTEGER PRIMARY KEY AUTOINCREMENT, "ForumID" INTEGER NOT NULL, "UserID" INTEGER NOT NULL,
              "PollID" INTEGER, "Topic" NVARCHAR(100), "Views" INTEGER NOT NULL, "Flags" INTEGER NOT NULL, "LastPosted" VARCHAR(8000));
            CREATE TABLE "yaf_Message" ("MessageID" INTEGER PRIMARY KEY AUTOINCREMENT, "TopicID" INTEGER NOT NULL, "UserID" INTEGER NOT NULL,
              "Text" NVARCHAR(1000000));
            CREATE TABLE "yaf_UserForum" ("UserID" INTEGER NOT NULL, "ForumID" INTEGER NOT NULL, "AccessMaskID" INTEGER NOT NULL,
              PRIMARY KEY ("UserID", "ForumID"));
            """);
    }

    public StatementBuilder Build { get; } = new(Check.Sqlite);

    public void Dispose()
    {
        this.connection.Dispose();
    }

    public int Execute(string sql)
    {
        return this.Execute(new SqlStatement(sql, []));
    }

    public int Execute(SqlStatement statement)
    {
        using var command = this.CreateCommand(statement);

        return command.ExecuteNonQuery();
    }

    public void Insert<T>(params T[] entities)
        where T : class
    {
        foreach (var statement in this.Build.BulkInsert(entities))
        {
            this.Execute(statement);
        }
    }

    public List<object?[]> Read(string sql)
    {
        return this.Read(new SqlStatement(sql, []));
    }

    public List<object?[]> Read(SqlStatement statement)
    {
        using var command = this.CreateCommand(statement);
        using var reader = command.ExecuteReader();
        var result = new List<object?[]>();

        while (reader.Read())
        {
            var row = new object?[reader.FieldCount];

            for (var i = 0; i < row.Length; i++)
            {
                row[i] = reader.IsDBNull(i) ? null : reader.GetValue(i);
            }

            result.Add(row);
        }

        return result;
    }

    /// <summary>
    /// Reads the first column, once with parameters and once with the values in the text. Both have to give the same.
    /// </summary>
    public object?[] ReadColumn(Query query)
    {
        object?[] result = [.. this.Read(query.ToSql()).Select(row => row[0])];
        object?[] inline = [.. this.Read(query.ToInlineSql()).Select(row => row[0])];

        return result.SequenceEqual(inline)
            ? result
            : throw new InvalidOperationException($"{query.ToSql()} and {query.ToInlineSql()} give different rows.");
    }

    public object? ReadScalar(SqlStatement statement)
    {
        return this.Read(statement).Single()[0];
    }

    public int[] FindUsers(Expression<Func<User, bool>> condition)
    {
        return [.. this.ReadColumn(Check.Sqlite.From<User>().Where(condition).OrderBy(x => x.ID).Select(x => x.ID)).Select(Convert.ToInt32)];
    }

    private SqliteCommand CreateCommand(SqlStatement statement)
    {
        var command = this.connection.CreateCommand();
        command.CommandText = statement.Text;

        foreach (var parameter in statement.Parameters)
        {
            command.Parameters.AddWithValue(parameter.Name, parameter.Value ?? DBNull.Value);
        }

        return command;
    }
}
