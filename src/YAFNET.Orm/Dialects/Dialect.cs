// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Data.Common;
using System.Globalization;
using System.Linq.Expressions;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using YAF.Orm.Execution;
using YAF.Orm.Expressions;
using YAF.Orm.Models;
using YAF.Orm.Reading;
using YAF.Orm.Schemas;
using YAF.Orm.Text;

namespace YAF.Orm;

/// <summary>
/// The SQL of one database. A dialect has no state that changes, it can be used by several threads.
/// </summary>
public abstract class Dialect
{
    private readonly ConcurrentDictionary<string, string> quotedNames = new(StringComparer.Ordinal);

    private SchemaDialect? schema;

    /// <summary>
    /// Initializes a new instance of the <see cref="Dialect"/> class.
    /// </summary>
    /// <param name="options">The options, or null for the defaults.</param>
    protected Dialect(DialectOptions? options)
    {
        this.Naming = options?.Naming ?? new NamingStrategy();
        this.DateStyle = options?.DateStyle ?? DateStyle.Utc;
    }

    /// <summary>
    /// Gets the database.
    /// </summary>
    public abstract DatabaseKind Kind { get; }

    /// <summary>
    /// Gets the name of the database server for display.
    /// </summary>
    public abstract string ServerName { get; }

    /// <summary>
    /// Gets the largest number of parameters of a command.
    /// </summary>
    public abstract int MaxParameters { get; }

    /// <summary>
    /// Gets the strategy for the names in the database.
    /// </summary>
    public NamingStrategy Naming { get; }

    /// <summary>
    /// Gets the way dates are stored and read.
    /// </summary>
    public DateStyle DateStyle { get; }

    /// <summary>
    /// Gets the SQL for tables, views and their parts.
    /// </summary>
    public SchemaDialect Schema => this.schema ??= this.CreateSchemaDialect();

    /// <summary>
    /// Gets the SQL for the current time in UTC.
    /// </summary>
    public abstract string UtcNow { get; }

    /// <summary>
    /// Gets the compiled row readers. They depend on the names of the naming strategy, so they belong to the dialect.
    /// </summary>
    internal RowReaderCache RowReaders { get; } = new();

    /// <summary>
    /// Gets the SQL for the columns of the entities.
    /// </summary>
    internal ColumnListCache ColumnLists { get; } = new();

    /// <summary>
    /// Gets the largest number of rows of one INSERT.
    /// </summary>
    protected internal virtual int MaxInsertRows => int.MaxValue;

    /// <summary>
    /// Gets the number of parameters a statement should not exceed if there is another way: an INSERT with several rows is split, and the
    /// integers of the IN lists are written as numbers.
    /// </summary>
    protected internal virtual int PreferredParameters => this.MaxParameters;

    /// <summary>
    /// Gets a statement that fails if a transaction can't be committed any more, or null if a COMMIT fails in this case. It runs before the
    /// COMMIT if a command of the transaction has failed.
    /// </summary>
    protected internal virtual string? TransactionCheck => null;

    /// <summary>
    /// Gets the statement that writes the number of rows of the UPDATE before it to an output parameter, or null if the driver always reports the
    /// right number.
    /// </summary>
    /// <param name="parameter">The name of the parameter.</param>
    /// <returns>The SQL.</returns>
    protected internal virtual string? GetUpdatedRows(string parameter)
    {
        return null;
    }

    /// <summary>
    /// Checks if the server has rolled back the whole transaction because of an error and the driver does not notice it. Then no other command of
    /// the transaction runs, it would be saved at once.
    /// </summary>
    /// <param name="exception">The error of a command.</param>
    /// <returns>True if the transaction does not exist any more.</returns>
    protected internal virtual bool EndsTransaction(Exception exception)
    {
        return false;
    }

    /// <summary>
    /// Gets a value indicating whether a boolean value is a condition. Otherwise it is compared with 1 or 0.
    /// </summary>
    protected internal virtual bool HasBooleanType => false;

    /// <summary>
    /// Gets a value indicating whether a sub-query can have an ORDER BY without a limit of the rows.
    /// </summary>
    protected internal virtual bool AllowsOrderInSubquery => true;

    /// <summary>
    /// Gets a value indicating whether the query of an IN can limit its rows.
    /// </summary>
    protected internal virtual bool AllowsLimitInList => true;

