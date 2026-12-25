// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;

namespace YAF.Orm.Text;

/// <summary>
/// Splits a SQL text at its parameters. An @name inside of a text, a quoted name or a comment is not a parameter.
/// </summary>
internal sealed class SqlTextParser
{
    private readonly string sql;

    private readonly SqlTextSyntax syntax;

    private readonly Dictionary<string, ParameterFragment> arguments;

    private readonly bool isPart;

    private readonly List<SqlFragment> parts = [];

    private int position;

    private bool endsInLineComment;

    private SqlTextParser(string sql, SqlTextSyntax syntax, Dictionary<string, ParameterFragment> arguments, bool isPart)
    {
        this.isPart = isPart;
        this.sql = sql;
        this.syntax = syntax;
        this.arguments = arguments;
    }

    /// <summary>
    /// Parses a whole statement. The parameters keep their names: one can also be the name of a parameter of a procedure, as in
    /// EXEC name @id = @id, and other names can be variables.
    /// </summary>
    public static SqlFragment Parse(string sql, object? parameters, SqlTextSyntax syntax)
    {
        Guard.NotNull(sql, nameof(sql));

        return parameters == null
            ? new TextFragment(sql)
            : new SqlTextParser(sql, syntax, SqlArguments.Read(parameters), false).Split();
    }

    /// <summary>
    /// Parses a text that is a part of a statement, see <see cref="ToPart"/>. The parameters get numbers, another part can have the same names.
    /// </summary>
    public static SqlFragment ParsePart(string sql, object? parameters, SqlTextSyntax syntax)
    {
        return parameters == null
            ? ToPart(sql, syntax)
            : new SqlTextParser(EndComment(sql, syntax), syntax, SqlArguments.Read(parameters), true).Split();
    }

    /// <summary>
    /// Gets a text that is a part of a statement.
    /// </summary>
    public static SqlFragment ToPart(string sql, SqlTextSyntax syntax)
    {
        return new TextFragment(EndComment(sql, syntax), true);
    }

    /// <summary>
    /// Ends a line comment at the end of a text. Otherwise what comes behind the text would belong to the comment, for example the condition of an
    /// UPDATE.
    /// </summary>
    private static string EndComment(string sql, SqlTextSyntax syntax)
    {
        var parser = new SqlTextParser(Guard.NotNull(sql, nameof(sql)), syntax, [], true);

        while (parser.position < sql.Length)
        {
            parser.SkipToken();
        }

        return parser.endsInLineComment ? sql + "\n" : sql;
    }

    private static bool IsNameCharacter(char character)
    {
        return character is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z') or (>= '0' and <= '9') or '_' || character > 127;
    }

    private CompositeFragment Split()
    {
        var start = 0;

        while (this.position < this.sql.Length)
        {
            if (this.sql[this.position] != '@')
            {
                this.SkipToken();
                continue;
            }

            var marker = this.position;
            var isParameter = marker == 0 || !(IsNameCharacter(this.sql[marker - 1]) || this.sql[marker - 1] == '@');
            this.position++;
            var name = this.ReadName();

            if (isParameter && this.arguments.TryGetValue(name, out var argument))
            {
                // all places get the spelling of the first one, not every database ignores upper and lower case
                if (!this.isPart && argument.Name == null)
                {
                    argument = new ParameterFragment(argument.Value, argument.Type, isNamed: true) { Name = "@" + name };
                    this.arguments[name] = argument;
                }

                this.parts.Add(new TextFragment(this.sql.Substring(start, marker - start), this.isPart));
                this.parts.Add(argument);
                start = this.position;
            }
        }

        this.parts.Add(new TextFragment(this.sql.Substring(start), this.isPart));

        return new CompositeFragment(this.parts, string.Empty);
    }

    private string ReadName()
    {
        var start = this.position;

        while (this.position < this.sql.Length && IsNameCharacter(this.sql[this.position]))
        {
            this.position++;
        }

        return this.sql.Substring(start, this.position - start);
    }

    private void SkipToken()
    {
        switch (this.sql[this.position])
        {
            case '\'':
                this.SkipQuoted('\'', this.Has(SqlTextSyntax.BackslashEscapes) || this.IsEscapeText());
                break;
            case '"':
                this.SkipQuoted('"', this.Has(SqlTextSyntax.BackslashEscapes));
                break;
            case '`' when this.Has(SqlTextSyntax.BacktickNames):
                this.SkipQuoted('`', false);
                break;
            case '[' when this.Has(SqlTextSyntax.BracketNames):
                this.SkipQuoted(']', false);
                break;
            case '#' when this.Has(SqlTextSyntax.HashComments):
            case '-' when this.IsLineComment():
                this.SkipLine();
                break;
            case '/' when this.Follows("/*"):
                this.SkipComment();
                break;
            case '$' when this.Has(SqlTextSyntax.DollarQuotes) && !this.IsInsideName():
                this.SkipDollarText();
                break;
            default:
                this.position++;
                break;
        }
    }

    private bool Has(SqlTextSyntax flag)
    {
        return (this.syntax & flag) != 0;
    }

    private bool Follows(string text)
    {
        return string.CompareOrdinal(this.sql, this.position, text, 0, text.Length) == 0;
    }

    private bool IsInsideName()
    {
        return this.position > 0 && IsNameCharacter(this.sql[this.position - 1]);
    }

    private bool IsLineComment()
    {
        return this.Follows("--")
               && (!this.Has(SqlTextSyntax.HashComments)
                   || this.position + 2 >= this.sql.Length
                   || char.IsWhiteSpace(this.sql[this.position + 2]));
    }

    /// <summary>
    /// PostgreSQL: E'text' has backslash escapes.
    /// </summary>
    private bool IsEscapeText()
    {
        return this.Has(SqlTextSyntax.DollarQuotes)
               && this.position > 0
               && this.sql[this.position - 1] is 'e' or 'E'
               && (this.position == 1 || !IsNameCharacter(this.sql[this.position - 2]));
    }

    /// <summary>
    /// Skips to the closing quote. A doubled quote is a quote inside of the text.
    /// </summary>
    private void SkipQuoted(char close, bool hasBackslashEscapes)
    {
        this.position++;

        while (this.position < this.sql.Length)
        {
            var character = this.sql[this.position++];

            if (character == '\\' && hasBackslashEscapes)
            {
                this.position++;
            }
            else if (character == close)
            {
                if (this.position >= this.sql.Length || this.sql[this.position] != close)
                {
                    return;
                }

                this.position++;
            }
        }
    }

    private void SkipLine()
    {
        var end = this.sql.IndexOf('\n', this.position);
        this.endsInLineComment = end < 0;
        this.position = end < 0 ? this.sql.Length : end + 1;
    }

    private void SkipComment()
    {
        var depth = 0;

        while (this.position < this.sql.Length)
        {
            if (this.Follows("/*") && (depth == 0 || this.Has(SqlTextSyntax.NestedComments)))
            {
                depth++;
                this.position += 2;
            }
            else if (this.Follows("*/"))
            {
                depth--;
                this.position += 2;

                if (depth == 0)
                {
                    return;
                }
            }
            else
            {
                this.position++;
            }
        }
    }

    private void SkipDollarText()
    {
        var start = this.position++;
        this.ReadName();

        if (this.position >= this.sql.Length || this.sql[this.position] != '$')
        {
            return;
        }

        this.position++;
        var tag = this.sql.Substring(start, this.position - start);
        var end = this.sql.IndexOf(tag, this.position, StringComparison.Ordinal);
        this.position = end < 0 ? this.sql.Length : end + tag.Length;
    }
}
