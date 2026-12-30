// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace YAF.Orm.Tests;

/// <summary>
/// A driver without a database whose columns have fixed types. It returns a table and remembers what was closed.
/// </summary>
internal sealed class FakeConnection : DbConnection
{
    private string databaseName = string.Empty;

    public DataTable Result { get; set; } = new();

    /// <summary>
    /// Gets or sets the exception of the next commands.
    /// </summary>
    public Exception? Error { get; set; }

    public List<FakeCommand> Commands { get; } = [];

    /// <summary>
    /// Gets or sets the action that is called when a command is cancelled.
    /// </summary>
    public Action? Cancelling { get; set; }

    public int CancelCalls { get; private set; }

    [AllowNull]
    public override string ConnectionString { get; set; } = string.Empty;

    public override string Database => this.databaseName;

    public override string DataSource => string.Empty;

    public override string ServerVersion => "1";

    public override ConnectionState State => ConnectionState.Open;

    /// <summary>
    /// Sets a result with one row.
    /// </summary>
    public void SetRow(params (string Name, object Value)[] columns)
    {
        this.Result = new DataTable();

        foreach (var (name, value) in columns)
        {
            this.Result.Columns.Add(name, value.GetType());
        }

        this.Result.Rows.Add([.. columns.Select(column => column.Value)]);
    }

    /// <summary>
    /// Sets a result with a NULL in a column of a type.
    /// </summary>
    public void SetNull(string name, Type type)
    {
        this.Result = new DataTable();
        this.Result.Columns.Add(name, type);
        this.Result.Rows.Add(DBNull.Value);
    }

    /// <summary>
    /// Reports another state, as a driver does it when the server is gone.
    /// </summary>
    public void ChangeState(ConnectionState state)
    {
        this.OnStateChange(new StateChangeEventArgs(ConnectionState.Open, state));
    }

    public override void ChangeDatabase(string databaseName)
    {
        this.databaseName = databaseName;
    }

    public void Cancel()
    {
        this.CancelCalls++;
        this.Cancelling?.Invoke();
    }

    public override void Close()
    {
    }

    public override void Open()
    {
    }

    protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel)
    {
        return new FakeTransaction(this, isolationLevel);
    }

    protected override DbCommand CreateDbCommand()
    {
        var command = new FakeCommand(this);
        this.Commands.Add(command);

        return command;
    }
}

internal sealed class FakeTransaction(FakeConnection connection, IsolationLevel isolationLevel) : DbTransaction
{
    public override IsolationLevel IsolationLevel => isolationLevel;

    protected override DbConnection DbConnection => connection;

    public override void Commit()
    {
    }

    public override void Rollback()
    {
    }
}

internal sealed class FakeCommand(FakeConnection connection) : DbCommand
{
    public bool IsDisposed { get; private set; }

    public DataTableReader? Reader { get; private set; }

    public int AsyncCalls { get; private set; }

    public int SyncCalls { get; private set; }

    [AllowNull]
    public override string CommandText { get; set; } = string.Empty;

    public override int CommandTimeout { get; set; }

    public override CommandType CommandType { get; set; }

    public override bool DesignTimeVisible { get; set; }

    public override UpdateRowSource UpdatedRowSource { get; set; }

    protected override DbConnection? DbConnection { get; set; } = connection;

    protected override DbParameterCollection DbParameterCollection { get; } = new FakeParameters();

    protected override DbTransaction? DbTransaction { get; set; }

    public override void Cancel()
    {
        connection.Cancel();
    }

    public override int ExecuteNonQuery()
    {
        this.SyncCalls++;

        return connection.Error == null ? -1 : throw connection.Error;
    }

    public override Task<int> ExecuteNonQueryAsync(CancellationToken cancellationToken)
    {
        this.AsyncCalls++;

        return connection.Error == null ? Task.FromResult(-1) : Task.FromException<int>(connection.Error);
    }

    public override object? ExecuteScalar()
    {
        throw new NotSupportedException();
    }

    public override void Prepare()
    {
    }

    protected override DbParameter CreateDbParameter()
    {
        return new FakeParameter();
    }

    protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior)
    {
        this.SyncCalls++;

        return this.OpenReader();
    }

    protected override async Task<DbDataReader> ExecuteDbDataReaderAsync(CommandBehavior behavior, CancellationToken cancellationToken)
    {
        this.AsyncCalls++;

        // a step that is really asynchronous
        await Task.Yield();

        return this.OpenReader();
    }

    protected override void Dispose(bool disposing)
    {
        this.IsDisposed = true;
        base.Dispose(disposing);
    }

    private DataTableReader OpenReader()
    {
        this.Reader = connection.Error == null ? connection.Result.CreateDataReader() : throw connection.Error;

        return this.Reader;
    }
}

internal sealed class FakeParameter : DbParameter
{
    public override DbType DbType { get; set; }

    public override ParameterDirection Direction { get; set; }

    public override bool IsNullable { get; set; }

    [AllowNull]
    public override string ParameterName { get; set; } = string.Empty;

    public override int Size { get; set; }

    [AllowNull]
    public override string SourceColumn { get; set; } = string.Empty;

    public override bool SourceColumnNullMapping { get; set; }

    public override object? Value { get; set; }

    public override void ResetDbType()
    {
    }
}

internal sealed class FakeParameters : DbParameterCollection
{
    private readonly List<object> items = [];

    public override int Count => this.items.Count;

    public override object SyncRoot => this.items;

    public override int Add(object value)
    {
        this.items.Add(value);

        return this.items.Count - 1;
    }

    public override void AddRange(Array values)
    {
        this.items.AddRange(values.Cast<object>());
    }

    public override void Clear()
    {
        this.items.Clear();
    }

    public override bool Contains(object value)
    {
        return this.items.Contains(value);
    }

    public override bool Contains(string value)
    {
        return this.IndexOf(value) >= 0;
    }

    public override void CopyTo(Array array, int index)
    {
        ((ICollection)this.items).CopyTo(array, index);
    }

    public override IEnumerator GetEnumerator()
    {
        return this.items.GetEnumerator();
    }

    public override int IndexOf(object value)
    {
        return this.items.IndexOf(value);
    }

    public override int IndexOf(string parameterName)
    {
        return this.items.FindIndex(item => ((DbParameter)item).ParameterName == parameterName);
    }

    public override void Insert(int index, object value)
    {
        this.items.Insert(index, value);
    }

    public override void Remove(object value)
    {
        this.items.Remove(value);
    }

    public override void RemoveAt(int index)
    {
        this.items.RemoveAt(index);
    }

    public override void RemoveAt(string parameterName)
    {
        this.items.RemoveAt(this.IndexOf(parameterName));
    }

    protected override DbParameter GetParameter(int index)
    {
        return (DbParameter)this.items[index];
    }

    protected override DbParameter GetParameter(string parameterName)
    {
        return (DbParameter)this.items[this.IndexOf(parameterName)];
    }

    protected override void SetParameter(int index, DbParameter value)
    {
        this.items[index] = value;
    }

    protected override void SetParameter(string parameterName, DbParameter value)
    {
        this.items[this.IndexOf(parameterName)] = value;
    }
}
