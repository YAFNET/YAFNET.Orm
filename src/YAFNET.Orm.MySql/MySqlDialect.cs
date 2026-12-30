// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Data.Common;
using System.Globalization;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;

using MySqlConnector;

using YAF.Orm.Schemas;

namespace YAF.Orm.MySql;

/// <summary>
/// The SQL of MySQL and MariaDB.
/// </summary>
/// <remarks>
/// The type datetime has no fraction of a second. It is cut off from every date, also from one that is only compared: a saved date and the same date in a
/// condition are equal. So a condition "before now" has to use &lt;=, with &lt; it does not find a row of the current second.
/// </remarks>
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
    /// Gets the number of parameters a statement should not exceed. More make an INSERT only a little faster, but the server rejects a command that
    /// is larger than max_allowed_packet.
    /// </summary>
    protected override int PreferredParameters => 1000;

    /// <inheritdoc />
    public override string UtcNow => "UTC_TIMESTAMP()";

    /// <inheritdoc />
    protected override bool AllowsLimitInList => false;

    /// <inheritdoc />
    protected override bool HasFullJoin => false;

    /// <inheritdoc />
    protected override bool DeletesByAlias => true;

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
    /// Checks if the server has rolled back the transaction: after a deadlock, and in MariaDB also if another transaction has changed a row since it
    /// was read. MySQL never has the second error for InnoDB.
    /// </summary>
    /// <param name="exception">The error of a command.</param>
    /// <returns>True if the transaction does not exist any more.</returns>
    protected override bool EndsTransaction(Exception exception)
    {
        return exception is MySqlException { ErrorCode: MySqlErrorCode.LockDeadlock or MySqlErrorCode.CheckRead };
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
    /// Gets the expression that reads a value. The driver reports TINYINT(1) as bool, it can also be read as a number or a text: 1 for
    /// every number but 0, the other ones are only known with the option TreatTinyAsBoolean=False. A date is in UTC, whatever kind the
    /// option DateTimeKind gives it; with the option AllowZeroDateTime it has a type of its own.
    /// </summary>
    /// <param name="row">The expression of the row.</param>
    /// <param name="ordinal">The expression of the position of the column.</param>
    /// <param name="fieldType">The type the driver reports for the column.</param>
    /// <param name="valueType">The wanted type.</param>
    /// <returns>The expression.</returns>
    protected override Expression ReadValue(Expression row, Expression ordinal, Type fieldType, Type valueType)
    {
        if (fieldType == typeof(bool) && valueType != typeof(bool) && valueType != typeof(object))
        {
            return base.ReadValue(row, ordinal, typeof(byte), valueType);
        }

        return fieldType == typeof(DateTime) || fieldType == typeof(MySqlDateTime)
            ? Expression.Call(
                typeof(DateTime),
                nameof(DateTime.SpecifyKind),
                null,
                Expression.Call(row, nameof(DbDataReader.GetDateTime), null, ordinal),
                Expression.Constant(DateTimeKind.Utc))
            : base.ReadValue(row, ordinal, fieldType, valueType);
    }

    /// <inheritdoc />
    protected override string GetBulkCopyText(BulkCopyRows rows)
    {
        return $"LOAD DATA LOCAL INFILE 'rows' INTO TABLE {rows.TableName} ({rows.ColumnList})";
    }

    /// <inheritdoc />
    protected override ValueTask BulkCopyAsync(DbCommand command, BulkCopyRows rows, bool isAsync, CancellationToken token)
    {
        return MySqlRowCopy.RunAsync(command, rows, isAsync, token);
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
    /// Gets the SQL with GROUP_CONCAT. The separator has to be a literal.
    /// </summary>
    /// <param name="text">The text of a row.</param>
    /// <param name="separator">The text between two of them.</param>
    /// <returns>The SQL.</returns>
    protected override SqlFragment JoinTexts(SqlFragment text, string separator)
    {
        return SqlFragment.Of("GROUP_CONCAT(", text, " SEPARATOR ", this.QuoteValue(separator), ")");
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
    /// Gets the integer itself, the database always calculates with 64 bits.
    /// </summary>
    /// <param name="value">The integer.</param>
    /// <returns>The same SQL.</returns>
    protected override SqlFragment WidenToLong(SqlFragment value)
    {
        return value;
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
    /// the fraction both store the same, and a stored date is found again. This is also done for a date that is only compared. It has no kind, because the driver rejects the ones that do not fit
    /// to the option DateTimeKind. A GUID is text.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The value for the driver.</returns>
    protected override object ConvertValue(object value)
    {
        return value switch
        {
            DateTime date => new DateTime(date.Ticks - (date.Ticks % TimeSpan.TicksPerSecond), DateTimeKind.Unspecified),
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
