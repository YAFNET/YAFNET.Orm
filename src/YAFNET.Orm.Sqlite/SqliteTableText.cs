// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace YAF.Orm.Sqlite;

/// <summary>
/// The parts of a CREATE TABLE that SQLite reports in no other way: checks, collations and the expressions of generated columns. The text comes from
/// the database, so its syntax is right.
/// </summary>
internal sealed class SqliteTableText
{
    private static readonly Regex TokenPattern = new(
        @"'(?:[^']|'')*'|""(?:[^""]|"""")*""|`(?:[^`]|``)*`|\[[^\]]*\]|--[^\n]*|/\*.*?(?:\*/|$)|\s+|[\w$]+|.",
        RegexOptions.CultureInvariant | RegexOptions.Singleline,
        TimeSpan.FromSeconds(5));

    private readonly string sql;

    private readonly List<Token> tokens;

    /// <summary>
    /// Initializes a new instance of the <see cref="SqliteTableText"/> class.
    /// </summary>
    /// <param name="sql">The statement.</param>
    public SqliteTableText(string sql)
    {
        this.sql = sql;
        this.tokens =
        [
            .. TokenPattern.Matches(sql).Cast<Match>()
                .Where(match => !string.IsNullOrWhiteSpace(match.Value)
                                && !match.Value.StartsWith("--", StringComparison.Ordinal)
                                && !match.Value.StartsWith("/*", StringComparison.Ordinal))
                .Select(match => new Token(match.Value, match.Index))
        ];

        var start = this.tokens.FindIndex(token => token.Text == "(");

        if (start < 0)
        {
            return;
        }

        var end = this.FindEnd(start);

        for (var first = start + 1; first < end;)
        {
            var next = this.FindComma(first, end);
            this.ReadPart(first, next);
            first = next + 1;
        }
    }

    /// <summary>
    /// Gets the checks of the table and of its columns.
    /// </summary>
    public List<Expression> Checks { get; } = [];

    /// <summary>
    /// Gets the collations by the names of the columns, as SQL.
    /// </summary>
    public Dictionary<string, string> Collations { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Gets the expressions of the generated columns by their names.
    /// </summary>
    public Dictionary<string, Expression> Generated { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Gets a value indicating whether the primary key or a unique constraint has a collation of its own.
    /// </summary>
    public bool HasKeyCollation { get; private set; }

    /// <summary>
    /// Reads a column or a constraint of the table.
    /// </summary>
    private void ReadPart(int first, int end)
    {
        var isConstraint = this.tokens[first].Is("CONSTRAINT", "PRIMARY", "UNIQUE", "CHECK", "FOREIGN");
        var column = this.tokens[first].Name;
        var constraint = string.Empty;

        var i = isConstraint ? first : first + 1;

        while (i < end)
        {
            var token = this.tokens[i];

            if (token.Is("CONSTRAINT"))
            {
                i++;
                constraint = $"CONSTRAINT {this.tokens[i].Text} ";
            }
            else if (token.Is("CHECK"))
            {
                this.Checks.Add(this.ReadExpression(constraint + "CHECK ", i + 1, string.Empty));
                constraint = string.Empty;
                i = this.FindEnd(i + 1);
            }
            else if (token.Is("AS") && !isConstraint)
            {
                var close = this.FindEnd(i + 1);
                var isStored = close + 1 < end && this.tokens[close + 1].Is("STORED");
                this.Generated[column] = this.ReadExpression("GENERATED ALWAYS AS ", i + 1, isStored ? " STORED" : " VIRTUAL");
                i = close;
            }
            else if (token.Is("COLLATE"))
            {
                i++;
                this.Collations[column] = this.tokens[i].Text;
            }
            else if (token.Text == "(")
            {
                var close = this.FindEnd(i);
                this.HasKeyCollation |= isConstraint && this.tokens.GetRange(i, close - i).Exists(other => other.Is("COLLATE"));
                i = close;
            }

            i++;
        }
    }

    /// <summary>
    /// Gets the text in parentheses, and the names in it that can be a column.
    /// </summary>
    private Expression ReadExpression(string before, int open, string after)
    {
        var close = this.FindEnd(open);
        var names = Enumerable.Range(open + 1, close - open - 1)
            .Where(position => !this.tokens[position].IsText && this.tokens[position + 1].Text != "(")
            .Select(position => this.tokens[position].Name);

        return new Expression(
            before + this.sql.Substring(this.tokens[open].Start, this.tokens[close].Start - this.tokens[open].Start + 1) + after,
            new HashSet<string>(names, StringComparer.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Finds the parenthesis that belongs to an open one.
    /// </summary>
    private int FindEnd(int open)
    {
        var depth = 0;

        for (var i = open; i < this.tokens.Count; i++)
        {
            depth += this.tokens[i].Depth;

            if (depth == 0)
            {
                return i;
            }
        }

        throw new FormatException($"The parentheses of '{this.sql}' do not fit.");
    }

    private int FindComma(int first, int end)
    {
        var i = first;

        while (i < end && this.tokens[i].Text != ",")
        {
            i = (this.tokens[i].Text == "(" ? this.FindEnd(i) : i) + 1;
        }

        return i;
    }

    /// <summary>
    /// A check or the expression of a generated column.
    /// </summary>
    /// <param name="sql">The SQL with its keywords.</param>
    /// <param name="names">The names in it, also those that are no columns.</param>
    public sealed class Expression(string sql, HashSet<string> names)
    {
        public string Sql { get; } = sql;

        public HashSet<string> Names { get; } = names;
    }

    private sealed class Token(string text, int start)
    {
        public string Text { get; } = text;

        public int Start { get; } = start;

        public bool IsText => this.Text[0] == '\'';

        public int Depth => this.Text switch
        {
            "(" => 1,
            ")" => -1,
            _ => 0
        };

        /// <summary>
        /// Gets the text without quotes.
        /// </summary>
        public string Name => this.Text[0] switch
        {
            '"' or '`' or '\'' when this.Text.Length > 1 => this.Text.Substring(1, this.Text.Length - 2).Replace(new string(this.Text[0], 2), this.Text.Substring(0, 1)),
            '[' when this.Text.Length > 1 => this.Text.Substring(1, this.Text.Length - 2),
            _ => this.Text
        };

        public bool Is(params string[] keywords)
        {
            return keywords.Contains(this.Text, StringComparer.OrdinalIgnoreCase);
        }
    }
}
