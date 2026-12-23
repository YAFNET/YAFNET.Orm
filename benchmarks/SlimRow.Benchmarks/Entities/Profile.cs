// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;

using SlimRow.Attributes;

namespace SlimRow.Benchmarks;

/// <summary>
/// An entity with 45 columns.
/// </summary>
public class Profile
{
    [AutoIncrement]
    public int ID { get; set; }

    public int BoardID { get; set; }

    [StringLength(255)]
    [Required]
    public string Name { get; set; } = string.Empty;

    [StringLength(255)]
    [Required]
    public string DisplayName { get; set; } = string.Empty;

    [StringLength(255)]
    public string? Email { get; set; }

    [StringLength(255)]
    public string? PasswordHash { get; set; }

    public Guid ProviderKey { get; set; }

    public DateTime Joined { get; set; }

    public DateTime LastVisit { get; set; }

    public DateTime? LastPosted { get; set; }

    public DateTime? Birthday { get; set; }

    [StringLength(255)]
    public string? TimeZone { get; set; }

    [StringLength(255)]
    public string? Culture { get; set; }

    [StringLength(255)]
    public string? Theme { get; set; }

    [StringLength(255)]
    public string? Location { get; set; }

    [StringLength(255)]
    public string? Homepage { get; set; }

    [StringLength(255)]
    public string? Occupation { get; set; }

    [StringLength(255)]
    public string? Interests { get; set; }

    [StringLength(255)]
    public string? Signature { get; set; }

    [StringLength(255)]
    public string? Avatar { get; set; }

    public int Gender { get; set; }

    public int Flags { get; set; }

    public int RankID { get; set; }

    public int Points { get; set; }

    public int PostCount { get; set; }

    public int ThanksGiven { get; set; }

    public int ThanksReceived { get; set; }

    public int Warnings { get; set; }

    public int PageSize { get; set; }

    public int? UnreadMessages { get; set; }

    public int? FriendCount { get; set; }

    public int? ActivityLevel { get; set; }

    public int? ReferrerID { get; set; }

    public double Score { get; set; }

    public double? Rating { get; set; }

    public bool IsActive { get; set; }

    public bool IsApproved { get; set; }

    public bool IsSuspended { get; set; }

    public bool IsHidden { get; set; }

    public bool ShowEmail { get; set; }

    public bool ShowSignature { get; set; }

    public bool NotifyByMail { get; set; }

    public bool NotifyReplies { get; set; }

    public bool? DigestEnabled { get; set; }

    public DateTime? Suspended { get; set; }
}
