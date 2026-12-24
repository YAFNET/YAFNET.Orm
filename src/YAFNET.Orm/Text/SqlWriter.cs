// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace YAF.Orm.Text;

/// <summary>
/// Writes fragments to a text and numbers the parameters.
/// </summary>
internal sealed class SqlWriter
{
    private static readonly string[] ParameterNames = [.. Enumerable.Range(0, 100).Select(CreateParameterName)];

    private readonly StringBuilder text = new(256);

    private readonly List<SqlParameterValue> parameters = [];

    private readonly bool inlineValues;

    private readonly bool inlineIntegerLists;

    private Dictionary<ParameterFragment, string>? namedParameters;

    private (SourceReference Source, SourceScope? Scope, string Name)? lastSource;

    private SqlWriter(Dialect dialect, bool inlineValues, bool inlineIntegerLists)
    {
        this.Dialect = dialect;
        this.inlineValues = inlineValues;
        this.inlineIntegerLists = inlineIntegerLists;
    }

    public Dialect Dialect { get; }

    /// <summary>
    /// Gets or sets the tables of the query that is written at the moment.
    /// </summary>
    public SourceScope? Scope { get; set; }

    /// <summary>
    /// Gets or sets the parameters that are used again for an equal value, or null. With GROUP BY and DISTINCT an expression
    /// has to be the same text in SELECT, GROUP BY and ORDER BY.
    /// </summary>
    public List<SqlParameterValue>? SharedParameters { get; set; }

    /// <summary>
    /// Writes a statement with parameters. If there are too many, the integers of the IN lists are written as numbers.
    /// </summary>
    public static SqlStatement ToStatement(Dialect dialect, SqlFragment fragment, SourceScope? scope = null)
    {
        var writer = new SqlWriter(dialect, false, false) { Scope = scope };
        fragment.WriteTo(writer);

        if (writer.parameters.Count > dialect.PreferredParameters)
        {
            var count = writer.parameters.Count;
            writer = new SqlWriter(dialect, false, true) { Scope = scope };
            fragment.WriteTo(writer);

            if (writer.parameters.Count > dialect.MaxParameters)
            {
                throw new NotSupportedException(
                    $"The statement has {count} values, {dialect.ServerName} allows {dialect.MaxParameters} parameters. Only the integers of an IN list can be written without parameters.");
            }
        }

        return new SqlStatement(writer.text.ToString(), writer.parameters);
    }

    /// <summary>
    /// Writes a text that contains the values.
    /// </summary>
    public static string ToInlineText(Dialect dialect, SqlFragment fragment)
    {
        var writer = new SqlWriter(dialect, true, false);
        fragment.WriteTo(writer);

        return writer.text.ToString();
    }

    /// <summary>
    /// Writes a fragment as text with the scope of this writer, to compare it with others.
    /// </summary>
    public string ToComparableText(SqlFragment fragment)
    {
        var writer = new SqlWriter(this.Dialect, true, false) { Scope = this.Scope };
        fragment.WriteTo(writer);

        return writer.text.ToString();
    }

    public void Write(string sql)
    {
        this.text.Append(sql);
    }

    /// <summary>
    /// Gets the quoted name of a table for one of its columns. Often the next column belongs to the same table.
    /// </summary>
    public string QuoteSource(SourceReference source)
    {
        if (this.lastSource is not { } last || last.Source != source || last.Scope != this.Scope)
        {
            last = (source, this.Scope, this.Dialect.QuoteName(source.Resolve(this)));
            this.lastSource = last;
        }

        return last.Name;
    }

    /// <summary>
    /// Writes the values of an IN list. If all of them are written as numbers, the database can have a special form for many.
    /// </summary>
    public void WriteList(IReadOnlyList<SqlFragment> items)
    {
        var form = items.All(item => item is ParameterFragment { IsListItem: true } value && ValueNormalizer.IsInteger(value.Value) && this.IsLiteral(value))
            ? this.Dialect.GetNumberList(items.Count)
            : NumberListForm.Plain;

        this.text.Append(form.Start);

        for (var i = 0; i < items.Count; i++)
        {
            if (i > 0)
            {
                this.text.Append(form.Separator);
            }

            items[i].WriteTo(this);
        }

        this.text.Append(form.End);
    }

    public void WriteValue(ParameterFragment fragment)
    {
        if (this.IsLiteral(fragment))
        {
            this.WriteLiteral(fragment.Value);
            return;
        }

        if (fragment.IsNamed && this.namedParameters != null && this.namedParameters.TryGetValue(fragment, out var known))
        {
            this.text.Append(known);
            return;
        }

        var value = this.Dialect.ToParameterValue(fragment.Value);

        if (this.SharedParameters != null && !fragment.IsListItem)
        {
            var shared = this.SharedParameters.Find(other => other.Type == fragment.Type && Equals(other.Value, value));

            if (shared != null)
            {
                this.text.Append(shared.Name);
                return;
            }
        }

        var parameter = new SqlParameterValue(
            this.parameters.Count < ParameterNames.Length ? ParameterNames[this.parameters.Count] : CreateParameterName(this.parameters.Count),
            value,
            fragment.Type);

        this.parameters.Add(parameter);
        this.text.Append(parameter.Name);

        if (!fragment.IsListItem)
        {
            this.SharedParameters?.Add(parameter);
        }

        if (fragment.IsNamed)
        {
            this.namedParameters ??= [];
            this.namedParameters.Add(fragment, parameter.Name);
        }
    }

    private static string CreateParameterName(int number)
    {
        return "@p" + number.ToString(CultureInfo.InvariantCulture);
    }

    private bool IsLiteral(ParameterFragment fragment)
    {
        return this.inlineValues || (this.inlineIntegerLists && fragment.IsListItem && ValueNormalizer.IsInteger(fragment.Value));
    }

    /// <summary>
    /// A negative number gets parentheses: a minus in front of it would start a comment.
    /// </summary>
    private void WriteLiteral(object? value)
    {
        var literal = this.Dialect.QuoteValue(value);

        if (literal[0] == '-')
        {
            this.text.Append('(').Append(literal).Append(')');
        }
        else
        {
            this.text.Append(literal);
        }
    }
}
