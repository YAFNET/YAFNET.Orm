// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using SlimRow.Models;

namespace SlimRow.Text;

/// <summary>
/// A column with its table. Which table or alias it is gets decided when the text is written, so the order of the calls that build a
/// query does not matter.
/// </summary>
internal sealed class ColumnFragment(SourceReference source, ColumnModel column) : SqlFragment
{
    public ColumnModel Column => column;

    internal override void WriteTo(SqlWriter writer)
    {
        writer.Write(writer.Dialect.QuoteName(source.Resolve(writer)));
        writer.Write(".");
        writer.Write(writer.Dialect.QuoteColumn(column));
    }
}
