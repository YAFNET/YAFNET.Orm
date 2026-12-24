// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Linq;
using System.Reflection;

using YAF.Orm.Attributes;
using YAF.Orm.Sqlite;

namespace YAF.Orm.Benchmarks;

/// <summary>
/// Creates the tables and rows with plain ADO.NET, so that no candidate has done anything before it is measured. Except for GUIDs the
/// column types are those the library uses.
/// </summary>
internal static class BenchmarkTables
{
    public static readonly string[] Names = [nameof(Message), nameof(Topic), nameof(Member), nameof(Profile)];

    public static void Create(DbConnection connection, bool isSqlite)
    {
        using var transaction = connection.BeginTransaction();

        Create(transaction, isSqlite, SampleRows.Messages);
        Create(transaction, isSqlite, SampleRows.Topics);
        Create(transaction, isSqlite, SampleRows.Members);
        Create(transaction, isSqlite, SampleRows.Profiles);
        Execute(transaction, "CREATE INDEX idx_message_topicid ON Message (TopicID)");

        transaction.Commit();
    }

    /// <summary>
    /// Converts a value to the one that is stored: SQLite has no type for a date, a GUID and a bool.
    /// </summary>
    public static object ToStored(object? value, bool isSqlite)
    {
        return value switch
        {
            null => DBNull.Value,
            DateTime date when isSqlite => SqliteDate.Format(date),
            Guid guid when isSqlite => guid.ToByteArray(),
            bool flag when isSqlite => flag ? 1 : 0,
            _ => value
        };
    }

    private static void Create<T>(DbTransaction transaction, bool isSqlite, IEnumerable<T> rows)
    {
        var properties = typeof(T).GetProperties();
        Execute(transaction, $"CREATE TABLE {typeof(T).Name} ({string.Join(", ", properties.Select(property => $"{property.Name} {GetColumnType(property, isSqlite)}"))})");

        PropertyInfo[] values = [.. properties.Where(property => property.Name != "ID")];

        using var command = transaction.Connection!.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = $"INSERT INTO {typeof(T).Name} ({string.Join(", ", values.Select(property => property.Name))}) VALUES ({string.Join(", ", values.Select(property => "@" + property.Name))})";

        foreach (var row in rows)
        {
            command.Parameters.Clear();

            foreach (var property in values)
            {
                command.AddParameter("@" + property.Name, ToStored(property.GetValue(row), isSqlite));
            }

            command.ExecuteNonQuery();
        }
    }

    private static string GetColumnType(PropertyInfo property, bool isSqlite)
    {
        if (property.Name == "ID")
        {
            return isSqlite ? "INTEGER PRIMARY KEY AUTOINCREMENT" : "INT IDENTITY(1, 1) NOT NULL PRIMARY KEY";
        }

        var type = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
        var isRequired = property.PropertyType.IsValueType ? type == property.PropertyType : Attribute.IsDefined(property, typeof(RequiredAttribute));

        return GetColumnType(type, property.GetCustomAttribute<StringLengthAttribute>()?.Length, isSqlite) + (isRequired ? " NOT NULL" : " NULL");
    }

    private static string GetColumnType(Type type, int? length, bool isSqlite)
    {
        return Type.GetTypeCode(type) switch
        {
            TypeCode.Int32 => isSqlite ? "INTEGER" : "INT",
            TypeCode.Boolean => isSqlite ? "INTEGER" : "BIT",
            TypeCode.Double => isSqlite ? "DOUBLE" : "FLOAT",
            TypeCode.DateTime => isSqlite ? "VARCHAR(8000)" : "DATETIME",
            TypeCode.String when length == null => isSqlite ? "NVARCHAR(1000000)" : "NVARCHAR(MAX)",
            TypeCode.String => $"NVARCHAR({length})",


            // the library has CHAR(36) on SQLite, but System.Data.SQLite then gives Dapper a text made of the 16 bytes; the stored values are the same
            _ => isSqlite ? "BLOB" : "UNIQUEIDENTIFIER"
        };
    }

    private static void Execute(DbTransaction transaction, string sql)
    {
        using var command = transaction.Connection!.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }
}
