// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System.Collections.Generic;

namespace YAF.Orm;

/// <summary>
/// A finished SQL text with its parameters.
/// </summary>
/// <param name="Text">The SQL.</param>
/// <param name="Parameters">The parameters in the order of the text.</param>
public sealed record SqlStatement(string Text, IReadOnlyList<SqlParameterValue> Parameters)
{
    private string? knownText;

    private string[]? columnNames;

    /// <summary>
    /// Gets the names of the columns in the result, so that the driver does not have to be asked for each one.
    /// </summary>
    /// <param name="commandText">The text of the command. It has to be the one the names belong to, a callback can change it.</param>
    /// <returns>The names, or null if they are not known.</returns>
    internal string[]? GetColumnNames(string commandText)
    {
        return ReferenceEquals(commandText, this.knownText) ? this.columnNames : null;
    }

    internal SqlStatement WithColumnNames(string[] names)
    {
        return this with { knownText = this.Text, columnNames = names };
    }

    /// <inheritdoc />
    public override string ToString()
    {
        return this.Text;
    }
}
