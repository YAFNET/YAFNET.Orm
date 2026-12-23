// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Globalization;

namespace SlimRow.MySql;

/// <summary>
/// The SQL of MySQL and MariaDB.
/// </summary>
/// <param name="options">The options, or null for the defaults.</param>
public sealed class MySqlDialect(DialectOptions? options = null) : Dialect(options)
{
    /// <inheritdoc />
    public override DatabaseKind Kind => DatabaseKind.MySql;

    /// <inheritdoc />
    public override string ServerName => "MySQL";

    /// <inheritdoc />
    public override int MaxParameters => 65535;

    /// <inheritdoc />
    public override string UtcNow => "UTC_TIMESTAMP()";

    /// <inheritdoc />
    protected override bool AllowsLimitInList => false;

    /// <inheritdoc />
    protected override string EmptyInsertValues => "() VALUES ()";

    /// <inheritdoc />
    protected override SqlTextSyntax TextSyntax =>
        SqlTextSyntax.BackslashEscapes | SqlTextSyntax.BacktickNames | SqlTextSyntax.HashComments;

    /// <inheritdoc />
    protected override char OpeningQuote => '`';

    /// <inheritdoc />
    protected override char ClosingQuote => '`';

    /// <summary>
    /// Gets the limit the documentation of MySQL recommends for all rows after an offset.
    /// </summary>
    protected override SqlFragment? UnlimitedRows => "LIMIT 18446744073709551615";

    /// <inheritdoc />
    protected override SqlFragment ReturnIdentity(SqlFragment insert, string column)
    {
        return SqlFragment.Of(insert, "; SELECT LAST_INSERT_ID()");
    }

    /// <summary>
    /// Gets the SQL for two texts. The operator || is a logical OR in MySQL.
    /// </summary>
    /// <param name="left">The first text.</param>
    /// <param name="right">The second text.</param>
    /// <returns>The SQL.</returns>
    protected override SqlFragment Concat(SqlFragment left, SqlFragment right)
    {
        return SqlFragment.Of("CONCAT(", left, ", ", right, ")");
    }

    /// <summary>
    /// Gets the SQL for the length. LENGTH would count bytes.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The SQL.</returns>
    protected override SqlFragment Length(SqlFragment text)
    {
        return SqlFragment.Of("CHAR_LENGTH(", text, ")");
    }

    /// <summary>
    /// Gets the SQL for a division of integers. The operator / always gives a fraction.
    /// </summary>
    /// <param name="left">The dividend.</param>
    /// <param name="right">The divisor.</param>
    /// <returns>The SQL.</returns>
    protected override SqlFragment DivideIntegers(SqlFragment left, SqlFragment right)
    {
        return SqlFragment.Of(left, " DIV ", right);
    }

    /// <summary>
    /// Gets the SQL for an operation with bits. The result is unsigned in MySQL, a negative number would be a very large one.
    /// </summary>
    /// <param name="operation">The operation.</param>
    /// <param name="left">The first number.</param>
    /// <param name="right">The second number.</param>
    /// <returns>The SQL.</returns>
    protected override SqlFragment CombineBits(BitwiseOperator operation, SqlFragment left, SqlFragment right)
    {
        return SqlFragment.Of("CAST(", base.CombineBits(operation, left, right), " AS SIGNED)");
    }

    /// <inheritdoc />
    protected override SqlFragment InvertBits(SqlFragment value)
    {
        return SqlFragment.Of("CAST(", base.InvertBits(value), " AS SIGNED)");
    }

    /// <summary>
    /// Gets the SQL that makes an integer a number with a fraction. MySQL can cast to DOUBLE since 8.0.17 only.
    /// </summary>
    /// <param name="value">The integer.</param>
    /// <param name="toDecimal">True for a decimal, false for a double.</param>
    /// <returns>The SQL.</returns>
    protected override SqlFragment WidenInteger(SqlFragment value, bool toDecimal)
    {
        return toDecimal
            ? SqlFragment.Of("CAST(", value, " AS DECIMAL(38, 10))")
            : SqlFragment.Of("(", value, " + 0E0)");
    }

    /// <inheritdoc />
    protected override string FormatDateDiff(bool inDays, string from, string to)
    {
        return $"TIMESTAMPDIFF({(inDays ? "DAY" : "MINUTE")}, {from}, {to})";
    }

    /// <summary>
    /// Converts a value for the driver. The type datetime has no fraction of a second: MySQL rounds it, MariaDB cuts it off. Without
    /// the fraction both store the same, and a stored date is found again. A GUID is text.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The value for the driver.</returns>
    protected override object ConvertValue(object value)
    {
        return value switch
        {
            DateTime date => date.AddTicks(-(date.Ticks % TimeSpan.TicksPerSecond)),
            Guid guid => guid.ToString("D"),
            _ => value
        };
    }

    /// <summary>
    /// Writes a text. Backslashes are doubled; a quote is never written as \', this is not valid with NO_BACKSLASH_ESCAPES.
    /// </summary>
    /// <param name="value">The text.</param>
    /// <returns>The SQL.</returns>
    protected override string FormatText(string value)
    {
        return base.FormatText(value).Replace(@"\", @"\\");
    }

    /// <inheritdoc />
    protected override string FormatDate(DateTime value)
    {
        return "TIMESTAMP '" + value.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + "'";
    }

    /// <inheritdoc />
    protected override string FormatGuid(Guid value)
    {
        return $"'{value:D}'";
    }
}
