// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Data.Common;

namespace YAF.Orm.Benchmarks;

/// <summary>
/// Commands of plain ADO.NET.
/// </summary>
internal static class PlainCommand
{
    public static DbCommand CreateCommand(this DbConnection connection, string sql)
    {
        var command = connection.CreateCommand();
        command.CommandText = sql;

        return command;
    }

    public static DbCommand AddParameter(this DbCommand command, string name, object value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);

        return command;
    }

    /// <summary>
    /// Adds the parameters for the columns of a message, without its key.
    /// </summary>
    public static DbCommand AddParameters(this DbCommand command, Message message, bool isSqlite)
    {
        return command
            .AddParameter("@TopicID", message.TopicID)
            .AddParameter("@MemberID", (object?)message.MemberID ?? DBNull.Value)
            .AddParameter("@Subject", (object?)message.Subject ?? DBNull.Value)
            .AddParameter("@Body", message.Body)
            .AddParameter("@Posted", BenchmarkTables.ToStored(message.Posted, isSqlite))
            .AddParameter("@Edited", BenchmarkTables.ToStored(message.Edited, isSqlite))
            .AddParameter("@IsApproved", BenchmarkTables.ToStored(message.IsApproved, isSqlite))
            .AddParameter("@Flags", message.Flags)
            .AddParameter("@Rating", (object?)message.Rating ?? DBNull.Value)
            .AddParameter("@RowKey", BenchmarkTables.ToStored(message.RowKey, isSqlite));
    }

    public static List<T> ReadAll<T>(this DbCommand command, Func<DbDataReader, T> read)
    {
        using var reader = command.ExecuteReader();
        var rows = new List<T>();

        while (reader.Read())
        {
            rows.Add(read(reader));
        }

        return rows;
    }
}
