// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Data.Common;
using System.Globalization;
using System.Linq.Expressions;

using YAF.Orm.Schemas;

namespace YAF.Orm.Sqlite;

/// <summary>
/// The SQL of SQLite and its driver. Two packages have this class: one uses System.Data.SQLite, the other one Microsoft.Data.Sqlite. Both write
/// and read the same formats.
/// </summary>
/// <param name="options">The options, or null for the defaults.</param>
public sealed class SqliteDialect(DialectOptions? options = null) : Dialect(options)
{
    /// <inheritdoc />
    public override DatabaseKind Kind => DatabaseKind.Sqlite;

    /// <inheritdoc />
    public override string ServerName => "SQLite";

    /// <inheritdoc />
    public override int MaxParameters => 32766;

    /// <summary>
    /// Gets the SQL for the current time in the format of the stored dates: without zeros at the end of the fraction, and with a Z.
    /// </summary>
    public override string UtcNow => "(RTRIM(RTRIM(STRFTIME('%Y-%m-%d %H:%M:%f', 'now'), '0'), '.') || 'Z')";

    /// <summary>
    /// Gets the number of parameters a statement should not exceed. Each name is searched in the list of all names, so the time grows with
    /// the square of the number: 30000 parameters take seconds.
    /// </summary>
    protected override int PreferredParameters => 300;

    /// <summary>
    /// Gets false: the type belongs to each value, not to the column.
    /// </summary>
    protected override bool HasFixedColumnTypes => false;

    /// <inheritdoc />
    protected override SqlTextSyntax TextSyntax => SqlTextSyntax.BracketNames | SqlTextSyntax.BacktickNames;

    /// <inheritdoc />
    protected override SqlFragment? UnlimitedRows => "LIMIT -1";

    /// <inheritdoc />
    protected override SchemaDialect CreateSchemaDialect()
    {
        return new SqliteSchema(this);
    }

    /// <inheritdoc />
    protected override DbConnection CreateConnection(string connectionString)
    {
        return new DriverConnection(connectionString);
    }

    /// <inheritdoc />
    protected override bool IsSupported(DbConnection connection)
    {
        return connection is DriverConnection;
    }

    /// <summary>
    /// Gets the number itself. SQLite plans the statement a second time if a parameter of LIMIT gets its value, and it does not keep plans
    /// for later commands.
    /// </summary>
    /// <param name="count">The number of rows.</param>
    /// <returns>The SQL.</returns>
    protected override SqlFragment ToRowCount(int count)
    {
        return count.ToString(CultureInfo.InvariantCulture);
    }

    /// <inheritdoc />
    protected override Expression OpenRow(Expression reader)
    {
        return Expression.New(typeof(SqliteRow).GetConstructor([typeof(DbDataReader)])!, reader);
    }

    /// <inheritdoc />
    protected override Expression IsNullValue(Expression row, Expression ordinal)
    {
        return Call(nameof(SqliteRow.IsNull), row, ordinal);
    }

    /// <summary>
    /// Gets the expression that reads a value by the type it is stored with.
    /// </summary>
    /// <param name="row">The expression of the row.</param>
    /// <param name="ordinal">The expression of the position of the column.</param>
    /// <param name="fieldType">Not used, the type of a column is not reliable.</param>
    /// <param name="valueType">The wanted type.</param>
    /// <returns>The expression.</returns>
    protected override Expression ReadValue(Expression row, Expression ordinal, Type fieldType, Type valueType)
    {
        if (valueType == typeof(Guid))
        {
            return Call(nameof(SqliteRow.ReadGuid), row, ordinal);
        }

        if (valueType == typeof(byte[]))
        {
            return Call(nameof(SqliteRow.ReadBytes), row, ordinal);
        }

        if (valueType == typeof(DateTimeOffset))
        {
            return Call(nameof(SqliteRow.ReadDate), row, ordinal);
        }

        if (valueType == typeof(TimeSpan))
        {
            return Call(nameof(SqliteRow.ReadInteger), row, ordinal);
        }

        var method = Type.GetTypeCode(valueType) switch
        {
            TypeCode.Boolean => nameof(SqliteRow.ReadBoolean),
            TypeCode.DateTime => nameof(SqliteRow.ReadDate),
            TypeCode.Decimal => nameof(SqliteRow.ReadDecimal),
            TypeCode.Double or TypeCode.Single => nameof(SqliteRow.ReadReal),
            TypeCode.String or TypeCode.Char => nameof(SqliteRow.ReadText),
            TypeCode.Object => nameof(SqliteRow.ReadObject),
            _ => nameof(SqliteRow.ReadInteger)
        };

        return Call(method, row, ordinal);
    }

