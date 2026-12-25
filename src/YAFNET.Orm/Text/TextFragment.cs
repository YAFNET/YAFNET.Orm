// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

namespace YAF.Orm.Text;

/// <summary>
/// SQL text that is written as it is.
/// </summary>
/// <param name="text">The text.</param>
/// <param name="isFromCaller">True for a text of the application: the names in it are not used for parameters.</param>
internal sealed class TextFragment(string text, bool isFromCaller = false) : SqlFragment
{
    private readonly string text = Guard.NotNull(text, nameof(text));

    internal override void WriteTo(SqlWriter writer)
    {
        writer.Write(this.text);

        if (isFromCaller)
        {
            writer.ReserveNames(this.text);
        }
    }
}
