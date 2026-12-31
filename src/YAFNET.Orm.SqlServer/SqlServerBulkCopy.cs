// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
#if NET481
using System.Data;
#endif
using System.Data.Common;
using System.Data.SqlTypes;
#if NET481
using System.Globalization;
using System.Linq;
#endif
using System.Threading;
using System.Threading.Tasks;

namespace YAF.Orm.SqlServer;

/// <summary>
/// Inserts rows with SqlBulkCopy.
/// </summary>
internal static class SqlServerBulkCopy
{
    /// <summary>
    /// By default a bulk copy leaves out triggers and constraints, and a NULL becomes the default of the column. An INSERT does not.
    /// </summary>
    private const DriverBulkCopyOptions Options = DriverBulkCopyOptions.FireTriggers | DriverBulkCopyOptions.CheckConstraints | DriverBulkCopyOptions.KeepNulls;

    public static async ValueTask RunAsync(DbCommand command, BulkCopyRows rows, bool isAsync, CancellationToken token)
    {
        using var copy = new DriverBulkCopy((DriverConnection)command.Connection!, Options, (DriverTransaction?)command.Transaction);
        copy.DestinationTableName = rows.TableName;
        copy.BulkCopyTimeout = command.CommandTimeout;

        for (var i = 0; i < rows.ColumnNames.Count; i++)
        {
            copy.ColumnMappings.Add(i, rows.ColumnNames[i]);
        }

#if NET481
        var scales = await ReadScalesAsync(command, rows, isAsync, token).ConfigureAwait(false);
        rows.Convert = (i, value) => RoundNumber(RoundDate(value), scales[i]);
#else
        rows.Convert = (_, value) => RoundDate(value);
#endif

        if (isAsync)
        {
            await copy.WriteToServerAsync(rows, token).ConfigureAwait(false);
        }
        else
        {
#pragma warning disable S6966 // the synchronous branch
            copy.WriteToServer(rows);
#pragma warning restore S6966
        }
    }

    /// <summary>
    /// Rounds a date like a parameter with the type DATETIME. The column can have another type, for example DATETIME2. For a DATETIMEOFFSET the
    /// driver would take a date without a kind as a local one.
    /// </summary>
    private static object RoundDate(object value)
    {
        return value is DateTime date && date >= SqlServerDialect.FirstDate
            ? DateTime.SpecifyKind(new SqlDateTime(date).Value, DateTimeKind.Utc)
            : value;
    }

#if NET481

    /// <summary>
    /// Reads the number of decimal places of the columns. The driver of .NET Framework cuts off the others, an INSERT rounds.
    /// </summary>
    /// <returns>The number for each column, or null if it is no decimal.</returns>
    private static async ValueTask<int?[]> ReadScalesAsync(DbCommand command, BulkCopyRows rows, bool isAsync, CancellationToken token)
    {
        using var query = command.Connection!.CreateCommand();
        query.Transaction = command.Transaction;
        query.CommandTimeout = command.CommandTimeout;
#pragma warning disable S2077 // only quoted names
        query.CommandText = $"SELECT {rows.ColumnList} FROM {rows.TableName} WHERE 1 = 0";
#pragma warning restore S2077

#pragma warning disable S6966 // the synchronous branch
        using var reader = isAsync ? await query.ExecuteReaderAsync(token).ConfigureAwait(false) : query.ExecuteReader();
#pragma warning restore S6966

        return
        [
            .. reader.GetSchemaTable()!.Rows.Cast<DataRow>().Select((column, i) =>
                reader.GetDataTypeName(i) == "decimal" ? Convert.ToInt32(column["NumericScale"], CultureInfo.InvariantCulture) : (int?)null)
        ];
    }

    private static object RoundNumber(object value, int? scale)
    {
        if (scale is not { } places || places > 28)
        {
            return value;
        }

        return value switch
        {
            decimal number => decimal.Round(number, places, MidpointRounding.AwayFromZero),
            // a larger one has no decimal places, and maybe no decimal can hold it
            double number when Math.Abs(number) < 1e15 => decimal.Round((decimal)number, places, MidpointRounding.AwayFromZero),
            _ => value
        };
    }

#endif
}
