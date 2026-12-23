// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;

using SlimRow.Attributes;

namespace SlimRow.Tests;

[Flags]
public enum UserFlags
{
    None = 0,
    Host = 1,
    Approved = 2,
    Guest = 4
}

public enum Level
{
    New,
    Member,
    Moderator
}

public interface IHaveId
{
    int ID { get; set; }
}

public class User : IHaveId
{
    [AutoIncrement]
    [Alias("UserID")]
    public int ID { get; set; }

    public int BoardID { get; set; }

    [Required]
    [StringLength(255)]
    public string Name { get; set; } = string.Empty;

    [StringLength(255)]
    public string? Email { get; set; }

    [Default(0)]
    public int Flags { get; set; }

    [Default(typeof(bool), "1")]
    public bool IsActive { get; set; }

    public bool? IsDirty { get; set; }

    public DateTime Joined { get; set; }

    public DateTime? LastVisit { get; set; }

    public Guid ProviderKey { get; set; }

    public int? RankID { get; set; }

    public decimal Points { get; set; }

    public UserFlags Rights { get; set; }

    [EnumAsText]
    [StringLength(20)]
    public Level Level { get; set; }

    [Ignore]
    public string Display { get; set; } = string.Empty;

    public bool IsHost => (this.Flags & 1) == 1;
}

public class Forum : IHaveId
{
    [AutoIncrement]
    [Alias("ForumID")]
    public int ID { get; set; }

    [References(typeof(Forum))]
    public int? ParentID { get; set; }

    [Required]
    [StringLength(50)]
    public string Name { get; set; } = string.Empty;
}

public class Topic : IHaveId
{
    [AutoIncrement]
    [Alias("TopicID")]
    public int ID { get; set; }

    [References(typeof(Forum))]
    public int ForumID { get; set; }

    [References(typeof(User))]
    public int UserID { get; set; }

    public int? PollID { get; set; }

    [Alias("Topic")]
    [StringLength(100)]
    public string? TopicName { get; set; }

    public int Views { get; set; }

    public int Flags { get; set; }

    public DateTime? LastPosted { get; set; }

    [Reference]
    public Forum? Forum { get; set; }
}

public class Message : IHaveId
{
    [AutoIncrement]
    [Alias("MessageID")]
    public int ID { get; set; }

    [References(typeof(Topic))]
    public int TopicID { get; set; }

    public int UserID { get; set; }

    [MaxText]
    public string? Text { get; set; }
}

[CompositePrimaryKey(nameof(UserID), nameof(ForumID))]
[UniqueConstraint(nameof(ForumID), nameof(AccessMaskID))]
public class UserForum
{
    [Index]
    public int UserID { get; set; }

    [Index(Unique = true)]
    public int ForumID { get; set; }

    public int AccessMaskID { get; set; }
}

[CompositePrimaryKey(nameof(UserID), nameof(RoleID))]
public class UserRole
{
    public int UserID { get; set; }

    public int RoleID { get; set; }
}