    /// <summary>
    /// Gets a value indicating whether the database has FULL JOIN.
    /// </summary>
    protected internal virtual bool HasFullJoin => true;

    /// <summary>
    /// Gets a value indicating whether a DELETE of a table with an alias names the alias in front of FROM: DELETE a FROM Table AS a.
    /// </summary>
    protected internal virtual bool DeletesByAlias => false;

    /// <summary>
    /// Gets the VALUES part of an INSERT without columns.
    /// </summary>
    protected internal virtual string EmptyInsertValues => "DEFAULT VALUES";

    /// <summary>
    /// Gets the syntax that has to be known to find the parameters in a SQL text.
    /// </summary>
    protected internal abstract SqlTextSyntax TextSyntax { get; }

    /// <summary>
    /// Gets the operator for a text comparison with wildcards.
    /// </summary>
    protected virtual string LikeOperator => "LIKE";

    /// <summary>
    /// Gets the characters with a special meaning in a LIKE pattern, without the escape character.
    /// </summary>
    protected virtual string LikeWildcards => "%_";

    /// <summary>
    /// Gets the character in front of a name.
    /// </summary>
    protected virtual char OpeningQuote => '"';

    /// <summary>
    /// Gets the character behind a name.
    /// </summary>
    protected virtual char ClosingQuote => '"';

    /// <summary>
    /// Quotes a name. A quote in the name is doubled.
    /// </summary>
    /// <param name="name">The name as it is in the database.</param>
    /// <returns>The quoted name.</returns>
    public string QuoteName(string name)
    {
        Guard.NotNull(name, nameof(name));

        return this.quotedNames.TryGetValue(name, out var quoted)
            ? quoted
            : this.quotedNames.GetOrAdd(
                name,
                this.OpeningQuote + name.Replace(this.ClosingQuote.ToString(), new string(this.ClosingQuote, 2)) + this.ClosingQuote);
    }

    /// <summary>
    /// Gets the quoted name of a table with its schema.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <returns>The quoted name.</returns>
    public string QuoteTable<T>()
    {
        return this.QuoteTable(EntityModel.For<T>());
    }

    /// <summary>
    /// Gets the quoted name of a table with its schema.
    /// </summary>
    /// <param name="model">The model of the table.</param>
    /// <returns>The quoted name.</returns>
    public string QuoteTable(EntityModel model)
    {
        Guard.NotNull(model, nameof(model));

        var name = this.QuoteName(this.Naming.GetTableName(model.TableName));
        var schemaName = this.Naming.GetSchema(model.TableName);

        return schemaName is { Length: > 0 } ? this.QuoteName(schemaName) + "." + name : name;
    }

    /// <summary>
    /// Gets the quoted name of a column.
    /// </summary>
    /// <param name="column">The column.</param>
    /// <returns>The quoted name.</returns>
    public string QuoteColumn(ColumnModel column)
    {
        Guard.NotNull(column, nameof(column));

        return this.QuoteName(this.Naming.GetColumnName(column.Name));
    }

    /// <summary>
    /// Gets the quoted name of a column.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="property">The property, for example x => x.Name.</param>
    /// <param name="withTable">True to have the name of the table in front, without its schema.</param>
    /// <returns>The quoted name.</returns>
    public string QuoteColumn<T>(Expression<Func<T, object?>> property, bool withTable = false)
    {
        var column = PropertyExpression.FindColumn(property);
        var name = this.QuoteColumn(column);

        return withTable
            ? this.QuoteName(this.Naming.GetTableName(EntityModel.For<T>().TableName)) + "." + name
            : name;
    }

    /// <summary>
    /// Writes a value as a literal.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The SQL. It does not depend on the culture of the thread.</returns>
    public string QuoteValue(object? value)
    {
        return this.Normalize(value) switch
        {
            null => "NULL",
            string text => this.FormatText(text),
            bool flag => this.FormatBoolean(flag),
            int number => number.ToString(CultureInfo.InvariantCulture),
            long number => number.ToString(CultureInfo.InvariantCulture),
            decimal number => FormatDecimal(number),
            double number => FormatDouble(number),
            DateTime date => this.FormatDate(date),
            Guid guid => this.FormatGuid(guid),
            // Normalize allows no other type
            var bytes => this.FormatBytes((byte[])bytes)
        };
    }

