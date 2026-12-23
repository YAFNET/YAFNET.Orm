// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

namespace SlimRow.Expressions;

/// <summary>
/// How strong the parts of a SQL expression belong together, the weakest first. The databases do not agree about the operators for bits,
/// so these always get parentheses inside of another operator.
/// </summary>
internal enum Precedence
{
    /// <summary>
    /// Unknown, for example a text of the application.
    /// </summary>
    Lowest,

    /// <summary>
    /// OR.
    /// </summary>
    Or,

    /// <summary>
    /// AND.
    /// </summary>
    And,

    /// <summary>
    /// NOT.
    /// </summary>
    Not,

    /// <summary>
    /// Comparisons, IN, LIKE and IS NULL.
    /// </summary>
    Comparison,

    /// <summary>
    /// Operators for bits, a minus sign in front of a value and joined texts.
    /// </summary>
    Special,

    /// <summary>
    /// Plus and minus.
    /// </summary>
    Additive,

    /// <summary>
    /// Times, divided by and modulo.
    /// </summary>
    Multiplicative,

    /// <summary>
    /// A column, a function or something in parentheses.
    /// </summary>
    Atom
}
