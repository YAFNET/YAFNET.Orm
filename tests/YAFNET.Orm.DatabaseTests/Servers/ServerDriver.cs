// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System.Data.Common;

namespace YAF.Orm.Tests;

/// <summary>
/// The driver of a database server.
/// </summary>
public abstract class ServerDriver : TestDriver
{
    private static readonly string[] Tables = ["User", "Forum", "Topic", "Message", "UserForum", "Attachment", "Duel", "Role"];

    private readonly TestServer server;

    private readonly ColumnTypes types;

    private protected ServerDriver(ServerImage image, ColumnTypes types)
        : base(image.Name)
    {
        this.server = new TestServer(image, this.CreateConnection);
        this.types = types;
    }

    /// <summary>
    /// Creates a driver that uses the server of another one.
    /// </summary>
    private protected ServerDriver(string name, ServerDriver other)
        : base(name)
    {
        this.server = other.server;
        this.types = other.types;
    }

    /// <summary>
    /// Gets a statement that runs for ten seconds and gives no rows.
    /// </summary>
    public abstract string Sleep { get; }

    /// <summary>
    /// Gets a query that needs a long time for a number.
    /// </summary>
    public abstract string SlowQuery { get; }

    /// <summary>
    /// Creates the tables again. All tests use the same database, a new one for each test would take too long.
    /// </summary>
    public override string CreateDatabase()
    {
        var connectionString = this.server.GetConnectionString();
        using var connection = this.CreateConnection(connectionString);
        connection.Open();
        this.Execute(connection, "DROP VIEW IF EXISTS [yaf_UserView]");

        foreach (var table in Tables)
        {
            this.Execute(connection, $"DROP TABLE IF EXISTS [yaf_{table}]");
        }

        this.Execute(connection, "DROP TABLE IF EXISTS [UserRole]");

        foreach (var statement in this.CreateSchema())
        {
            this.Execute(connection, statement);
        }

        return connectionString;
    }

    public override string CreateEmptyDatabase()
    {
        return this.server.CreateDatabase();
    }

    public override void DeleteEmptyDatabase(string connectionString)
    {
        this.server.DeleteDatabase(connectionString);
    }

    /// <summary>
    /// Stops the server if it was started.
    /// </summary>
    public void Stop()
    {
        this.server.Stop();
    }

    private string[] CreateSchema()
    {
        var (identity, boolean, date, guid, text, longText, bytes, number) = this.types;

        return
        [
            $"""
             CREATE TABLE [yaf_User] ([UserID] {identity} PRIMARY KEY, [BoardID] INT NOT NULL, [Name] {text}(255) NOT NULL, [Email] {text}(255) NULL,
               [Flags] INT DEFAULT 0 NOT NULL, [IsActive] {boolean} NOT NULL, [IsDirty] {boolean} NULL, [Joined] {date} NOT NULL, [LastVisit] {date} NULL,
               [ProviderKey] {guid} NOT NULL, [RankID] INT NULL, [Points] DECIMAL(18, 2) NULL, [Rights] INT NOT NULL, [Level] {text}(20) NULL)
             """,
            $"CREATE TABLE [yaf_Forum] ([ForumID] {identity} PRIMARY KEY, [ParentID] INT NULL, [Name] {text}(50) NOT NULL)",
            $"""
             CREATE TABLE [yaf_Topic] ([TopicID] {identity} PRIMARY KEY, [ForumID] INT NOT NULL, [UserID] INT NOT NULL, [PollID] INT NULL,
               [Topic] {text}(100) NULL, [Views] INT NOT NULL, [Flags] INT NOT NULL, [LastPosted] {date} NULL)
             """,
            $"CREATE TABLE [yaf_Message] ([MessageID] {identity} PRIMARY KEY, [TopicID] INT NOT NULL, [UserID] INT NOT NULL, [Text] {longText} NULL)",
            "CREATE TABLE [yaf_UserForum] ([UserID] INT NOT NULL, [ForumID] INT NOT NULL, [AccessMaskID] INT NOT NULL, PRIMARY KEY ([UserID], [ForumID]))",
            $"""
             CREATE TABLE [yaf_Attachment] ([AttachmentID] {identity} PRIMARY KEY, [FileData] {bytes} NULL, [FileKey] {guid} NULL, [Size] {number} NULL,
               [Bytes] BIGINT NULL, [Small] INT NULL, [Tiny] INT NULL, [Level] {text}(20) NULL, [Rights] INT NULL)
             """,
            $"CREATE TABLE [yaf_Duel] ([DuelID] {identity} PRIMARY KEY, [UserID] INT NOT NULL, [OpponentID] INT NULL)",
            $"CREATE TABLE [yaf_Role] ([Id] {guid} NOT NULL PRIMARY KEY, [Name] {text}(50) NULL)",
            "CREATE TABLE [UserRole] ([UserID] INT NOT NULL, [RoleID] INT NOT NULL, PRIMARY KEY ([UserID], [RoleID]))",
            "CREATE INDEX [idx_user_name] ON [yaf_User] ([Name])",
            "CREATE INDEX [idx_user_joined] ON [yaf_User] ([Joined])"
        ];
    }

    /// <summary>
    /// Runs a statement whose names are in brackets.
    /// </summary>
    private void Execute(DbConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = this.QuoteNames(sql);
        command.ExecuteNonQuery();
    }

    private protected virtual string QuoteNames(string sql)
    {
        return sql;
    }
}
