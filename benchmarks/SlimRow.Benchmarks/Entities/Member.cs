// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;

using SlimRow.Attributes;

namespace SlimRow.Benchmarks;

/// <summary>
/// The third table of the join.
/// </summary>
public class Member
{
    [AutoIncrement]
    public int ID { get; set; }

    [StringLength(100)]
    [Required]
    public string Name { get; set; } = string.Empty;

    [StringLength(100)]
    public string? Email { get; set; }

    public DateTime Joined { get; set; }

    public bool IsActive { get; set; }

    public int Points { get; set; }
}
