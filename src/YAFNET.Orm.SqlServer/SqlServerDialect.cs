// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Data.SqlTypes;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

using YAF.Orm.Schemas;

namespace YAF.Orm.SqlServer;

/// <summary>
/// The SQL of Microsoft SQL Server 2012 and later.
/// </summary>
/// <param name="options">The options, or null for the defaults.</param>
public sealed class SqlServerDialect(DialectOptions? options = null) : Dialect(options)
{
    /// <summary>
    /// The first date of the type DATETIME.
    /// </summary>
    internal static readonly DateTime FirstDate = SqlDateTime.MinValue.Value;

    private static readonly Regex LineContinuation = new(@"\\(\r\n|\n|\r)", RegexOptions.CultureInvariant);

    private static readonly NumberListForm ManyNumbers = new("SELECT [number] FROM (VALUES (", "), (", ")) AS [numbers] ([number])");

    /// <summary>
    /// Gets the oldest version the SQL has to work with, SQL Server 2012 by default. A later one means: the server and the compatibility level of
    /// the database are at least this. A database keeps its old level when the server is upgraded. The library does not check it.
    /// </summary>
    /// <remarks>
    /// Since 2016 a long list of integers is one parameter, since 2017 there is Sql.Join.
    /// </remarks>
    public SqlServerVersion Version { get; init; } = SqlServerVersion.Sql2012;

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
    protected override bool DeletesByAlias => true;

    /// <inheritdoc />
    protected override int MaxInsertRows => 1000;

