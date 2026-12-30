// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Data.Common;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using MySqlConnector;

namespace YAF.Orm.MySql;

/// <summary>
/// Inserts rows with MySqlBulkCopy, which uses LOAD DATA LOCAL INFILE.
/// </summary>
internal static class MySqlRowCopy
{
    /// <summary>
    /// The errors for local_infile=OFF: the one of MySQL 8, the one of MariaDB, and the one of older servers.
    /// </summary>
    private static readonly int[] Disabled = [3948, 4166, 1148];

    public static async ValueTask RunAsync(DbCommand command, BulkCopyRows rows, bool isAsync, CancellationToken token)
    {
        var connection = (MySqlConnection)command.Connection!;

        if (!new MySqlConnectionStringBuilder(connection.ConnectionString).AllowLoadLocalInfile)
        {
            throw NotAllowed(null);
        }

        var copy = new MySqlBulkCopy(connection, (MySqlTransaction?)command.Transaction)
        {
            DestinationTableName = rows.TableName,
            BulkCopyTimeout = command.CommandTimeout
        };

        for (var i = 0; i < rows.ColumnNames.Count; i++)
        {
            copy.ColumnMappings.Add(new MySqlBulkCopyColumnMapping(i, rows.ColumnNames[i]));
        }

        // an exception while the driver sends the rows would break the connection
        rows.EndsAfterError = true;

        try
        {
#pragma warning disable S6966 // the synchronous branch
            var result = isAsync ? await copy.WriteToServerAsync(rows, token).ConfigureAwait(false) : copy.WriteToServer(rows);
#pragma warning restore S6966

            rows.ThrowError();
            EnsureComplete(result);
        }
        catch (MySqlException exception) when (Disabled.Contains(exception.Number))
        {
            throw NotAllowed(exception);
        }
    }

    /// <summary>
    /// The server changes a value that does not fit and only warns, for an INSERT this is an error. A note is no problem, for example for a decimal
    /// that was rounded.
    /// </summary>
    private static void EnsureComplete(MySqlBulkCopyResult result)
    {
        if (result.Warnings.FirstOrDefault(warning => !string.Equals(warning.Level, "Note", StringComparison.OrdinalIgnoreCase)) is { } problem)
        {
            throw new InvalidOperationException($"The bulk copy would have changed or left out values: {problem.Message}");
        }
    }

    private static NotSupportedException NotAllowed(Exception? exception)
    {
        return new NotSupportedException(
            "MySQL does not allow BulkCopy. It needs AllowLoadLocalInfile=true in the connection string and local_infile=ON on the server. BulkInsert works without them.",
            exception);
    }
}
