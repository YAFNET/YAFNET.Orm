// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

using NUnit.Framework;

namespace YAF.Orm.Tests;

/// <summary>
/// A test with new tables and an open connection. The fixture runs with each driver.
/// </summary>
public abstract class DatabaseTest(TestDriver driver)
{
    protected static readonly DateTime Start = SampleData.Start;

    protected TestDriver Driver { get; } = driver;

    protected string ConnectionString { get; private set; } = string.Empty;

    protected Database Database { get; private set; } = null!;

    protected DatabaseConnection Db { get; private set; } = null!;

    /// <summary>
    /// Gets the SQL of the commands of <see cref="Db"/> since the start of the test.
    /// </summary>
    protected List<string> Commands { get; } = [];

    [SetUp]
    public void CreateDatabase()
    {
        this.ConnectionString = this.Driver.CreateDatabase();
        this.Database = new Database(this.Driver.CreateDialect(), this.ConnectionString);
        this.Db = this.Database.Open();
        this.Commands.Clear();
        this.Db.BeforeExecute = command => this.Commands.Add(command.CommandText);
    }

    [TearDown]
    public void DeleteDatabase()
    {
        // null if the database is not available
        if (this.Db != null)
        {
            this.Db.Dispose();
            this.Driver.DeleteDatabase(this.ConnectionString);
            this.Db = null!;
        }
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
    /// Gets the 40 users of the sample data with the dates as they are stored.
    /// </summary>
    protected List<User> CreateUsers()
    {
        return SampleData.CreateUsers(this.Driver.Round);
    }

    /// <summary>
    /// Quotes the names in a SQL text, these are the words with upper and lower case. PostgreSQL changes them to lower case otherwise.
    /// </summary>
    protected string Quote(string sql)
    {
        return Regex.Replace(sql, @"(?<![@'\w])\w*[A-Z][a-z]\w*", match => this.Database.Dialect.QuoteName(match.Value));
    }

    /// <summary>
    /// Creates a table that is not in the schema of the tests. The servers keep it after the test, and two drivers can have the same server,
    /// so it is dropped before.
    /// </summary>
    protected void CreateTable<T>()
    {
        this.Db.DropTable<T>();
        this.Db.CreateTable<T>();
    }

    /// <summary>
    /// Adds the 40 users of the sample data.
    /// </summary>
    protected List<User> AddUsers()
    {
        var users = this.CreateUsers();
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