    /// <summary>
    /// Converts a value to the one that is given to the driver. An enum is its number, a date is in UTC unless <see cref="DateStyle"/> says
    /// something else, a TimeSpan is its ticks.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The converted value, or null for null and DBNull.</returns>
    public object? ToParameterValue(object? value)
    {
        var normalized = this.Normalize(value);

        return normalized == null ? null : this.ConvertValue(normalized);
    }

    /// <summary>
    /// Gets the SQL for the first value that is not NULL.
    /// </summary>
    /// <param name="value">The SQL of the value.</param>
    /// <param name="replacement">The SQL of the value that is used for NULL.</param>
    /// <returns>The SQL.</returns>
#pragma warning disable S2325 // public, and a method of the dialect like the others that get SQL
    public string IsNull(string value, string replacement)
#pragma warning restore S2325
    {
        return $"COALESCE({value}, {replacement})";
    }

    /// <summary>
    /// Gets the SQL that makes a number with flags, for example flags &amp; 4, a value that is read as bool.
    /// </summary>
    /// <param name="flags">The SQL of the number.</param>
    /// <returns>The SQL of a value. It is true if the number is not 0.</returns>
    public virtual string FlagCondition(string flags)
    {
        return $"(({flags}) <> 0)";
    }

    /// <summary>
    /// Gets the SQL for the number of whole minutes or days between two times. A part that is not complete does not count: from
    /// 23:00 to 01:00 is no day.
    /// </summary>
    /// <param name="part">The unit: minute, day or dd.</param>
    /// <param name="from">The SQL of the first time.</param>
    /// <param name="to">The SQL of the second time.</param>
    /// <returns>The SQL. The number is negative if the second time is before the first.</returns>
    public string DateDiff(string part, string from, string to)
    {
        Guard.NotNull(part, nameof(part));

        if (string.Equals(part, "minute", StringComparison.OrdinalIgnoreCase))
        {
            return this.FormatDateDiff(false, from, to);
        }

        return string.Equals(part, "day", StringComparison.OrdinalIgnoreCase) || string.Equals(part, "dd", StringComparison.OrdinalIgnoreCase)
            ? this.FormatDateDiff(true, from, to)
            : throw new NotSupportedException($"DateDiff knows minute, day and dd, not '{part}'.");
    }

    /// <summary>
    /// Starts a query.
    /// </summary>
    /// <typeparam name="T">The class of the main table.</typeparam>
    /// <param name="alias">The alias of the table, or null.</param>
    /// <returns>The query.</returns>
    public Query<T> From<T>(string? alias = null)
    {
        return new Query<T>(this, alias);
    }

    /// <summary>
    /// Gets the SQL for the difference of two times, see <see cref="DateDiff"/>.
    /// </summary>
    /// <param name="inDays">True for days, false for minutes.</param>
    /// <param name="from">The SQL of the first time.</param>
    /// <param name="to">The SQL of the second time.</param>
    /// <returns>The SQL.</returns>
    protected abstract string FormatDateDiff(bool inDays, string from, string to);

    /// <summary>
    /// Gets the parts of a SELECT that limit the rows. It is only called if there is something to limit.
    /// </summary>
    /// <param name="skip">The number of rows to skip, 0 for none.</param>
    /// <param name="take">The largest number of rows, or null for all.</param>
    /// <param name="isUnion">True if the rows come from several SELECT.</param>
    /// <returns>The parts.</returns>
    protected internal virtual PagingClauses GetPaging(int skip, int? take, bool isUnion)
    {
        var limit = take == null ? this.UnlimitedRows : SqlFragment.Of("LIMIT ", this.ToRowCount(take.Value));

        if (skip > 0)
        {
            var offset = SqlFragment.Of("OFFSET ", this.ToRowCount(skip));
            limit = limit == null ? offset : SqlFragment.Of(limit, " ", offset);
        }

        return new PagingClauses(null, limit);
    }

    /// <summary>
    /// Gets the SQL for a number of rows in the paging. It is a parameter, so that all pages have the same text. Only the number 1 is
    /// written as it is: the first row is wanted often, and the database can plan for it.
    /// </summary>
    /// <param name="count">The number of rows.</param>
    /// <returns>The SQL.</returns>
    protected virtual SqlFragment ToRowCount(int count)
    {
        return count == 1 ? "1" : SqlFragment.Parameter(count);
    }

    /// <summary>
    /// Gets the form of an IN list whose integers are written as numbers.
    /// </summary>
    /// <param name="count">The number of integers.</param>
    /// <returns>The form.</returns>
    protected internal virtual NumberListForm GetNumberList(int count)
    {
        return NumberListForm.Plain;
    }

