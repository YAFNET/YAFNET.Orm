// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;

using YAF.Orm.Attributes;

namespace YAF.Orm.Tests;

public class Owner
{
    [AutoIncrement]
    [Alias("OwnerID")]
    public int ID { get; set; }

    [Required]
    [StringLength(50)]
    public string Name { get; set; } = string.Empty;
}

/// <summary>
/// A table with each type of column and each type of constraint.
/// </summary>
[UniqueConstraint(nameof(OwnerID), nameof(Name))]
public class Item
{
    [AutoIncrement]
    [Alias("ItemID")]
    public int ID { get; set; }

    [References(typeof(Owner))]
    [Index]
    public int OwnerID { get; set; }

    [Required]
    [StringLength(50)]
    public string Name { get; set; } = string.Empty;

    [StringLength(100)]
    public string? Note { get; set; }

    [MaxText]
    public string? Text { get; set; }

    public string? Other { get; set; }

    [Default(5)]
    public int Points { get; set; }

    [Default(typeof(bool), "1")]
    public bool IsOn { get; set; }

    public bool? IsOpen { get; set; }

    public DateTime Created { get; set; }

    public DateTime? Changed { get; set; }

    public Guid? Key { get; set; }

    public byte[]? Data { get; set; }

    public decimal? Price { get; set; }

    public double? Rate { get; set; }

    public long? Size { get; set; }

    public short Small { get; set; }

    [Index(Unique = true)]
    [Required]
    [StringLength(20)]
    [Default("it's")]
    public string Code { get; set; } = string.Empty;

    [Required]
    [StringLength(20)]
    [Default("")]
    public string Title { get; set; } = string.Empty;
}

public class WithDefault
{
    [AutoIncrement]
    public int ID { get; set; }

    [Default(5)]
    public int? Number { get; set; }

    [Default("a")]
    [StringLength(20)]
    public string? Text { get; set; }
}

[CompositePrimaryKey(nameof(ItemID), nameof(OwnerID))]
public class ItemLink
{
    [ForeignKey(typeof(Item), OnDelete = "CASCADE")]
    public int ItemID { get; set; }

    [References(typeof(Owner))]
    public int OwnerID { get; set; }

    [Index]
    public int Position { get; set; }
}
