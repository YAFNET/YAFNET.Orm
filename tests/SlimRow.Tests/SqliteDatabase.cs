// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;

using System.Data.SQLite;

namespace SlimRow.Tests;

/// <summary>
/// A database in memory that runs the generated SQL.
/// </summary>
internal sealed class SqliteDatabase : IDisposable
{
    private readonly SQLiteConnection connection = new("Data Source=:memory:;Foreign Keys=False");

    public SqliteDatabase()
    {
        this.connection.Open();
        this.Execute(TestSchema.Sql);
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
                row[i] = ReadValue(reader, i);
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

    /// <summary>
    /// Gets the value as it is stored, the driver converts it to the type of the column.
    /// </summary>
    private static object? ReadValue(SQLiteDataReader reader, int ordinal)
    {
        switch (reader.GetFieldAffinity(ordinal))
        {
            case TypeAffinity.Int64:
                return reader.GetInt64(ordinal);
            case TypeAffinity.Double:
                return reader.GetDouble(ordinal);
            case TypeAffinity.Text:
                return reader.GetString(ordinal);
            case TypeAffinity.Blob:
                var bytes = new byte[reader.GetBytes(ordinal, 0, null, 0, 0)];
                reader.GetBytes(ordinal, 0, bytes, 0, bytes.Length);

                return bytes;
            default:
                return null;
        }
    }

    private SQLiteCommand CreateCommand(SqlStatement statement)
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