    /// <summary>
    /// Gets the number of integers from which on an IN list is written with <see cref="GetNumberQuery"/>. By default this is never done.
    /// </summary>
    protected internal virtual int MinNumberQueryLength => int.MaxValue;

    /// <summary>
    /// Gets a query for the integers of an IN list. It can have all of them in one parameter, so that each list has the same text.
    /// </summary>
    /// <param name="numbers">The integers.</param>
    /// <returns>The SQL inside of the parentheses.</returns>
    /// <exception cref="NotSupportedException">The dialect has no such query.</exception>
    protected internal virtual SqlFragment GetNumberQuery(IReadOnlyList<long> numbers)
    {
        throw new NotSupportedException($"{this.ServerName} has no query for a list of numbers.");
    }

    /// <summary>
    /// Gets the statement that stands for a bulk copy in the activity, or null if the driver has none. Then the rows are inserted with the
    /// statements of BulkInsert.
    /// </summary>
    /// <param name="rows">The rows, none was read yet.</param>
    /// <returns>The text.</returns>
    protected internal virtual string? GetBulkCopyText(BulkCopyRows rows)
    {
        return null;
    }

    /// <summary>
    /// Inserts rows in the way the driver has for many of them. It always runs in a transaction, which is rolled back after an error.
    /// </summary>
    /// <param name="command">A command with the connection, the transaction and the timeout. Its text is the one of
    /// <see cref="GetBulkCopyText"/>.</param>
    /// <param name="rows">The rows.</param>
    /// <param name="isAsync">False if the method must have ended when it returns.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The end of the operation.</returns>
    /// <exception cref="NotSupportedException">The driver has no bulk copy, or the settings do not allow it.</exception>
    protected internal virtual ValueTask BulkCopyAsync(DbCommand command, BulkCopyRows rows, bool isAsync, CancellationToken token)
    {
        throw new NotSupportedException($"{this.ServerName} has no bulk copy.");
    }

    /// <summary>
    /// Gets the SQL that inserts a row and returns the value the database generated.
    /// </summary>
    /// <param name="insert">The INSERT.</param>
    /// <param name="column">The quoted name of the generated column.</param>
    /// <returns>The SQL.</returns>
    protected internal abstract SqlFragment ReturnIdentity(SqlFragment insert, string column);

    /// <summary>
    /// Gets a value indicating whether a column of a result has the same type in every row. If not, the type is not part of the key for
    /// the cached row readers and must not be used by <see cref="ReadValue"/>.
    /// </summary>
    protected internal virtual bool HasFixedColumnTypes => true;

    /// <summary>
    /// Creates a connection of the driver. It is not opened.
    /// </summary>
    /// <param name="connectionString">The connection string.</param>
    /// <returns>The connection.</returns>
    /// <exception cref="NotSupportedException">The dialect only knows the SQL and has no driver.</exception>
    protected internal virtual DbConnection CreateConnection(string connectionString)
    {
        throw new NotSupportedException($"The dialect {this.GetType().Name} has no driver that opens connections. Use Database.Wrap with an open connection.");
    }

    /// <summary>
    /// Creates the SQL for tables, views and their parts.
    /// </summary>
    /// <returns>The SQL.</returns>
    /// <exception cref="NotSupportedException">The dialect only knows queries.</exception>
    protected virtual SchemaDialect CreateSchemaDialect()
    {
        throw new NotSupportedException($"The dialect {this.GetType().Name} can't change the schema of a database.");
    }

    /// <summary>
    /// Checks if a connection belongs to the driver of the dialect.
    /// </summary>
    /// <param name="connection">The connection.</param>
    /// <returns>True if the dialect can work with it.</returns>
    protected internal virtual bool IsSupported(DbConnection connection)
    {
        return true;
    }

    /// <summary>
    /// Converts a value to one of the types every database can store. A date always has the kind UTC afterwards, with
    /// <see cref="DateStyle.AsGiven"/> its time is not changed.
    /// </summary>
    internal object? Normalize(object? value)
    {
        return ValueNormalizer.Normalize(
            this.DateStyle == DateStyle.AsGiven && value is DateTime date ? DateTime.SpecifyKind(date, DateTimeKind.Utc) : value);
    }

