// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Data.Common;
using System.Globalization;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;

using Npgsql;
using NpgsqlTypes;

using YAF.Orm.Models;
using YAF.Orm.Schemas;

namespace YAF.Orm.PostgreSQL;

/// <summary>
/// The SQL of PostgreSQL.
/// </summary>
/// <param name="options">The options, or null for the defaults.</param>
public sealed class PostgreSqlDialect(DialectOptions? options = null) : Dialect(options)
{
    /// <inheritdoc />
    public override DatabaseKind Kind => DatabaseKind.PostgreSql;

    /// <inheritdoc />
    public override string ServerName => "PostgreSQL";

    /// <inheritdoc />
    public override int MaxParameters => 65535;

    /// <summary>
    /// Gets the number of parameters a statement should not exceed. More hardly make an INSERT faster.
    /// </summary>
    protected override int PreferredParameters => 1000;

    /// <summary>
    /// Gets a statement that fails if the transaction is aborted. After an error the server ignores all commands, and it answers a COMMIT with a
    /// rollback that the driver does not report.
    /// </summary>
    protected override string TransactionCheck => "SELECT 1";

    /// <inheritdoc />
    public override string UtcNow => "(CURRENT_TIMESTAMP AT TIME ZONE 'UTC')";

    /// <inheritdoc />
    protected override bool HasBooleanType => true;

    /// <inheritdoc />
    protected override SqlTextSyntax TextSyntax => SqlTextSyntax.DollarQuotes | SqlTextSyntax.NestedComments;

    /// <summary>
    /// Gets ILIKE: the other databases do not distinguish upper and lower case.
    /// </summary>
    protected override string LikeOperator => "ILIKE";

    /// <inheritdoc />
    protected override SchemaDialect CreateSchemaDialect()
    {
        return new PostgreSqlSchema(this);
    }

    /// <inheritdoc />
    protected override DbConnection CreateConnection(string connectionString)
    {
        return new NpgsqlConnection(connectionString);
    }

    /// <inheritdoc />
    protected override bool IsSupported(DbConnection connection)
    {
        return connection is NpgsqlConnection;
    }

#if NET481

    /// <summary>
    /// Runs an asynchronous command and stops it after its timeout. The driver can't do this on .NET Framework, where a network stream does
    /// not look at a token. A cancelled command is stopped by the driver.
    /// </summary>
    /// <typeparam name="T">The type of the result.</typeparam>
    /// <param name="command">The command.</param>
    /// <param name="run">The action that runs the command and reads its result.</param>
    /// <param name="token">The token that cancels the command.</param>
    /// <returns>The result.</returns>
    protected override ValueTask<T> RunAsync<T>(DbCommand command, Func<DbCommand, ValueTask<T>> run, CancellationToken token)
    {
        return RunWatchedAsync(command, run);
    }

#endif

    /// <inheritdoc />
    protected override string GetBulkCopyText(BulkCopyRows rows)
    {
        return $"COPY {rows.TableName} ({rows.ColumnList}) FROM STDIN (FORMAT BINARY)";
    }

    /// <inheritdoc />
    protected override async ValueTask BulkCopyAsync(DbCommand command, BulkCopyRows rows, bool isAsync, CancellationToken token)
    {
        using var query = command.Connection!.CreateCommand();
        query.Transaction = command.Transaction;
        query.CommandTimeout = command.CommandTimeout;

        var types = isAsync
            ? await this.RunAsync(query, current => PostgreSqlBulkCopy.ReadTypesAsync(current, rows, true, token), token).ConfigureAwait(false)
            : await PostgreSqlBulkCopy.ReadTypesAsync(query, rows, false, token).ConfigureAwait(false);

        await PostgreSqlBulkCopy.RunAsync((NpgsqlCommand)command, rows, types, isAsync, token).ConfigureAwait(false);
    }

    /// <summary>
    /// Sets the type of a parameter. The driver does not know it for NULL, and the one of a date depends on a switch of the driver.
    /// </summary>
    /// <param name="parameter">The new parameter.</param>
    /// <param name="value">The name, the value and the type.</param>
    protected override void SetParameter(DbParameter parameter, SqlParameterValue value)
    {
        base.SetParameter(parameter, value);

        var type = GetParameterType(value);

        if (type != typeof(object))
        {
            ((NpgsqlParameter)parameter).NpgsqlDbType = GetDatabaseType(type);
        }
    }

#if NET

    /// <summary>
    /// Gets the expression that reads a value. The driver reports the types DATE and TIME as DateOnly and TimeOnly, it can also read them as the
    /// types that .NET Framework has.
    /// </summary>
    /// <param name="row">The expression of the row.</param>
    /// <param name="ordinal">The expression of the position of the column.</param>
    /// <param name="fieldType">The type the driver reports for the column.</param>
    /// <param name="valueType">The wanted type.</param>
    /// <returns>The expression.</returns>
    protected override Expression ReadValue(Expression row, Expression ordinal, Type fieldType, Type valueType)
    {
        if (fieldType == typeof(DateOnly) && (valueType == typeof(DateTime) || valueType == typeof(DateTimeOffset)))
        {
            return base.ReadValue(row, ordinal, typeof(DateTime), valueType);
        }

        return base.ReadValue(row, ordinal, fieldType == typeof(TimeOnly) && valueType == typeof(TimeSpan) ? valueType : fieldType, valueType);
    }

#endif

    /// <inheritdoc />
    protected override SqlFragment ReturnIdentity(SqlFragment insert, string column)
    {
        return SqlFragment.Of(insert, " RETURNING ", column);
    }

