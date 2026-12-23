// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;

namespace SlimRow.Benchmarks;

/// <summary>
/// The class for the projection, it is no table.
/// </summary>
public class MessageLine
{
    public int ID { get; set; }

    public string? Subject { get; set; }

    public DateTime Posted { get; set; }

    public string? Author { get; set; }

    public int Views { get; set; }
}