    /// <summary>
    /// Sets the name and the value of a parameter.
    /// </summary>
    /// <param name="parameter">The new parameter of the driver.</param>
    /// <param name="value">The name, the value as <see cref="ToParameterValue"/> returned it, and the type it had before.</param>
    protected internal virtual void SetParameter(DbParameter parameter, SqlParameterValue value)
    {
        Guard.NotNull(parameter, nameof(parameter)).ParameterName = Guard.NotNull(value, nameof(value)).Name;
        parameter.Value = value.Value ?? DBNull.Value;
    }

    /// <summary>
    /// Runs an asynchronous command and reads its result. A dialect overrides it if the driver does not stop a command that is cancelled or
    /// takes too long, or reports it in another way than with an <see cref="OperationCanceledException"/>.
    /// </summary>
    /// <typeparam name="T">The type of the result.</typeparam>
    /// <param name="command">The command.</param>
    /// <param name="run">The action that runs the command and reads its result. It has the token already.</param>
    /// <param name="token">The token that cancels the command.</param>
    /// <returns>The result.</returns>
    protected internal virtual ValueTask<T> RunAsync<T>(DbCommand command, Func<DbCommand, ValueTask<T>> run, CancellationToken token)
    {
        return Guard.NotNull(run, nameof(run))(command);
    }

    /// <summary>
    /// Runs an asynchronous command and stops it with <see cref="DbCommand.Cancel"/> if it takes too long. For <see cref="RunAsync"/> of a
    /// dialect whose driver does not do this.
    /// </summary>
    /// <typeparam name="T">The type of the result.</typeparam>
    /// <param name="command">The command.</param>
    /// <param name="run">The action that runs the command and reads its result.</param>
    /// <returns>The result.</returns>
    /// <exception cref="TimeoutException">The command needed more time than its timeout.</exception>
    protected static ValueTask<T> RunWatchedAsync<T>(DbCommand command, Func<DbCommand, ValueTask<T>> run)
    {
        return CommandWatch.RunAsync(Guard.NotNull(command, nameof(command)), Guard.NotNull(run, nameof(run)));
    }

    /// <summary>
    /// Gets the type that decides about the database type of a parameter. It is known for NULL as well, unless the application gave no type.
    /// </summary>
    /// <param name="value">The parameter.</param>
    /// <returns>int, long, decimal, double, bool, string, Guid, byte[] or DateTime; object if it is not known.</returns>
    protected static Type GetParameterType(SqlParameterValue value)
    {
        Guard.NotNull(value, nameof(value));

        return ValueNormalizer.NormalizeType(value.Value?.GetType() ?? value.Type);
    }

    /// <summary>
    /// Checks if the driver reports the rows an UPDATE found. If not, it only reports those whose values are different now.
    /// </summary>
    /// <param name="connection">The connection of the driver.</param>
    /// <returns>True for the rows that were found.</returns>
    protected internal virtual bool ReportsFoundRows(DbConnection connection)
    {
        return true;
    }

    /// <summary>
    /// Gets the expression of the object the values of a row are read from. It is evaluated once for each row, the result is given to
    /// <see cref="IsNullValue"/>, <see cref="ReadValue"/> and <see cref="IsText"/>.
    /// </summary>
    /// <param name="reader">The expression of the <see cref="DbDataReader"/>.</param>
    /// <returns>The expression, the reader itself if the dialect needs nothing else.</returns>
    protected internal virtual Expression OpenRow(Expression reader)
    {
        return reader;
    }

    /// <summary>
    /// Gets the expression that says if a value is NULL. It is evaluated once for each value, before the value is read.
    /// </summary>
    /// <param name="row">The expression of <see cref="OpenRow"/>.</param>
    /// <param name="ordinal">The expression of the position of the column.</param>
    /// <returns>An expression of the type bool.</returns>
    protected internal virtual Expression IsNullValue(Expression row, Expression ordinal)
    {
        return Expression.Call(row, nameof(DbDataReader.IsDBNull), null, ordinal);
    }

    /// <summary>
    /// Gets the expression that reads a value that is not NULL. It is compiled into the row reader.
    /// </summary>
    /// <param name="row">The expression of <see cref="OpenRow"/>.</param>
    /// <param name="ordinal">The expression of the position of the column.</param>
    /// <param name="fieldType">The type the driver reports for the column, or object if <see cref="HasFixedColumnTypes"/> is false.</param>
    /// <param name="valueType">The wanted type: not nullable and no enum, or object for any type.</param>
    /// <returns>The expression. If it has another type than the wanted one, the value is converted afterwards.</returns>
    protected internal virtual Expression ReadValue(Expression row, Expression ordinal, Type fieldType, Type valueType)
    {
        return ColumnGetter.Read(row, ordinal, fieldType);
    }

