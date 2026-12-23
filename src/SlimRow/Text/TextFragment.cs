// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

namespace SlimRow.Text;

/// <summary>
/// SQL text that is written as it is.
/// </summary>
internal sealed class TextFragment(string text) : SqlFragment
{
    private readonly string text = Guard.NotNull(text, nameof(text));

    internal override void WriteTo(SqlWriter writer)
    {
        writer.Write(this.text);
    }
}
