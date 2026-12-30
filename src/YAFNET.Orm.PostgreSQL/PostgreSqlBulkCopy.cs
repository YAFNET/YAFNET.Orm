// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Data.Common;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Npgsql;
using Npgsql.PostgresTypes;

namespace YAF.Orm.PostgreSQL;

/// <summary>
/// Inserts rows with the binary COPY.
/// </summary>
internal static class PostgreSqlBulkCopy
{
    /// <summary>
    /// Writes the rows.
    /// </summary>
    /// <param name="command">The command with the text of the COPY.</param>
    /// <param name="rows">The rows.</param>
    /// <param name="types">The types of the columns, see <see cref="ReadTypesAsync"/>.</param>
    /// <param name="isAsync">False if the method must have ended when it returns.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The end of the operation.</returns>
    public static async ValueTask RunAsync(NpgsqlCommand command, BulkCopyRows rows, string[] types, bool isAsync, CancellationToken token)
    {
        if (!isAsync)
        {
            Run(command, rows, types, token);
            return;
        }

#if NET481
        // the driver does not look at a timeout and a token while it waits for the server asynchronously, the COPY could hang for ever
        await Task.Run(() => Run(command, rows, types, token), token).ConfigureAwait(false);
#else
        var writer = await command.Connection!.BeginBinaryImportAsync(command.CommandText, token).ConfigureAwait(false);

        await using (writer.ConfigureAwait(false))
        {
            writer.Timeout = TimeSpan.FromSeconds(command.CommandTimeout);

            while (await rows.ReadAsync(token).ConfigureAwait(false))
            {
                await writer.StartRowAsync(token).ConfigureAwait(false);

                for (var i = 0; i < types.Length; i++)
                {
                    if (rows.IsDBNull(i))
                    {
                        await writer.WriteNullAsync(token).ConfigureAwait(false);
                    }
                    else
                    {
                        await writer.WriteAsync(ToType(rows.GetValue(i), types[i]), types[i], token).ConfigureAwait(false);
                    }
                }
            }

            await writer.CompleteAsync(token).ConfigureAwait(false);
        }
#endif
    }

    private static void Run(NpgsqlCommand command, BulkCopyRows rows, string[] types, CancellationToken token)
    {
        using var writer = command.Connection!.BeginBinaryImport(command.CommandText);
        writer.Timeout = TimeSpan.FromSeconds(command.CommandTimeout);

        while (rows.Read())
        {
            token.ThrowIfCancellationRequested();
            writer.StartRow();

            for (var i = 0; i < types.Length; i++)
            {
                if (rows.IsDBNull(i))
                {
                    writer.WriteNull();
                }
                else
                {
                    writer.Write(ToType(rows.GetValue(i), types[i]), types[i]);
                }
            }
        }

        writer.Complete();
    }

    /// <summary>
    /// Locks the table like a COPY and asks for the types of the columns. The COPY itself would wait for the lock without looking at the timeout.
    /// The server converts nothing, and a column can have another type than the one of the library.
    /// </summary>
    /// <param name="query">The command, it gets its text here.</param>
    /// <param name="rows">The rows.</param>
    /// <param name="isAsync">False if the method must have ended when it returns.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The names of the types.</returns>
    public static async ValueTask<string[]> ReadTypesAsync(DbCommand query, BulkCopyRows rows, bool isAsync, CancellationToken token)
    {
#pragma warning disable S2077 // only quoted names
        query.CommandText = $"LOCK TABLE {rows.TableName} IN ROW EXCLUSIVE MODE; SELECT {rows.ColumnList} FROM {rows.TableName} WHERE FALSE";
#pragma warning restore S2077

#pragma warning disable S6966 // the synchronous branch
        using var reader = (NpgsqlDataReader)(isAsync ? await query.ExecuteReaderAsync(token).ConfigureAwait(false) : query.ExecuteReader());
#pragma warning restore S6966

        return [.. Enumerable.Range(0, reader.FieldCount).Select(i => GetName(reader.GetPostgresType(i)))];
    }

    /// <summary>
    /// Gets the name of a type. A domain has the format of the type it is made of.
    /// </summary>
    private static string GetName(PostgresType type)
    {
        while (type is PostgresDomainType domain)
        {
            type = domain.BaseType;
        }

        // the driver knows its own types by their usual names, for example character varying
        return type.Namespace == "pg_catalog" ? type.Name : type.FullName;
    }

    /// <summary>
    /// Converts a value as the server does it for a parameter, where the driver only accepts the exact type.
    /// </summary>
    private static object ToType(object value, string type)
    {
        return type switch
        {
            // the dates of the library are in UTC
            "timestamp with time zone" when value is DateTime date => DateTime.SpecifyKind(date, DateTimeKind.Utc),
            "double precision" when value is not double => Convert.ToDouble(value, CultureInfo.InvariantCulture),
            "real" when value is not float => Convert.ToSingle(value, CultureInfo.InvariantCulture),
            "numeric" when value is not decimal => Convert.ToDecimal(value, CultureInfo.InvariantCulture),
            _ => value
        };
    }
}