    /// <summary>
    /// Gets the expression that says if a value that is not NULL is a text. An enum is read by its name then.
    /// </summary>
    /// <param name="row">The expression of <see cref="OpenRow"/>.</param>
    /// <param name="ordinal">The expression of the position of the column.</param>
    /// <param name="fieldType">The type the driver reports for the column, or object if <see cref="HasFixedColumnTypes"/> is false.</param>
    /// <returns>An expression of the type bool.</returns>
    protected internal virtual Expression IsText(Expression row, Expression ordinal, Type fieldType)
    {
        return Expression.Constant(fieldType == typeof(string));
    }

    /// <summary>
    /// Gets the SQL for two texts behind each other.
    /// </summary>
    /// <param name="left">The first text.</param>
    /// <param name="right">The second text.</param>
    /// <returns>The SQL.</returns>
    protected internal virtual SqlFragment Concat(SqlFragment left, SqlFragment right)
    {
        return SqlFragment.Of(left, " || ", right);
    }

    /// <summary>
    /// Gets the SQL that joins the texts of a group. NULL is left out.
    /// </summary>
    /// <param name="text">The text of a row.</param>
    /// <param name="separator">The text between two of them.</param>
    /// <returns>The SQL.</returns>
    /// <exception cref="NotSupportedException">The database has no function for it.</exception>
    protected internal virtual SqlFragment JoinTexts(SqlFragment text, string separator)
    {
        return SqlFragment.Of("STRING_AGG(", text, ", ", SqlFragment.Parameter(separator), ")");
    }

    /// <summary>
    /// Gets the SQL for a part of a text.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="start">The first character, 1 is the first of the text.</param>
    /// <param name="length">The number of characters, or null for the rest of the text.</param>
    /// <returns>The SQL.</returns>
    protected internal virtual SqlFragment Substring(SqlFragment text, SqlFragment start, SqlFragment? length)
    {
        return length == null
            ? SqlFragment.Of("SUBSTRING(", text, ", ", start, ")")
            : SqlFragment.Of("SUBSTRING(", text, ", ", start, ", ", length, ")");
    }

    /// <summary>
    /// Gets the SQL for a text without spaces at both ends.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The SQL.</returns>
    protected internal virtual SqlFragment Trim(SqlFragment text)
    {
        return SqlFragment.Of("TRIM(", text, ")");
    }

    /// <summary>
    /// Gets the SQL for the number of characters of a text.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The SQL.</returns>
    protected internal virtual SqlFragment Length(SqlFragment text)
    {
        return SqlFragment.Of("LENGTH(", text, ")");
    }

    /// <summary>
    /// Changes the case of a value in the same way as LOWER and UPPER of the database, so that both can be compared.
    /// </summary>
    /// <param name="text">The value.</param>
    /// <param name="toUpper">True for upper case, false for lower case.</param>
    /// <returns>The changed value.</returns>
    protected internal virtual string ChangeCase(string text, bool toUpper)
    {
        Guard.NotNull(text, nameof(text));

        return toUpper ? text.ToUpperInvariant() : text.ToLowerInvariant();
    }

    /// <summary>
    /// Gets the SQL of a date for an order, a comparison with less or greater, and MAX or MIN.
    /// </summary>
    /// <param name="date">The date.</param>
    /// <returns>The SQL, or the same fragment if the database sorts the dates as they are.</returns>
    protected internal virtual SqlFragment ToSortableDate(SqlFragment date)
    {
        return date;
    }

    /// <summary>
    /// Gets the SQL for a date again after <see cref="ToSortableDate"/>.
    /// </summary>
    /// <param name="sortableDate">The changed date.</param>
    /// <returns>The SQL.</returns>
    protected internal virtual SqlFragment FromSortableDate(SqlFragment sortableDate)
    {
        return sortableDate;
    }

