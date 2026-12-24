// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System.Data;
using System.Threading;
using System.Threading.Tasks;

using YAF.Orm.Execution;

namespace YAF.Orm;

/// <summary>
/// The operations on a connection. It has to come from <see cref="Database.Open"/> or <see cref="Database.Wrap"/>, a connection without a
/// dialect throws an <see cref="System.InvalidOperationException"/>.
/// </summary>
/// <remarks>
/// NULL is read as the default value of the type. A number is converted if the database has another type; if it does not fit, an
/// <see cref="System.OverflowException"/> is thrown.
/// <para>
/// A condition follows the rules of C#: x.ID == id.Value throws the <see cref="System.InvalidOperationException"/> of .NET if id is null, no
/// command runs. With x.ID == id the condition is IS NULL then.
/// </para>
/// </remarks>
public static partial class ConnectionExtensions
{
    /// <summary>
    /// Gets the dialect of a connection.
    /// </summary>
    /// <param name="db">The connection.</param>
    /// <returns>The dialect.</returns>
    public static Dialect GetDialect(this IDbConnection db)
    {
        return CommandExecutor.GetConnection(db).Dialect;
    }

    /// <summary>
    /// Starts a query.
    /// </summary>
    /// <typeparam name="T">The class of the main table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="alias">The alias of the table, or null.</param>
    /// <returns>The query. It does not depend on the connection.</returns>
    public static Query<T> From<T>(this IDbConnection db, string? alias = null)
    {
        return db.GetDialect().From<T>(alias);
    }

    /// <summary>
    /// Starts a transaction, see <see cref="DatabaseConnection.BeginTransaction()"/>.
    /// </summary>
    /// <param name="db">The connection.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The transaction. All commands of the connection use it. It is rolled back if it is disposed without a commit.</returns>
    public static async Task<DatabaseTransaction> BeginTransactionAsync(this IDbConnection db, CancellationToken token = default)
    {
        return await CommandExecutor.GetConnection(db).BeginTransactionAsync(token).ConfigureAwait(false);
    }
}
