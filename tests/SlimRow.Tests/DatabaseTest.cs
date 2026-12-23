// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Data.Common;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

using NUnit.Framework;

namespace SlimRow.Tests;

/// <summary>
/// A test with a new database file and an open connection. The fixture runs with each driver.
/// </summary>
public abstract class DatabaseTest(Driver driver)
{
    protected static readonly DateTime Start = SampleData.Start;

    protected Driver Driver { get; } = driver;

    protected string ConnectionString { get; private set; } = string.Empty;

    protected Database Database { get; private set; } = null!;

    protected DatabaseConnection Db { get; private set; } = null!;

    /// <summary>
    /// Gets the SQL of the commands of <see cref="Db"/> since the start of the test.
    /// </summary>
    protected List<string> Commands { get; } = [];

    private string FileName { get; set; } = string.Empty;

    [SetUp]
    public void CreateDatabase()
    {
        this.FileName = Path.Combine(Path.GetTempPath(), $"SlimRow-{Guid.NewGuid():N}.db");
        this.ConnectionString = $"Data Source={this.FileName};Foreign Keys=False";
        this.Database = new Database(this.Driver.CreateDialect(), this.ConnectionString);
        this.Db = this.Database.Open();
        this.Db.Execute("PRAGMA synchronous = OFF");
        this.Db.Execute(TestSchema.Sql);
        this.Commands.Clear();
        this.Db.BeforeExecute = command => this.Commands.Add(command.CommandText);
    }

    /// <summary>
    /// The file can't be deleted if a command or a reader is still open.
    /// </summary>
    [TearDown]
    public void DeleteDatabase()
    {
        this.Db.Dispose();
        this.Driver.ClearPool();
        File.Delete(this.FileName);
    }

    /// <summary>
    /// The synchronous and the asynchronous method have to give the same.
    /// </summary>
    protected static async Task<T> Same<T>(T result, Task<T> task)
    {
        var asyncResult = await task;
        Assert.That(asyncResult, Is.EqualTo(result).UsingPropertiesComparer());

        return result;
    }

    protected static User NewUser(string name, int? rank = null)
    {
        return new User { Name = name, RankID = rank, Joined = Start };
    }

    /// <summary>
    /// Adds the 40 users of the sample data.
    /// </summary>
    protected List<User> AddUsers()
    {
        var users = SampleData.CreateUsers();
        this.Db.BulkInsert(users);
        this.Commands.Clear();

        return users;
    }

    /// <summary>
    /// Adds two forums and three topics; the last topic belongs to a user that does not exist.
    /// </summary>
    protected void AddTopics()
    {
        this.Db.InsertAll([new Forum { Name = "first" }, new Forum { Name = "second", ParentID = 1 }, new Forum { Name = "empty" }]);
        this.Db.InsertAll(
        [
            new Topic { ForumID = 1, UserID = 1, TopicName = "a", Views = 5 },
            new Topic { ForumID = 1, UserID = 2, TopicName = "b", Views = 7, PollID = 3 },
            new Topic { ForumID = 2, UserID = 99, TopicName = "c", LastPosted = Start }
        ]);
        this.Commands.Clear();
    }

    /// <summary>
    /// Reads the first row with the driver only.
    /// </summary>
    protected object?[] ReadRaw(string sql)
    {
        using var connection = this.Driver.CreateConnection(this.ConnectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        using var reader = command.ExecuteReader();
        Assert.That(reader.Read(), Is.True);

        return [.. Enumerable.Range(0, reader.FieldCount).Select(i => reader.IsDBNull(i) ? null : reader.GetValue(i))];
    }

    protected DbConnection OpenRaw()
    {
        var connection = this.Driver.CreateConnection(this.ConnectionString);
        connection.Open();

        return connection;
    }
}