    /// <summary>
    /// Gets a condition for a column that is true for all dates before or after a value, and perhaps for a few more. The database can use the
    /// index of the column for it, but not for the result of <see cref="ToSortableDate"/>.
    /// </summary>
    /// <param name="column">The column.</param>
    /// <param name="value">The value.</param>
    /// <param name="isBefore">True for the dates before the value, false for the ones after it. The value itself always belongs to them.</param>
    /// <returns>The SQL, or null if there is no need for it.</returns>
    protected internal virtual SqlFragment? LimitDates(SqlFragment column, SqlFragment value, bool isBefore)
    {
        return null;
    }

    /// <summary>
    /// Gets the SQL of a date in UTC for a column it is stored in or compared with. The type of the column can have a time zone.
    /// </summary>
    /// <param name="date">The date.</param>
    /// <param name="source">The column the date comes from, or null for a value.</param>
    /// <param name="target">The column.</param>
    /// <returns>The SQL, or the same fragment if both have the same kind of type.</returns>
    protected internal virtual SqlFragment ConvertDate(SqlFragment date, ColumnModel? source, ColumnModel target)
    {
        return date;
    }

    /// <summary>
    /// Gets the SQL for the remainder of a division of two numbers with a fraction. It has the sign of the first number.
    /// </summary>
    /// <param name="left">The dividend.</param>
    /// <param name="right">The divisor.</param>
    /// <param name="isDecimal">True for decimals, false for numbers of the type double or float.</param>
    /// <returns>The SQL.</returns>
    protected internal virtual SqlFragment ModuloFractions(SqlFragment left, SqlFragment right, bool isDecimal)
    {
        return SqlFragment.Of(left, " % ", right);
    }

    /// <summary>
    /// Gets the SQL that makes an integer one with 64 bits.
    /// </summary>
    /// <param name="value">The integer.</param>
    /// <returns>The SQL, or the same fragment if the database always calculates with 64 bits.</returns>
    protected internal virtual SqlFragment WidenToLong(SqlFragment value)
    {
        return SqlFragment.Of("CAST(", value, " AS BIGINT)");
    }

    /// <summary>
    /// Gets the SQL for a sum of integers with 64 bits that is an integer too.
    /// </summary>
    /// <param name="sum">The sum.</param>
    /// <returns>The SQL, or the same fragment if the sum is an integer already, or is divided like one.</returns>
    protected internal virtual SqlFragment ToLongSum(SqlFragment sum)
    {
        return sum;
    }

    /// <summary>
    /// Gets the SQL for the division of two integers. The result has no fraction.
    /// </summary>
    /// <param name="left">The dividend.</param>
    /// <param name="right">The divisor.</param>
    /// <returns>The SQL.</returns>
    protected internal virtual SqlFragment DivideIntegers(SqlFragment left, SqlFragment right)
    {
        return SqlFragment.Of(left, " / ", right);
    }

    /// <summary>
    /// Gets the SQL for the division of two columns or calculated numbers that are no integers. The result has a fraction.
    /// </summary>
    /// <param name="left">The dividend.</param>
    /// <param name="right">The divisor.</param>
    /// <returns>The SQL.</returns>
    protected internal virtual SqlFragment DivideFractions(SqlFragment left, SqlFragment right)
    {
        return SqlFragment.Of(left, " / ", right);
    }

    /// <summary>
    /// Gets the SQL for an operation with the bits of two numbers.
    /// </summary>
    /// <param name="operation">The operation.</param>
    /// <param name="left">The first number.</param>
    /// <param name="right">The second number.</param>
    /// <returns>The SQL.</returns>
    protected internal virtual SqlFragment CombineBits(BitwiseOperator operation, SqlFragment left, SqlFragment right)
    {
        var symbol = operation switch
        {
            BitwiseOperator.And => " & ",
            BitwiseOperator.Or => " | ",
            _ => " ^ "
        };

        return SqlFragment.Of(left, symbol, right);
    }

    /// <summary>
    /// Gets the SQL for a number with all bits inverted.
    /// </summary>
    /// <param name="value">The number.</param>
    /// <returns>The SQL.</returns>
    protected internal virtual SqlFragment InvertBits(SqlFragment value)
    {
        return SqlFragment.Of("~", value);
    }

    /// <summary>
    /// Gets the SQL that makes an integer a number with a fraction.
    /// </summary>
    /// <param name="value">The integer.</param>
    /// <param name="toDecimal">True for a decimal, false for a double.</param>
    /// <returns>The SQL.</returns>
    protected internal abstract SqlFragment WidenInteger(SqlFragment value, bool toDecimal);