    /// <summary>
    /// Gets the SQL for an operation with bits. XOR is #, the operator ^ is a power.
    /// </summary>
    /// <param name="operation">The operation.</param>
    /// <param name="left">The first number.</param>
    /// <param name="right">The second number.</param>
    /// <returns>The SQL.</returns>
    protected override SqlFragment CombineBits(BitwiseOperator operation, SqlFragment left, SqlFragment right)
    {
        return operation == BitwiseOperator.Xor
            ? SqlFragment.Of(left, " # ", right)
            : base.CombineBits(operation, left, right);
    }

    /// <summary>
    /// Gets the SQL of a date for a column. The server would read a date without a time zone as one in the time zone of the session, and all dates
    /// of this library are in UTC.
    /// </summary>
    /// <param name="date">The date.</param>
    /// <param name="source">The column the date comes from, or null for a value.</param>
    /// <param name="target">The column.</param>
    /// <returns>The SQL.</returns>
    protected override SqlFragment ConvertDate(SqlFragment date, ColumnModel? source, ColumnModel target)
    {
        return HasTimeZone(target) && (source == null || !HasTimeZone(source)) ? SqlFragment.Of("(", date, " AT TIME ZONE 'UTC')") : date;
    }

    /// <summary>
    /// Gets the SQL for the remainder. The operator % does not accept the type DOUBLE PRECISION.
    /// </summary>
    /// <param name="left">The dividend.</param>
    /// <param name="right">The divisor.</param>
    /// <param name="isDecimal">True for decimals, false for numbers of the type double or float.</param>
    /// <returns>The SQL.</returns>
    protected override SqlFragment ModuloFractions(SqlFragment left, SqlFragment right, bool isDecimal)
    {
        return isDecimal
            ? base.ModuloFractions(left, right, true)
            : SqlFragment.Of("CAST(CAST(", left, " AS NUMERIC) % CAST(", right, " AS NUMERIC) AS DOUBLE PRECISION)");
    }

    /// <summary>
    /// Gets the SQL for a sum. The one of a BIGINT is a NUMERIC, it would be divided with a fraction.
    /// </summary>
    /// <param name="sum">The sum.</param>
    /// <returns>The SQL.</returns>
    protected override SqlFragment ToLongSum(SqlFragment sum)
    {
        return this.WidenToLong(sum);
    }

    /// <inheritdoc />
    protected override SqlFragment WidenInteger(SqlFragment value, bool toDecimal)
    {
        return SqlFragment.Of("CAST(", value, toDecimal ? " AS NUMERIC)" : " AS DOUBLE PRECISION)");
    }

    /// <inheritdoc />
    protected override string FormatDateDiff(bool inDays, string from, string to)
    {
        return $"CAST(TRUNC(EXTRACT(EPOCH FROM ({to}) - ({from})) / {(inDays ? "86400" : "60")}) AS INTEGER)";
    }

    /// <summary>
    /// Converts a value for the driver. Npgsql writes a date with the kind UTC as a timestamp with time zone, the server would then
    /// compare it in the time zone of the session.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The value for the driver.</returns>
    protected override object ConvertValue(object value)
    {
        return value is DateTime date ? DateTime.SpecifyKind(date, DateTimeKind.Unspecified) : value;
    }

    /// <inheritdoc />
    protected override string FormatBoolean(bool value)
    {
        return value ? "TRUE" : "FALSE";
    }

    /// <summary>
    /// Writes a date. The driver stores the smallest and the largest one as infinity, unless its switch for this is set.
    /// </summary>
    /// <param name="value">The date in UTC.</param>
    /// <returns>The SQL.</returns>
    protected override string FormatDate(DateTime value)
    {
        if ((value == DateTime.MinValue || value == DateTime.MaxValue)
            && !(AppContext.TryGetSwitch("Npgsql.DisableDateTimeInfinityConversions", out var isDisabled) && isDisabled))
        {
            return value == DateTime.MinValue ? "TIMESTAMP '-infinity'" : "TIMESTAMP 'infinity'";
        }

        return "TIMESTAMP '" + value.ToString("yyyy-MM-dd HH:mm:ss.ffffff", CultureInfo.InvariantCulture) + "'";
    }

    /// <inheritdoc />
    protected override string FormatGuid(Guid value)
    {
        return $"UUID '{value:D}'";
    }

    /// <inheritdoc />
    protected override string FormatBytes(byte[] value)
    {
        return @"BYTEA '\x" + ToHex(value) + "'";
    }

    private static bool HasTimeZone(ColumnModel column)
    {
        return column.GetDeclaredType(DatabaseKind.PostgreSql) is { } type
               && (type.IndexOf("TIMESTAMPTZ", StringComparison.OrdinalIgnoreCase) >= 0 || type.IndexOf("WITH TIME ZONE", StringComparison.OrdinalIgnoreCase) >= 0);
    }

    private static NpgsqlDbType GetDatabaseType(Type type)
    {
        if (type == typeof(Guid))
        {
            return NpgsqlDbType.Uuid;
        }

        if (type == typeof(byte[]))
        {
            return NpgsqlDbType.Bytea;
        }

        return Type.GetTypeCode(type) switch
        {
            TypeCode.Int32 => NpgsqlDbType.Integer,
            TypeCode.Int64 => NpgsqlDbType.Bigint,
            TypeCode.Decimal => NpgsqlDbType.Numeric,
            TypeCode.Double => NpgsqlDbType.Double,
            TypeCode.Boolean => NpgsqlDbType.Boolean,
            TypeCode.String => NpgsqlDbType.Text,
            var code => code == TypeCode.DateTime ? NpgsqlDbType.Timestamp : throw new NotSupportedException($"A parameter with the type {type} is not known.")
        };
    }
}