    /// <inheritdoc />
    protected override Expression IsText(Expression row, Expression ordinal, Type fieldType)
    {
        return Expression.Property(row, nameof(SqliteRow.IsText));
    }

    /// <inheritdoc />
    protected override SqlFragment ReturnIdentity(SqlFragment insert, string column)
    {
        return SqlFragment.Of(insert, "; SELECT LAST_INSERT_ROWID()");
    }

    /// <inheritdoc />
    protected override SqlFragment JoinTexts(SqlFragment text, string separator)
    {
        return SqlFragment.Of("GROUP_CONCAT(", text, ", ", SqlFragment.Parameter(separator), ")");
    }

    /// <summary>
    /// Gets the SQL for a part of a text. SUBSTRING exists since SQLite 3.34 only.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="start">The first character, 1 is the first of the text.</param>
    /// <param name="length">The number of characters, or null for the rest of the text.</param>
    /// <returns>The SQL.</returns>
    protected override SqlFragment Substring(SqlFragment text, SqlFragment start, SqlFragment? length)
    {
        return length == null
            ? SqlFragment.Of("SUBSTR(", text, ", ", start, ")")
            : SqlFragment.Of("SUBSTR(", text, ", ", start, ", ", length, ")");
    }

    /// <summary>
    /// Gets a date without the Z. The Z comes after the point and the digits of a fraction, so 10:00:00Z would be later than 10:00:00.5Z.
    /// </summary>
    /// <param name="date">The date.</param>
    /// <returns>The SQL.</returns>
    protected override SqlFragment ToSortableDate(SqlFragment date)
    {
        return this.DateStyle == DateStyle.Utc ? SqlFragment.Of("RTRIM(", date, ", 'Z')") : date;
    }

    /// <inheritdoc />
    protected override SqlFragment FromSortableDate(SqlFragment sortableDate)
    {
        return this.DateStyle == DateStyle.Utc ? SqlFragment.Of(sortableDate, " || 'Z'") : sortableDate;
    }

    /// <summary>
    /// Gets a condition for the whole second of the value. A date starts with it, and the character [ comes after the point and the Z.
    /// </summary>
    /// <param name="column">The column.</param>
    /// <param name="value">The value.</param>
    /// <param name="isBefore">True for the dates before the value, false for the ones after it.</param>
    /// <returns>The SQL.</returns>
    protected override SqlFragment? LimitDates(SqlFragment column, SqlFragment value, bool isBefore)
    {
        if (this.DateStyle != DateStyle.Utc)
        {
            return null;
        }

        return isBefore
            ? SqlFragment.Of(column, " < SUBSTR(", value, ", 1, 19) || '['")
            : SqlFragment.Of(column, " >= SUBSTR(", value, ", 1, 19)");
    }

    /// <summary>
    /// Changes the letters a to z only, like LOWER and UPPER of SQLite.
    /// </summary>
    /// <param name="text">The value.</param>
    /// <param name="toUpper">True for upper case, false for lower case.</param>
    /// <returns>The changed value.</returns>
    protected override string ChangeCase(string text, bool toUpper)
    {
        var result = text.ToCharArray();

        for (var i = 0; i < result.Length; i++)
        {
            if (toUpper ? result[i] is >= 'a' and <= 'z' : result[i] is >= 'A' and <= 'Z')
            {
                result[i] = (char)(result[i] ^ 32);
            }
        }

        return new string(result);
    }