    /// <summary>
    /// Gets the number of parameters a statement should not exceed. The time per row of an INSERT is the shortest with 300 to 500, with 2000 it
    /// is twice as long.
    /// </summary>
    protected override int PreferredParameters => 500;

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
            return new PagingClauses(SqlFragment.Of("TOP (", this.ToRowCount(take.Value), ")"), null);
        }

        var offset = SqlFragment.Of("OFFSET ", this.ToRowCount(skip), " ROWS");

        return new PagingClauses(
            null,
            take == null ? offset : SqlFragment.Of(offset, " FETCH NEXT ", this.ToRowCount(take.Value), " ROWS ONLY"),
            true);
    }

    /// <summary>
    /// Gets the form of an IN list with numbers. A plain list is a chain of conditions: it fails with some ten thousand numbers and needs
    /// seconds before. A derived table has no limit.
    /// </summary>
    /// <param name="count">The number of integers.</param>
    /// <returns>The form.</returns>
    protected override NumberListForm GetNumberList(int count)
    {
        return count <= 1000 ? base.GetNumberList(count) : ManyNumbers;
    }

    /// <summary>
    /// Gets the number of integers from which on a list is a query. With fewer the server is not faster, and with parameters it knows the length
    /// of the list for the plan.
    /// </summary>
    protected override int MinNumberQueryLength => this.Version >= SqlServerVersion.Sql2016 ? 100 : base.MinNumberQueryLength;

    /// <summary>
    /// Gets the query with OPENJSON, all lists have the same text. The numbers are INT if possible: an index of an INT column might not be used
    /// for BIGINT. Without the condition the server expects a NULL in the list, and a NOT IN needs seconds.
    /// </summary>
    /// <param name="numbers">The integers.</param>
    /// <returns>The SQL.</returns>
    protected override SqlFragment GetNumberQuery(IReadOnlyList<long> numbers)
    {
        var type = numbers.All(number => number is >= int.MinValue and <= int.MaxValue) ? "INT" : "BIGINT";
        var json = "[" + string.Join(",", numbers.Select(number => number.ToString(CultureInfo.InvariantCulture))) + "]";

        return SqlFragment.Of(
            "SELECT [value] FROM OPENJSON(",
            SqlFragment.Parameter(json),
            $") WITH ([value] {type} '$') WHERE [value] IS NOT NULL");
    }

    /// <inheritdoc />
    protected override string GetBulkCopyText(BulkCopyRows rows)
    {
        return $"INSERT BULK {rows.TableName} ({rows.ColumnList})";
    }

    /// <inheritdoc />
    protected override async ValueTask BulkCopyAsync(DbCommand command, BulkCopyRows rows, bool isAsync, CancellationToken token)
    {
        try
        {
            await SqlServerBulkCopy.RunAsync(command, rows, isAsync, token).ConfigureAwait(false);
        }
        catch (DriverException exception) when (IsCancellation(exception, token))
        {
            throw new OperationCanceledException("The bulk copy was cancelled.", exception, token);
        }
    }

    /// <inheritdoc />
    protected override SchemaDialect CreateSchemaDialect()
    {
        return new SqlServerSchema(this);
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
    /// Runs an asynchronous command. The driver reports a cancelled one as an error of the server with the number 0.
    /// </summary>
    /// <typeparam name="T">The type of the result.</typeparam>
    /// <param name="command">The command.</param>
    /// <param name="run">The action that runs the command and reads its result.</param>
    /// <param name="token">The token that cancels the command.</param>
    /// <returns>The result.</returns>
    protected override async ValueTask<T> RunAsync<T>(DbCommand command, Func<DbCommand, ValueTask<T>> run, CancellationToken token)
    {
        try
        {
            return await base.RunAsync(command, run, token).ConfigureAwait(false);
        }
        catch (DriverException exception) when (IsCancellation(exception, token))
        {
            throw new OperationCanceledException("The command was cancelled.", exception, token);
        }
    }

    /// <summary>
    /// Sets the type of a parameter. The driver would take the length of each text, and the server would keep a plan for each length. A NULL
    /// needs the type of its column, a text can't be stored as bytes.
    /// </summary>
    /// <param name="parameter">The new parameter.</param>
    /// <param name="value">The name, the value and the type.</param>
    protected override void SetParameter(DbParameter parameter, SqlParameterValue value)
    {
        base.SetParameter(parameter, value);

        var type = GetParameterType(value);

        if (type != typeof(object))
        {
            SqlServerParameter.SetType((DriverParameter)parameter, type);
        }
    }

    /// <inheritdoc />
    protected override SqlFragment ReturnIdentity(SqlFragment insert, string column)
    {
        return SqlFragment.Of(insert, "; SELECT CAST(SCOPE_IDENTITY() AS BIGINT)");
    }

    /// <summary>
    /// Gets the statement for the number of rows. The driver reports none with SET NOCOUNT ON, and it adds the rows that triggers have changed.
    /// </summary>
    /// <param name="parameter">The name of the parameter.</param>
    /// <returns>The SQL.</returns>
    protected override string? GetUpdatedRows(string parameter)
    {
        return $"SET {parameter} = @@ROWCOUNT";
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
    /// Gets the SQL with STRING_AGG. Its result has at most 8000 bytes if the text has a limit, so it gets one without.
    /// </summary>
    /// <param name="text">The text of a row.</param>
    /// <param name="separator">The text between two of them.</param>
    /// <returns>The SQL.</returns>
    /// <exception cref="NotSupportedException">The version is older than 2017.</exception>
    protected override SqlFragment JoinTexts(SqlFragment text, string separator)
    {
        return this.Version >= SqlServerVersion.Sql2017
            ? base.JoinTexts(SqlFragment.Of("CAST(", text, " AS NVARCHAR(MAX))"), separator)
            : throw new NotSupportedException(
                $"{this.ServerName} has Sql.Join (STRING_AGG) since version 2017. Set the property Version of the SqlServerDialect if the server is new enough.");
    }

    /// <summary>
    /// Gets the SQL for TRIM, which exists since SQL Server 2017 only.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The SQL.</returns>
    protected override SqlFragment Trim(SqlFragment text)
    {
        return this.Version >= SqlServerVersion.Sql2017 ? base.Trim(text) : SqlFragment.Of("LTRIM(RTRIM(", text, "))");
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

    /// <summary>
    /// Gets the SQL for the remainder. The operator % does not accept the type FLOAT.
    /// </summary>
    /// <param name="left">The dividend.</param>
    /// <param name="right">The divisor.</param>
    /// <param name="isDecimal">True for decimals, false for numbers of the type double or float.</param>
    /// <returns>The SQL.</returns>
    protected override SqlFragment ModuloFractions(SqlFragment left, SqlFragment right, bool isDecimal)
    {
        return isDecimal
            ? base.ModuloFractions(left, right, true)
            : SqlFragment.Of("(", left, " - ", right, " * ROUND(", left, " / ", right, ", 0, 1))");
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
    /// login. A date before 1753 is a DATETIME2.
    /// </summary>
    /// <param name="value">The date in UTC.</param>
    /// <returns>The SQL.</returns>
    protected override string FormatDate(DateTime value)
    {
        if (value < FirstDate)
        {
            return "CAST('" + value.ToString("yyyy-MM-dd'T'HH:mm:ss.fffffff", CultureInfo.InvariantCulture) + "' AS DATETIME2)";
        }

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

    /// <summary>
    /// The driver reports a cancelled command as an error of the server with the number 0.
    /// </summary>
    private static bool IsCancellation(DriverException exception, CancellationToken token)
    {
        return token.IsCancellationRequested && exception.Errors.Cast<DriverError>().Any(error => error.Number == 0);
    }
}
