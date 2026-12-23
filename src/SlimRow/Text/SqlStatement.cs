// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System.Collections.Generic;

namespace SlimRow;

/// <summary>
/// A finished SQL text with its parameters.
/// </summary>
/// <param name="Text">The SQL.</param>
/// <param name="Parameters">The parameters in the order of the text.</param>
public sealed record SqlStatement(string Text, IReadOnlyList<SqlParameterValue> Parameters)
{
    /// <inheritdoc />
    public override string ToString()
    {
        return this.Text;
    }
}