    /// <summary>
    /// Gets the SQL for an operation with bits. SQLite has no operator for XOR.
    /// </summary>
    /// <param name="operation">The operation.</param>
    /// <param name="left">The first number.</param>
    /// <param name="right">The second number.</param>
    /// <returns>The SQL.</returns>
    protected override SqlFragment CombineBits(BitwiseOperator operation, SqlFragment left, SqlFragment right)
    {
        return operation == BitwiseOperator.Xor
            ? SqlFragment.Of("(", left, " | ", right, ") - (", left, " & ", right, ")")
            : base.CombineBits(operation, left, right);
    }

    /// <summary>
    /// Gets the SQL for the division. SQLite stores a decimal without a fraction as an integer, and the quotient of two integers has no fraction.
    /// </summary>
    /// <param name="left">The dividend.</param>
    /// <param name="right">The divisor.</param>
    /// <returns>The SQL.</returns>
    protected override SqlFragment DivideFractions(SqlFragment left, SqlFragment right)
    {
        return SqlFragment.Of("CAST(", left, " AS REAL) / ", right);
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
    /// Gets the SQL for the remainder. The operator % cuts off the fractions first. A decimal is stored as a REAL, so it is rounded to the
    /// digits a decimal has in the other databases: 0.3 / 0.1 is a little less than 3.
    /// </summary>
    /// <param name="left">The dividend.</param>
    /// <param name="right">The divisor.</param>
    /// <param name="isDecimal">True for decimals, false for numbers of the type double or float.</param>
    /// <returns>The SQL.</returns>
    protected override SqlFragment ModuloFractions(SqlFragment left, SqlFragment right, bool isDecimal)
    {
        return isDecimal
            ? SqlFragment.Of("ROUND(", left, " - ", right, " * CAST(ROUND(CAST(", left, " AS REAL) / ", right, ", 12) AS INTEGER), 10)")
            : SqlFragment.Of("(", left, " - ", right, " * CAST(CAST(", left, " AS REAL) / ", right, " AS INTEGER))");
    }

    /// <inheritdoc />
    protected override SqlFragment WidenInteger(SqlFragment value, bool toDecimal)
    {
        return SqlFragment.Of("CAST(", value, " AS REAL)");
    }

    /// <summary>
    /// Gets the difference. The days of JULIANDAY are exact to a millisecond only, so they are rounded to one first.
    /// </summary>
    /// <param name="inDays">True for days, false for minutes.</param>
    /// <param name="from">The SQL of the first time.</param>
    /// <param name="to">The SQL of the second time.</param>
    /// <returns>The SQL.</returns>
    protected override string FormatDateDiff(bool inDays, string from, string to)
    {
        return $"(CAST(ROUND((JULIANDAY({to}) - JULIANDAY({from})) * 86400000) AS INTEGER) / {(inDays ? "86400000" : "60000")})";
    }

    /// <summary>
    /// Converts a value for the driver, so that every driver stores the same: dates as text, a GUID as 16 bytes, a bool as 0 or 1 and
    /// a decimal as a number.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The value for the driver.</returns>
    protected override object ConvertValue(object value)
    {
        return value switch
        {
            DateTime date => SqliteDate.Format(date, this.DateStyle),
            Guid guid => guid.ToByteArray(),
            bool flag => flag ? 1 : 0,
            decimal number => (double)number,
            _ => value
        };
    }

    /// <inheritdoc />
    protected override string FormatDate(DateTime value)
    {
        return "'" + SqliteDate.Format(value, this.DateStyle) + "'";
    }

    /// <inheritdoc />
    protected override string FormatGuid(Guid value)
    {
        return this.FormatBytes(value.ToByteArray());
    }

    private static MethodCallExpression Call(string method, Expression row, Expression ordinal)
    {
        return Expression.Call(row, method, null, ordinal);
    }
}
