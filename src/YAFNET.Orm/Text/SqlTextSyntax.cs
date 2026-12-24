// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;

namespace YAF.Orm;

/// <summary>
/// The parts of the syntax in which a parameter name inside of a SQL text has no meaning, and that are not the same in all databases.
/// </summary>
[Flags]
public enum SqlTextSyntax
{
    /// <summary>
    /// Only the syntax that all databases have: 'text', "name", -- comment and /* comment */.
    /// </summary>
#pragma warning disable S2346 // the name is public, and it is the syntax of the standard, not no syntax
    Standard = 0,
#pragma warning restore S2346

    /// <summary>
    /// A backslash in a text escapes the next character.
    /// </summary>
    BackslashEscapes = 1,

    /// <summary>
    /// Names in brackets.
    /// </summary>
    BracketNames = 2,

    /// <summary>
    /// Names in backticks.
    /// </summary>
    BacktickNames = 4,

    /// <summary>
    /// Comments that start with #, and two minus signs start a comment only if a space follows.
    /// </summary>
    HashComments = 8,

    /// <summary>
    /// Texts between $$ or $tag$, and texts with backslashes that start with E.
    /// </summary>
    DollarQuotes = 16,

    /// <summary>
    /// Comments in comments.
    /// </summary>
    NestedComments = 32
}
