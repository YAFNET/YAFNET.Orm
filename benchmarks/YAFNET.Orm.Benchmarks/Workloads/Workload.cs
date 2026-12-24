// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Data.Common;

using BenchmarkDotNet.Attributes;

namespace YAF.Orm.Benchmarks;

/// <summary>
/// The connection and the candidates of a workload. A workload is a class with a method for each candidate, all of them return the same rows
/// with the same values; <see cref="CandidateCheck"/> checks this. What a candidate needs is created at its first use, so a new process can
/// measure this as well.
/// </summary>
public abstract class Workload
{
    private DatabaseConnection? db;

#if !NET481

    private BenchmarkContext? context;

#endif

    /// <summary>
    /// Gets the databases of this run.
    /// </summary>
    public IEnumerable<BenchmarkDatabase> Databases =>
#if NET481
        SqlServerContainer.IsStarted ? [BenchmarkDatabase.SqlServer] : [BenchmarkDatabase.SystemDataSqlite];
#else
        SqlServerContainer.IsStarted ? [BenchmarkDatabase.SqlServer] : [BenchmarkDatabase.SystemDataSqlite, BenchmarkDatabase.MicrosoftDataSqlite];
#endif

    [ParamsSource(nameof(Databases))]
    public BenchmarkDatabase Database { get; set; }

    protected bool IsSqlite => this.Database != BenchmarkDatabase.SqlServer;

    /// <summary>
    /// Gets the connection of the driver, for plain ADO.NET.
    /// </summary>
    protected DbConnection Connection { get; private set; } = null!;

    /// <summary>
    /// Gets the reader for plain ADO.NET.
    /// </summary>
    private protected PlainReader Plain { get; private set; } = null!;

    /// <summary>
    /// Gets the connection for this library.
    /// </summary>
    protected DatabaseConnection Db =>
        this.db ??= new Database(BenchmarkDriver.CreateDialect(this.Database), string.Empty).Wrap(this.Connection);

    /// <summary>
    /// Gets the connection for Dapper.
    /// </summary>
    protected DbConnection DapperDb
    {
        get
        {
            DapperTypes.Register(this.IsSqlite);

            return this.Connection;
        }
    }

#if !NET481

    /// <summary>
    /// Gets the context for EF Core.
    /// </summary>
    protected BenchmarkContext Context => this.context ??= BenchmarkContext.Create(this.Connection, this.IsSqlite);

#endif

    /// <summary>
    /// Opens the connection.
    /// </summary>
    [GlobalSetup]
    public void Open()
    {
        this.Connection = BenchmarkDriver.Open(this.Database);
        this.Plain = new PlainReader(this.Database);
    }

    /// <summary>
    /// Closes the connection.
    /// </summary>
    [GlobalCleanup]
    public void Close()
    {
#if !NET481
        this.context?.Dispose();
#endif
        this.Connection.Dispose();
    }

    /// <summary>
    /// Gets the content of all tables, to compare what the candidates have written.
    /// </summary>
    internal string ReadTables()
    {
        var rows = new List<string>();

        foreach (var table in BenchmarkTables.Names)
        {
            using var command = this.Connection.CreateCommand($"SELECT * FROM {table} ORDER BY ID");

            rows.AddRange(command.ReadAll(reader =>
            {
                var values = new object[reader.FieldCount];
                reader.GetValues(values);

                return ResultText.Of(values);
            }));
        }

        return string.Join(Environment.NewLine, rows);
    }
}