    /// <summary>
    /// Gets the SQL that compares a text with a pattern.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="pattern">The pattern.</param>
    /// <param name="isNegated">True for NOT LIKE.</param>
    /// <returns>The SQL.</returns>
    internal SqlFragment Like(SqlFragment text, SqlFragment pattern, bool isNegated)
    {
        return SqlFragment.Of(text, isNegated ? " NOT " : " ", this.LikeOperator, " ", pattern, " ESCAPE '", LikeEscape, "'");
    }

    /// <summary>
    /// Escapes the wildcards of a value.
    /// </summary>
    internal string EscapeLike(string value)
    {
        var result = new StringBuilder(value.Length + 2);

        foreach (var character in value)
        {
            if (character == LikeEscape[0] || this.LikeWildcards.IndexOf(character) >= 0)
            {
                result.Append(LikeEscape);
            }

            result.Append(character);
        }

        return result.ToString();
    }

    /// <summary>
    /// Escapes the wildcards of a text that is not known before the query runs.
    /// </summary>
    internal SqlFragment EscapeLike(SqlFragment value)
    {
        foreach (var character in LikeEscape + this.LikeWildcards)
        {
            value = SqlFragment.Of("REPLACE(", value, $", '{character}', '{LikeEscape}{character}')");
        }

        return value;
    }

    /// <summary>
    /// Converts a value to the one that is given to the driver.
    /// </summary>
    /// <param name="value">An int, long, decimal, double, bool, string, Guid, byte[] or a DateTime with the kind UTC.</param>
    /// <returns>The value for the driver.</returns>
    protected virtual object ConvertValue(object value)
    {
        return value;
    }

    /// <summary>
    /// Writes a text as a literal.
    /// </summary>
    /// <param name="value">The text.</param>
    /// <returns>The SQL.</returns>
    protected virtual string FormatText(string value)
    {
        Guard.NotNull(value, nameof(value));

        return "'" + value.Replace("'", "''") + "'";
    }

    /// <summary>
    /// Writes a boolean value as a literal.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The SQL.</returns>
    protected virtual string FormatBoolean(bool value)
    {
        return value ? "1" : "0";
    }

    /// <summary>
    /// Writes a date as a literal.
    /// </summary>
    /// <param name="value">The date, its kind is UTC.</param>
    /// <returns>The SQL.</returns>
    protected abstract string FormatDate(DateTime value);

    /// <summary>
    /// Writes a GUID as a literal.
    /// </summary>
    /// <param name="value">The GUID.</param>
    /// <returns>The SQL.</returns>
    protected abstract string FormatGuid(Guid value);

    /// <summary>
    /// Writes bytes as a literal.
    /// </summary>
    /// <param name="value">The bytes.</param>
    /// <returns>The SQL.</returns>
    protected virtual string FormatBytes(byte[] value)
    {
        return "X'" + ToHex(value) + "'";
    }

    /// <summary>
    /// Gets the hexadecimal digits of bytes.
    /// </summary>
    /// <param name="value">The bytes.</param>
    /// <returns>Two digits for each byte.</returns>
    protected static string ToHex(byte[] value)
    {
        Guard.NotNull(value, nameof(value));

        const string Digits = "0123456789ABCDEF";
        var result = new char[value.Length * 2];

        for (var i = 0; i < value.Length; i++)
        {
            result[2 * i] = Digits[value[i] >> 4];
            result[(2 * i) + 1] = Digits[value[i] & 15];
        }

        return new string(result);
    }

    /// <summary>
    /// Gets the LIMIT that is needed for an OFFSET without a limit, or null if the database needs none.
    /// </summary>
    protected virtual SqlFragment? UnlimitedRows => null;

    private const string LikeEscape = "!";

    /// <summary>
    /// A number without a fraction would be an integer, and a division would be one of integers.
    /// </summary>
    private static string FormatDecimal(decimal value)
    {
        var text = value.ToString(CultureInfo.InvariantCulture);

        return text.IndexOf('.') < 0 ? text + ".0" : text;
    }

    private static string FormatDouble(double value)
    {
        if (double.IsNaN(value) || double.IsInfinity(value))
        {
            throw new NotSupportedException($"{value.ToString(CultureInfo.InvariantCulture)} can't be written as SQL.");
        }

        var text = value.ToString("R", CultureInfo.InvariantCulture);

        return text.IndexOf('E') < 0 ? text + "E0" : text;
    }
}
