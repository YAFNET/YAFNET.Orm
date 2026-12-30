// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Diagnostics;
using System.Threading;

using NUnit.Framework;

namespace YAF.Orm.Tests;

/// <summary>
/// A database server for the tests: the one of a connection string in an environment variable, or a new container. The tests use a database
/// of their own that is deleted at the end.
/// </summary>
internal sealed class TestServer(ServerImage image, Func<string, DbConnection> createConnection)
{
    private static readonly TimeSpan StartTimeout = TimeSpan.FromMinutes(3);

    private readonly string databaseName = $"yaform_{Guid.NewGuid():N}";

    private string? serverConnectionString;

    private string? connectionString;

    private string? containerName;

    private Exception? startError;

    /// <summary>
    /// Gets the connection string of the database, and starts the server before the first test that needs it. Without a server the test is
    /// skipped.
    /// </summary>
    public string GetConnectionString()
    {
        if (this.startError != null)
        {
            throw new InvalidOperationException($"{image.Name} did not start.", this.startError);
        }

        if (this.connectionString == null)
        {
            this.serverConnectionString = Environment.GetEnvironmentVariable(image.Variable);

            if (string.IsNullOrEmpty(this.serverConnectionString) && DockerCommand.Unavailable is { } problem)
            {
                Assert.Ignore($"No {image.Name}: {problem} The variable {image.Variable} can have the connection string of a server.");
            }

            try
            {
                this.Start();
            }
            catch (Exception exception)
            {
                this.startError = exception;

                throw;
            }
        }

        return this.connectionString!;
    }

    /// <summary>
    /// Creates another database.
    /// </summary>
    /// <returns>The connection string. It has no pool, an open connection would prevent that the database is deleted.</returns>
    public string CreateDatabase()
    {
        var name = $"yaform_{Guid.NewGuid():N}";
        var builder = new DbConnectionStringBuilder { ConnectionString = this.GetConnectionString(), ["Database"] = name, ["Pooling"] = "False" };
        this.Execute(string.Format(image.CreateDatabase, name));

        return builder.ConnectionString;
    }

    /// <summary>
    /// Deletes a database of <see cref="CreateDatabase"/>.
    /// </summary>
    public void DeleteDatabase(string database)
    {
        this.Execute(string.Format(image.DropDatabase, new DbConnectionStringBuilder { ConnectionString = database }["Database"]));
    }

    /// <summary>
    /// Deletes the database or the container.
    /// </summary>
    public void Stop()
    {
        if (this.containerName != null)
        {
            DockerCommand.Run($"rm --force --volumes {this.containerName}");
            this.containerName = null;
        }
        else if (this.connectionString != null)
        {
            this.Execute(string.Format(image.DropDatabase, this.databaseName));
        }

        // several drivers can use the same server
        this.connectionString = null;
    }

    private void Start()
    {
        if (string.IsNullOrEmpty(this.serverConnectionString))
        {
            this.serverConnectionString = this.StartContainer();
            this.WaitForServer();
        }

        this.Execute(string.Format(image.CreateDatabase, this.databaseName));
        this.connectionString = new DbConnectionStringBuilder { ConnectionString = this.serverConnectionString, ["Database"] = this.databaseName }.ConnectionString;
    }

    private string StartContainer()
    {
        var password = $"Aa1!{Guid.NewGuid():N}";
        this.containerName = $"yaform-{image.Name.ToLowerInvariant()}-{Process.GetCurrentProcess().Id}";

        // Docker reads the value of a variable without = from its own environment
        DockerCommand.Run(
            $"run --detach --name {this.containerName} --publish 127.0.0.1::{image.Port} --env {image.PasswordVariable} {image.Options} {image.Image}",
            new Dictionary<string, string> { [image.PasswordVariable] = password });

        var address = DockerCommand.Run($"port {this.containerName} {image.Port}/tcp").Split('\n')[0].Trim();

        return string.Format(image.ConnectionString, address.Substring(address.LastIndexOf(':') + 1), password);
    }

    private void WaitForServer()
    {
        var watch = Stopwatch.StartNew();

        while (true)
        {
            try
            {
                this.Execute("SELECT 1");

                return;
            }
            catch (Exception exception) when (exception is DbException or TimeoutException or InvalidOperationException)
            {
                if (watch.Elapsed > StartTimeout)
                {
                    throw new TimeoutException($"{image.Name} did not answer within {StartTimeout.TotalMinutes} minutes.", exception);
                }

                Thread.Sleep(500);
            }
        }
    }

    private void Execute(string sql)
    {
        using var connection = createConnection(this.serverConnectionString!);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }
}
