// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Data.SqlTypes;
using System.Globalization;
using System.Text.RegularExpressions;

namespace SlimRow.SqlServer;

/// <summary>
/// The SQL of Microsoft SQL Server 2012 and later.
/// </summary>
/// <param name="options">The options, or null for the defaults.</param>
public sealed class SqlServerDialect(DialectOptions? options = null) : Dialect(options)
{
    private static readonly Regex LineContinuation = new(@"\\(\r\n|\n|\r)", RegexOptions.CultureInvariant);

    /// <inheritdoc />
    public override DatabaseKind Kind => DatabaseKind.SqlServer;

    /// <inheritdoc />
    public override string ServerName => "Microsoft SQL Server";

    /// <summary>
    /// Gets the largest number of parameters. The server allows 2100, two of them are the text and the list of the parameters.
    /// </summary>
    public override int MaxParameters => 2098;

    /// <inheritdoc />
    public override string UtcNow => "GETUTCDATE()";

    /// <inheritdoc />
    protected override int MaxInsertRows => 1000;

    /// <inheritdoc />
    protected override bool AllowsOrderInSubquery => false;

    /// <inheritdoc />
    protected override SqlTextSyntax TextSyntax => SqlTextSyntax.BracketNames | SqlTextSyntax.NestedComments;

    /// <inheritdoc />
    protected override string LikeWildcards => "%_[";

    /// <inheritdoc />
    protected override char OpeningQuote => '[';

    /// <inheritdoc />
    protected override char ClosingQuote => ']';

    /// <inheritdoc />
    public override string FlagCondition(string flags)
    {
        return $"CAST(({flags}) AS BIT)";
    }

    /// <summary>
    /// Gets TOP or OFFSET and FETCH. TOP belongs to one SELECT only, and FETCH does not accept 0 rows.
    /// </summary>
    /// <param name="skip">The number of rows to skip.</param>
    /// <param name="take">The largest number of rows, or null for all.</param>
    /// <param name="isUnion">True if the rows come from several SELECT.</param>
    /// <returns>The parts.</returns>
    protected override PagingClauses GetPaging(int skip, int? take, bool isUnion)
    {
        if (take == 0 && isUnion)
        {
            return new PagingClauses(null, $"OFFSET {long.MaxValue.ToString(CultureInfo.InvariantCulture)} ROWS", true);
        }

        if (take != null && !isUnion && (skip == 0 || take == 0))
        {
            return new PagingClauses(SqlFragment.Of("TOP (", SqlFragment.Parameter(take.Value), ")"), null);
        }

        var offset = SqlFragment.Of("OFFSET ", SqlFragment.Parameter(skip), " ROWS");

        return new PagingClauses(
            null,
            take == null ? offset : SqlFragment.Of(offset, " FETCH NEXT ", SqlFragment.Parameter(take.Value), " ROWS ONLY"),
            true);
    }

    /// <inheritdoc />
    protected override SqlFragment ReturnIdentity(SqlFragment insert, string column)
    {
        return SqlFragment.Of(insert, "; SELECT CAST(SCOPE_IDENTITY() AS BIGINT)");
    }

    /// <inheritdoc />
    protected override SqlFragment Concat(SqlFragment left, SqlFragment right)
    {
        return SqlFragment.Of(left, " + ", right);
    }

    /// <inheritdoc />
    protected override SqlFragment Substring(SqlFragment text, SqlFragment start, SqlFragment? length)
    {
        return base.Substring(text, start, length ?? int.MaxValue.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// Gets the SQL for TRIM, which exists since SQL Server 2017 only.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The SQL.</returns>
    protected override SqlFragment Trim(SqlFragment text)
    {
        return SqlFragment.Of("LTRIM(RTRIM(", text, "))");
    }

    /// <summary>
    /// Gets the SQL for the length. LEN does not count spaces at the end, so another character is put behind them.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The SQL.</returns>
    protected override SqlFragment Length(SqlFragment text)
    {
        return SqlFragment.Of("(LEN(CAST(", text, " AS NVARCHAR(MAX)) + N'.') - 1)");
    }

    /// <inheritdoc />
    protected override SqlFragment WidenInteger(SqlFragment value, bool toDecimal)
    {
        return SqlFragment.Of("CAST(", value, toDecimal ? " AS DECIMAL(38, 10))" : " AS FLOAT)");
    }

    /// <summary>
    /// Gets the difference. DATEDIFF counts how often a new minute or day starts, a part that is not complete is taken off again.
    /// </summary>
    /// <param name="inDays">True for days, false for minutes.</param>
    /// <param name="from">The SQL of the first time.</param>
    /// <param name="to">The SQL of the second time.</param>
    /// <returns>The SQL.</returns>
    protected override string FormatDateDiff(bool inDays, string from, string to)
    {
        var part = inDays ? "DAY" : "MINUTE";
        var difference = $"DATEDIFF({part}, {from}, {to})";
        var reached = $"DATEADD({part}, {difference}, {from})";

        return $"({difference} + CASE WHEN {from} <= {to} AND {reached} > {to} THEN -1 WHEN {from} > {to} AND {reached} < {to} THEN 1 ELSE 0 END)";
    }

    /// <summary>
    /// Writes a text. A backslash in front of a line break continues the literal in the next line, the server removes both. So they are written
    /// twice: the first line break is removed together with the second backslash. If the line break is a single CR, only the backslash is
    /// removed.
    /// </summary>
    /// <param name="value">The text.</param>
    /// <returns>The SQL.</returns>
    protected override string FormatText(string value)
    {
        var text = LineContinuation.Replace(
            base.FormatText(value),
            match => @"\\" + (match.Value == "\\\r" ? "\r" : match.Value.Substring(1) + match.Value.Substring(1)));

        return "N" + text;
    }

    /// <summary>
    /// Writes a date. It is rounded to the ticks of the type datetime like the driver does it with a parameter; the server would get another
    /// tick if the digits behind the milliseconds were cut off before. The format with the T is read the same way with every language of the
    /// login.
    /// </summary>
    /// <param name="value">The date in UTC.</param>
    /// <returns>The SQL.</returns>
    protected override string FormatDate(DateTime value)
    {
        return "CAST('" + new SqlDateTime(value).Value.ToString("yyyy-MM-dd'T'HH:mm:ss.fff", CultureInfo.InvariantCulture) + "' AS DATETIME)";
    }

    /// <inheritdoc />
    protected override string FormatGuid(Guid value)
    {
        return $"CAST('{value:D}' AS UNIQUEIDENTIFIER)";
    }

    /// <inheritdoc />
    protected override string FormatBytes(byte[] value)
    {
        return "0x" + ToHex(value);
    }
}