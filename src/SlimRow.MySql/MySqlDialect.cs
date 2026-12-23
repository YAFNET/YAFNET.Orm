// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Data.Common;
using System.Globalization;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;

using MySql.Data.MySqlClient;
using MySql.Data.Types;

using SlimRow.Schemas;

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

    /// <summary>
    /// Gets the number of parameters a statement should not exceed. More do not make an INSERT faster, but the server rejects a command that is
    /// larger than max_allowed_packet.
    /// </summary>
    protected override int PreferredParameters => 1000;

    /// <inheritdoc />
    public override string UtcNow => "UTC_TIMESTAMP()";

    /// <summary>
    /// Gets a value indicating whether a parameter can be NULL. The driver writes the user variable @NULL for it, which has the collation of the
    /// connection: the server rejects a comparison with a column of another collation.
    /// </summary>
    protected override bool AllowsNullParameters => false;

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
    protected override SchemaDialect CreateSchemaDialect()
    {
        return new MySqlSchema(this);
    }

    /// <inheritdoc />
    protected override DbConnection CreateConnection(string connectionString)
    {
        return new MySqlConnection(connectionString);
    }

    /// <inheritdoc />
    protected override bool IsSupported(DbConnection connection)
    {
        return connection is MySqlConnection;
    }

    /// <summary>
    /// Checks if the driver reports the rows an UPDATE found. It is the default, the option UseAffectedRows of the connection string changes it.
    /// </summary>
    /// <param name="connection">The connection of the driver.</param>
    /// <returns>True for the rows that were found.</returns>
    protected override bool ReportsFoundRows(DbConnection connection)
    {
        return !new MySqlConnectionStringBuilder(connection.ConnectionString).UseAffectedRows;
    }

    /// <summary>
    /// Runs an asynchronous command and stops it if it is cancelled or takes too long. The driver does not do this: a token has no effect
    /// on a command that runs, and a command never comes back after its timeout.
    /// </summary>
    /// <typeparam name="T">The type of the result.</typeparam>
    /// <param name="command">The command.</param>
    /// <param name="run">The action that runs the command and reads its result.</param>
    /// <param name="token">The token that cancels the command.</param>
    /// <returns>The result.</returns>
    protected override ValueTask<T> RunAsync<T>(DbCommand command, Func<DbCommand, ValueTask<T>> run, CancellationToken token)
    {
        return RunWatchedAsync(command, run, token);
    }

    /// <summary>
    /// Gets the expression that reads a value. The driver reports TINYINT(1) as bool, but it can have other numbers than 1; CHAR(36) as Guid,
    /// but it can have other texts; and with the option AllowZeroDateTime a type of its own for dates.
    /// </summary>
    /// <param name="reader">The expression of the reader.</param>
    /// <param name="ordinal">The expression of the position of the column.</param>
    /// <param name="fieldType">The type the driver reports for the column.</param>
    /// <param name="valueType">The wanted type.</param>
    /// <returns>The expression.</returns>
    protected override Expression ReadValue(Expression reader, Expression ordinal, Type fieldType, Type valueType)
    {
        if (fieldType == typeof(bool) && valueType != typeof(bool) && valueType != typeof(object))
        {
            // the other methods of the driver change the number to 1; this one throws if it is negative
            return base.ReadValue(reader, ordinal, typeof(byte), valueType);
        }

        if (fieldType == typeof(Guid) && valueType != typeof(Guid))
        {
            var value = base.ReadValue(reader, ordinal, typeof(object), valueType);

            return valueType == typeof(string) ? Expression.Call(value, nameof(this.ToString), null) : value;
        }

        return base.ReadValue(reader, ordinal, fieldType == typeof(MySqlDateTime) ? typeof(DateTime) : fieldType, valueType);
    }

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
