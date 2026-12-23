// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Concurrent;
using System.Data.Common;
using System.Threading;

namespace SlimRow.Reading;

/// <summary>
/// The row readers of a dialect. Each one is compiled once per type and column layout, also if several threads need it at the same time.
/// </summary>
internal sealed class RowReaderCache
{
    private readonly ConcurrentDictionary<RowLayout, Lazy<object>> readers = new();

    /// <summary>
    /// Gets the reader for the columns of a result. Without columns it throws, unless the shape allows this.
    /// </summary>
    public RowReader<T> Get<T>(Dialect dialect, DbDataReader reader, RowShape shape, string[]? names)
    {
        if (reader.FieldCount == 0)
        {
            return shape == RowShape.FirstColumnsIfAny
                ? RowReader<T>.WithoutColumns
                : throw new InvalidOperationException("The statement returns no columns. Use Execute for a statement without a result.");
        }

        if (shape == RowShape.FirstColumnsIfAny)
        {
            shape = RowShape.FirstColumns;
        }

        var layout = RowLayout.Read(dialect, reader, typeof(T), shape, names);

        if (!this.readers.TryGetValue(layout, out var known))
        {
            known = this.readers.GetOrAdd(
                layout,
                key => new Lazy<object>(() => new RowReaderCompiler(dialect, key).Compile<T>(), LazyThreadSafetyMode.ExecutionAndPublication));
        }

        return (RowReader<T>)known.Value;
    }
}
