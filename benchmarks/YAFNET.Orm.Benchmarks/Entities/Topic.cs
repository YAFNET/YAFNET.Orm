// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;

using YAF.Orm.Attributes;

namespace YAF.Orm.Benchmarks;

/// <summary>
/// The second table of the join.
/// </summary>
public class Topic
{
    [AutoIncrement]
    public int ID { get; set; }

    public int ForumID { get; set; }

    [StringLength(100)]
    [Required]
    public string Title { get; set; } = string.Empty;

    public int Views { get; set; }

    public DateTime? LastPosted { get; set; }

    public bool IsLocked { get; set; }
}
