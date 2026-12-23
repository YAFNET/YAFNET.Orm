// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;

using SlimRow.Attributes;

namespace SlimRow.Benchmarks;

/// <summary>
/// An entity with columns of all usual types, some of them NULL.
/// </summary>
public class Message
{
    [AutoIncrement]
    public int ID { get; set; }

    [Index]
    public int TopicID { get; set; }

    public int? MemberID { get; set; }

    [StringLength(100)]
    public string? Subject { get; set; }

    [MaxText]
    [Required]
    public string Body { get; set; } = string.Empty;

    public DateTime Posted { get; set; }

    public DateTime? Edited { get; set; }

    public bool IsApproved { get; set; }

    public int Flags { get; set; }

    public double? Rating { get; set; }

    public Guid RowKey { get; set; }
}
