// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Data;

using Dapper;

using SlimRow.Sqlite;

namespace SlimRow.Benchmarks;

/// <summary>
/// Tells Dapper how dates and GUIDs are stored. Without it, a date of SQLite is read as local time and a GUID can't be read. The processes use
/// one database each, so the handlers can be static.
/// </summary>
internal static class DapperTypes
{
    private static bool? isSqlite;

    public static void Register(bool forSqlite)
    {
        if (isSqlite == forSqlite)
        {
            return;
        }

        isSqlite = forSqlite;
        SqlMapper.ResetTypeHandlers();
        SqlMapper.RemoveTypeMap(typeof(DateTime));
        SqlMapper.RemoveTypeMap(typeof(DateTime?));

        if (forSqlite)
        {
            SqlMapper.RemoveTypeMap(typeof(Guid));
            SqlMapper.AddTypeHandler(new SqliteDateHandler());
            SqlMapper.AddTypeHandler(new SqliteGuidHandler());
        }
        else
        {
            SqlMapper.AddTypeHandler(new ServerDateHandler());
        }
    }

    private sealed class SqliteDateHandler : SqlMapper.TypeHandler<DateTime>
    {
        public override DateTime Parse(object value)
        {
            return SqliteDate.Parse((string)value);
        }

        public override void SetValue(IDbDataParameter parameter, DateTime value)
        {
            parameter.Value = SqliteDate.Format(value);
        }
    }

    private sealed class SqliteGuidHandler : SqlMapper.TypeHandler<Guid>
    {
        public override Guid Parse(object value)
        {
            return new Guid((byte[])value);
        }

        public override void SetValue(IDbDataParameter parameter, Guid value)
        {
            parameter.Value = value.ToByteArray();
        }
    }

    private sealed class ServerDateHandler : SqlMapper.TypeHandler<DateTime>
    {
        public override DateTime Parse(object value)
        {
            return DateTime.SpecifyKind((DateTime)value, DateTimeKind.Utc);
        }

        public override void SetValue(IDbDataParameter parameter, DateTime value)
        {
            parameter.DbType = DbType.DateTime;
            parameter.Value = value;
        }
    }
}
