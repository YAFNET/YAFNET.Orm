// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Globalization;

namespace SlimRow.PostgreSQL;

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

    /// <inheritdoc />
    protected override string FormatDate(DateTime value)
    {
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
}
