// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

// The tables and views of YAF.NET 4.x, generated from its model classes: only the columns and their attributes.

#nullable disable

using System;

using SlimRow.Attributes;

namespace SlimRow.DatabaseTests.YafModels;

public class AccessMask
{
    [AutoIncrement]
    [Alias("AccessMaskID")]
    public int ID { get; set; }

    [References(typeof(Board))]
    [Required]
    public int BoardID { get; set; }

    [Required]
    [Default(0)]
    public int Flags { get; set; }

    [Required]
    [StringLength(50)]
    public string Name { get; set; }

    [Required]
    [Default(0)]
    public short SortOrder { get; set; }
}

public class Achievement
{
    [Required]
    [Index]
    public int BoardID { get; set; }

    [Alias("AchievementID")]
    [AutoIncrement]
    [PrimaryKey]
    public int ID { get; set; }

    [StringLength(100)]
    public string Name { get; set; }

    [StringLength(255)]
    public string Description { get; set; }

    [StringLength(50)]
    public string TextKey { get; set; }

    [Required]
    [StringLength(50)]
    public string Icon { get; set; }

    [Required]
    public int Type { get; set; }

    [Required]
    public int Threshold { get; set; }

    public int? ExtraType { get; set; }

    public int? ExtraThreshold { get; set; }

    [Required]
    [Default(0)]
    public int Points { get; set; }

    [Required]
    [Default(0)]
    public int Rarity { get; set; }

    [Required]
    [Default(typeof(bool), "1")]
    public bool IsActive { get; set; }
}

[CompositePrimaryKey(nameof(SessionID), nameof(BoardID))]
public class Active
{
    [References(typeof(Board))]
    [Required]
    public int BoardID { get; set; }

    [StringLength(50)]
    public string Browser { get; set; }

    public int? Flags { get; set; }

    [References(typeof(Forum))]
    public int? ForumID { get; set; }

    [StringLength(1024)]
    public string ForumPage { get; set; }

    [Required]
    [StringLength(39)]
    public string IP { get; set; }

    [Required]
    public DateTime LastActive { get; set; }

    [StringLength(500)]
    public string Referer { get; set; }

    [StringLength(500)]
    public string Path { get; set; }

    [StringLength(100)]
    public string Country { get; set; }

    [Required]
    public DateTime Login { get; set; }

    [StringLength(50)]
    public string Platform { get; set; }

    [StringLength(300)]
    public string UserAgent { get; set; }

    [Required]
    [StringLength(50)]
    public string SessionID { get; set; }

    [References(typeof(Topic))]
    public int? TopicID { get; set; }

    [References(typeof(User))]
    [Required]
    public int UserID { get; set; }
}

[CompositePrimaryKey(nameof(UserID), nameof(ForumID))]
public class ActiveAccess
{
    [Required]
    public int BoardID { get; set; }

    [Required]
    public bool DeleteAccess { get; set; }

    public bool EditAccess { get; set; }

    [Required]
    public int ForumID { get; set; }

    [Required]
    public bool IsAdmin { get; set; }

    [Required]
    public bool IsForumModerator { get; set; }

    [Required]
    [Default(typeof(bool), "1")]
    public bool IsGuestX { get; set; }

    [Required]
    public bool IsModerator { get; set; }

    public DateTime? LastActive { get; set; }

    [Required]
    public bool ModeratorAccess { get; set; }

    [Required]
    public bool PollAccess { get; set; }

    [Required]
    public bool PostAccess { get; set; }

    [Required]
    public bool PriorityAccess { get; set; }

    [Required]
    public bool ReadAccess { get; set; }

    [Required]
    public bool ReplyAccess { get; set; }

    [Required]
    public int UserID { get; set; }

    [Required]
    public bool VoteAccess { get; set; }
}

public class Activity
{
    [AutoIncrement]
    public int ID { get; set; }

    [Index]
    public int UserID { get; set; }

    public DateTime Created { get; set; }

    public int Flags { get; set; }

    [Index]
    public int? TopicID { get; set; }

    [Index]
    public int? MessageID { get; set; }

    public int? FromUserID { get; set; }

    public int? AchievementID { get; set; }

    public int? ModerationActionID { get; set; }

    [Default(typeof(bool), "0")]
    public bool Notification { get; set; }
}

[CompositePrimaryKey(nameof(UserID), nameof(PageName))]
public class AdminPageUserAccess
{
    [Required]
    [References(typeof(User))]
    public int UserID { get; set; }

    [Required]
    [StringLength(128)]
    public string PageName { get; set; }
}

public class Attachment
{
    [AutoIncrement]
    [Alias("AttachmentID")]
    public int ID { get; set; }

    [Index]
    public int MessageID { get; set; }

    [Required]
    [StringLength(255)]
    public string FileName { get; set; }

    [Required]
    public int Bytes { get; set; }

    [References(typeof(User))]
    [Index]
    [Required]
    [Default(0)]
    public int UserID { get; set; }

    [MaxText]
    public string ContentType { get; set; }

    [Required]
    public int Downloads { get; set; }

    public byte[] FileData { get; set; }
}

public class BBCode
{
    [AutoIncrement]
    [Alias("BBCodeID")]
    public int ID { get; set; }

    [References(typeof(Board))]
    [Required]
    public int BoardID { get; set; }

    [Required]
    [StringLength(255)]
    public string Name { get; set; }

    [StringLength(4000)]
    public string Description { get; set; }

    [StringLength(1000)]
    public string OnClickJS { get; set; }

    [MaxText]
    public string DisplayJS { get; set; }

    [MaxText]
    public string EditJS { get; set; }

    [MaxText]
    public string DisplayCSS { get; set; }

    [MaxText]
    public string SearchRegex { get; set; }

    [MaxText]
    public string ReplaceRegex { get; set; }

    [StringLength(1000)]
    public string Variables { get; set; }

    public bool? UseModule { get; set; }

    public bool? UseToolbar { get; set; }

    [StringLength(255)]
    public string ModuleClass { get; set; }

    [Required]
    public int ExecOrder { get; set; }
}

public class BannedCountry
{
    [AutoIncrement]
    [Alias("ID")]
    public int ID { get; set; }

    [References(typeof(Board))]
    [Required]
    public int BoardID { get; set; }

    [Required]
    [StringLength(4)]
    public string Country { get; set; }
}

[UniqueConstraint(nameof(BoardID), nameof(Mask))]
public class BannedEmail
{
    [AutoIncrement]
    [Alias("ID")]
    public int ID { get; set; }

    [References(typeof(Board))]
    [Required]
    public int BoardID { get; set; }

    [Required]
    [StringLength(255)]
    public string Mask { get; set; }

    [Required]
    public DateTime Since { get; set; }

    [StringLength(128)]
    public string Reason { get; set; }
}

[UniqueConstraint(nameof(BoardID), nameof(Mask))]
public class BannedIP
{
    [AutoIncrement]
    [Alias("ID")]
    public int ID { get; set; }

    [References(typeof(Board))]
    [Required]
    public int BoardID { get; set; }

    [Required]
    [StringLength(56)]
    public string Mask { get; set; }

    [Required]
    public DateTime Since { get; set; }

    [StringLength(128)]
    public string Reason { get; set; }

    public int? UserID { get; set; }
}

[UniqueConstraint(nameof(BoardID), nameof(Mask))]
public class BannedName
{
    [AutoIncrement]
    [Alias("ID")]
    public int ID { get; set; }

    [References(typeof(Board))]
    [Required]
    public int BoardID { get; set; }

    [Required]
    [StringLength(255)]
    public string Mask { get; set; }

    [Required]
    public DateTime Since { get; set; }

    [StringLength(128)]
    public string Reason { get; set; }
}

public class BannedUserAgent
{
    [AutoIncrement]
    [Alias("ID")]
    public int ID { get; set; }

    [References(typeof(Board))]
    [Required]
    public int BoardID { get; set; }

    [Required]
    [MaxText]
    public string UserAgent { get; set; }
}

public class Board
{
    [AutoIncrement]
    [Alias("BoardID")]
    public int ID { get; set; }

    [Required]
    [StringLength(50)]
    public string Name { get; set; }

    [StringLength(255)]
    public string Description { get; set; }
}

[UniqueConstraint(nameof(UserID), nameof(MessageID))]
public class Bookmark
{
    [AutoIncrement]
    [Alias("BookmarkID")]
    public int ID { get; set; }

    [References(typeof(User))]
    [Required]
    public int UserID { get; set; }

    [References(typeof(Message))]
    [Required]
    [Index]
    public int MessageID { get; set; }

    [StringLength(255)]
    public string Note { get; set; }

    [Required]
    public DateTime Created { get; set; }
}

[UniqueConstraint(nameof(FromUserID), nameof(ToUserID))]
public class Buddy
{
    [AutoIncrement]
    public int ID { get; set; }

    [References(typeof(User))]
    [Required]
    [Index]
    public int FromUserID { get; set; }

    [Required]
    [Index]
    public int ToUserID { get; set; }

    [Required]
    public bool Approved { get; set; }

    [Required]
    public DateTime Requested { get; set; }
}

public class CannedReply
{
    [AutoIncrement]
    [Alias("CannedReplyID")]
    public int ID { get; set; }

    [References(typeof(Board))]
    [Required]
    [Index]
    public int BoardID { get; set; }

    [Required]
    [StringLength(100)]
    public string Title { get; set; }

    [Required]
    [StringLength(4000)]
    public string Text { get; set; }
}

[UniqueConstraint(nameof(BoardID), nameof(Name))]
public class Category
{
    [AutoIncrement]
    [Alias("CategoryID")]
    public int ID { get; set; }

    [References(typeof(Board))]
    [Required]
    [Index]
    public int BoardID { get; set; }

    [Required]
    [Index]
    [StringLength(128)]
    public string Name { get; set; }

    [Required]
    public short SortOrder { get; set; }

    [StringLength(255)]
    public string CategoryImage { get; set; }

    [Required]
    [Default(1)]
    public int Flags { get; set; }
}

[UniqueConstraint(nameof(Hash))]
public class CheckEmail
{
    [AutoIncrement]
    [Alias("CheckEmailID")]
    public int ID { get; set; }

    [References(typeof(User))]
    [Required]
    public int UserID { get; set; }

    [StringLength(255)]
    public string Email { get; set; }

    [Required]
    public DateTime Created { get; set; }

    [Required]
    [Index]
    [StringLength(255)]
    public string Hash { get; set; }
}

public class Choice
{
    [AutoIncrement]
    [Alias("ChoiceID")]
    public int ID { get; set; }

    [References(typeof(Poll))]
    [Required]
    public int PollID { get; set; }

    [Alias("Choice")]
    [Required]
    [StringLength(50)]
    public string ChoiceName { get; set; }

    [Required]
    public int Votes { get; set; }

    [StringLength(255)]
    public string ObjectPath { get; set; }
}

[CompositePrimaryKey(nameof(UserID), nameof(Device))]
public class DeviceSubscription
{
    [Required]
    public string Device { get; set; }

    [Required]
    public string UserAgent { get; set; }

    [References(typeof(User))]
    [Required]
    [Index]
    public int UserID { get; set; }

    [References(typeof(Board))]
    [Required]
    [Index]
    public int BoardID { get; set; }

    [Required]
    [MaxText]
    public string EndPoint { get; set; }

    [Required]
    public string P256dh { get; set; }

    [Required]
    public string Auth { get; set; }
}

public class Draft
{
    [AutoIncrement]
    [Alias("DraftID")]
    public int ID { get; set; }

    [References(typeof(User))]
    [Required]
    [Index]
    public int UserID { get; set; }

    [References(typeof(Forum))]
    public int? ForumID { get; set; }

    [References(typeof(Topic))]
    public int? TopicID { get; set; }

    [StringLength(100)]
    public string Subject { get; set; }

    [StringLength(255)]
    public string Description { get; set; }

    [Alias("Message")]
    [MaxText]
    public string MessageText { get; set; }

    [Required]
    public DateTime Updated { get; set; }
}

[UniqueConstraint(nameof(TopicEventID), nameof(UserID))]
public class EventAttendee
{
    [AutoIncrement]
    [Alias("EventAttendeeID")]
    public int ID { get; set; }

    [References(typeof(TopicEvent))]
    [Required]
    public int TopicEventID { get; set; }

    [References(typeof(User))]
    [Required]
    [Index]
    public int UserID { get; set; }

    [Required]
    public DateTime Created { get; set; }
}

public class EventLog
{
    [AutoIncrement]
    [Alias("EventLogID")]
    public int ID { get; set; }

    [Required]
    public DateTime EventTime { get; set; }

    public int? UserID { get; set; }

    public int? BoardID { get; set; }

    [Required]
    [StringLength(50)]
    public string Source { get; set; }

    [MaxText]
    public string Description { get; set; }

    [Required]
    [Default(0)]
    public int Type { get; set; }

    [StringLength(64)]
    [Index]
    public string TraceId { get; set; }

    [Required]
    [Default(1)]
    public int Occurrences { get; set; }

    public DateTime? FirstEventTime { get; set; }
}

[UniqueConstraint(nameof(CategoryID), nameof(Name))]
public class Forum
{
    [AutoIncrement]
    [Alias("ForumID")]
    public int ID { get; set; }

    [References(typeof(Category))]
    [Required]
    [Index]
    public int CategoryID { get; set; }

    [References(typeof(Forum))]
    [Index]
    public int? ParentID { get; set; }

    [Required]
    [StringLength(50)]
    public string Name { get; set; }

    [StringLength(255)]
    public string Description { get; set; }

    [Required]
    public int SortOrder { get; set; }

    public DateTime? LastPosted { get; set; }

    public int? LastTopicID { get; set; }

    public int? LastMessageID { get; set; }

    [References(typeof(User))]
    public int? LastUserID { get; set; }

    [StringLength(255)]
    public string LastUserName { get; set; }

    [StringLength(255)]
    public string LastUserDisplayName { get; set; }

    [Required]
    public int NumTopics { get; set; }

    [Required]
    public int NumPosts { get; set; }

    [StringLength(100)]
    public string RemoteURL { get; set; }

    [Required]
    [Index]
    [Default(0)]
    public int Flags { get; set; }

    [StringLength(50)]
    public string ThemeURL { get; set; }

    [StringLength(128)]
    public string ImageURL { get; set; }

    [StringLength(255)]
    public string Styles { get; set; }

    public int? UserID { get; set; }

    public int? ModeratedPostCount { get; set; }

    [Default(typeof(bool), "0")]
    public bool IsModeratedNewTopicOnly { get; set; }

    public int? AutoLockDays { get; set; }

    public int? AutoLockSolvedDays { get; set; }

    [StringLength(255)]
    public string Versions { get; set; }
}

[CompositePrimaryKey(nameof(GroupID), nameof(ForumID))]
public class ForumAccess
{
    [References(typeof(Group))]
    [Required]
    public int GroupID { get; set; }

    [References(typeof(Forum))]
    [Required]
    [Index]
    public int ForumID { get; set; }

    [References(typeof(AccessMask))]
    [Required]
    public int AccessMaskID { get; set; }
}

[CompositePrimaryKey(nameof(UserID), nameof(ForumID))]
public class ForumReadTracking
{
    [References(typeof(User))]
    [Required]
    public int UserID { get; set; }

    [References(typeof(Forum))]
    [Required]
    public int ForumID { get; set; }

    [Required]
    public DateTime LastAccessDate { get; set; }
}

[UniqueConstraint(nameof(BoardID), nameof(Name))]
public class Group
{
    [AutoIncrement]
    [Alias("GroupID")]
    public int ID { get; set; }

    [References(typeof(Board))]
    [Required]
    public int BoardID { get; set; }

    [Required]
    [StringLength(255)]
    public string Name { get; set; }

    [Required]
    [Default(0)]
    public int Flags { get; set; }

    [Index]
    [StringLength(255)]
    public string Style { get; set; }

    [Required]
    [Index]
    [Default(0)]
    public short SortOrder { get; set; }

    [StringLength(128)]
    public string Description { get; set; }

    [Required]
    [Default(0)]
    public int UsrSigChars { get; set; }

    [StringLength(255)]
    public string UsrSigBBCodes { get; set; }

    [Required]
    [Default(0)]
    public int UsrAlbums { get; set; }

    [Required]
    [Default(0)]
    public int UsrAlbumImages { get; set; }
}

[CompositePrimaryKey(nameof(MedalID), nameof(GroupID))]
public class GroupMedal
{
    [References(typeof(Group))]
    [Required]
    public int GroupID { get; set; }

    [References(typeof(Medal))]
    [Required]
    public int MedalID { get; set; }

    [StringLength(100)]
    public string Message { get; set; }

    [Required]
    [Default(typeof(bool), "0")]
    public bool Hide { get; set; }

    [Required]
    [Default(255)]
    public byte SortOrder { get; set; }
}

public class AspNetRoles : AspNetRoles<string>
{

}

public class AspNetRoles<TKey>
{
    [StringLength(56)]
    public TKey Id { get; set; }

    [StringLength(50)]
    [Index(Unique = true)]
    [Required]
    public string Name { get; set; }
}

public class AspNetUserClaims : AspNetUserClaims<string>
{

}

public class AspNetUserClaims<TKey>
{
    [StringLength(56)]
    [ForeignKey(typeof(AspNetUsers), OnDelete = "CASCADE")]
    [Required]
    public TKey UserId { get; set; }

    public string ClaimValue { get; set; }

    public string ClaimType { get; set; }
}

public class AspNetUserLogins : AspNetUserLogins<string>
{

}

[CompositePrimaryKey(nameof(UserId), nameof(LoginProvider), nameof(ProviderKey))]
public class AspNetUserLogins<TKey>
{
    [StringLength(56)]
    [ForeignKey(typeof(AspNetUsers), OnDelete = "CASCADE")]
    [Required]
    public TKey UserId { get; set; }

    [StringLength(128)]
    [Required]
    public string LoginProvider { get; set; }

    [StringLength(128)]
    [Required]
    public string ProviderKey { get; set; }
}

public class AspNetUserPasskeys
{
    [AutoIncrement]
    [Alias("PasskeyID")]
    public int ID { get; set; }

    [StringLength(56)]
    [Index]
    [Required]
    public string UserId { get; set; }

    [StringLength(64)]
    [Index(Unique = true)]
    [Required]
    public string CredentialHash { get; set; }

    [StringLength(2048)]
    [Required]
    public string CredentialId { get; set; }

    [StringLength(255)]
    public string Name { get; set; }

    [Required]
    public DateTime Created { get; set; }

    public DateTime? LastUsed { get; set; }

    [MaxText]
    [Required]
    public string Data { get; set; }
}

public class AspNetUserRoles : AspNetUserRoles<string, string>
{

}

[CompositePrimaryKey(nameof(UserId), nameof(RoleId))]
public class AspNetUserRoles<TKey, TRoleKey>
{
    [StringLength(56)]
    [ForeignKey(typeof(AspNetUsers), OnDelete = "CASCADE")]
    [Required]
    public TKey UserId { get; set; }

    [StringLength(56)]
    [PrimaryKey]
    [ForeignKey(typeof(AspNetRoles), OnDelete = "CASCADE")]
    [Required]
    public TRoleKey RoleId { get; set; }
}

public class AspNetUsers : AspNetUsers<string>
{

}

public class AspNetUsers<TKey>
{
    [StringLength(56)]
    [Required]
    public TKey Id { get; set; }

    [StringLength(50)]
    [Index(Unique = true)]
    [Required]
    public string UserName { get; set; }

    [StringLength(100)]
    [Required]
    public string Email { get; set; }

    public bool EmailConfirmed { get; set; }

    [StringLength(100)]
    public string PasswordHash { get; set; }

    [StringLength(100)]
    public string SecurityStamp { get; set; }

    [StringLength(40)]
    public string PhoneNumber { get; set; }

    public bool PhoneNumberConfirmed { get; set; }

    public bool TwoFactorEnabled { get; set; }

    public DateTime? LockoutEndDateUtc { get; set; }

    public bool LockoutEnabled { get; set; }

    public int AccessFailedCount { get; set; }

    public Guid ApplicationId { get; set; }

    public string MobileAlias { get; set; }

    public bool IsAnonymous { get; set; }

    public DateTime? LastActivityDate { get; set; }

    public string MobilePIN { get; set; }

    public string LoweredEmail { get; set; }

    public string LoweredUserName { get; set; }

    public bool IsApproved { get; set; }

    public bool IsLockedOut { get; set; }

    public DateTime? CreateDate { get; set; }

    public DateTime? LastLoginDate { get; set; }

    public DateTime? LastPasswordChangedDate { get; set; }

    public DateTime? LastLockoutDate { get; set; }

    public int FailedPasswordAttemptCount { get; set; }

    public DateTime? FailedPasswordAttemptWindowStart { get; set; }

    public int FailedPasswordAnswerAttemptCount { get; set; }

    public DateTime? FailedPasswordAnswerAttemptWindowStart { get; set; }

    public string Comment { get; set; }

    public DateTime? Profile_Birthday { get; set; }

    [StringLength(255)]
    public string Profile_Blog { get; set; }

    public int Profile_Gender { get; set; }

    [StringLength(255)]
    public string Profile_Homepage { get; set; }

    [StringLength(4000)]
    public string Profile_Interests { get; set; }

    [StringLength(255)]
    public string Profile_Location { get; set; }

    [StringLength(2)]
    public string Profile_Country { get; set; }

    [StringLength(255)]
    public string Profile_Region { get; set; }

    [StringLength(255)]
    public string Profile_City { get; set; }

    [StringLength(400)]
    public string Profile_Occupation { get; set; }

    [StringLength(255)]
    public string Profile_RealName { get; set; }
}

public class ProfileInfo
{
    public DateTime Birthday { get; set; }

    public string Blog { get; set; }

    public int Gender { get; set; }

    public string Homepage { get; set; }

    public string Interests { get; set; }

    public string Location { get; set; }

    public string Country { get; set; }

    public string Region { get; set; }

    public string City { get; set; }

    public string Occupation { get; set; }

    public string RealName { get; set; }
}

[CompositePrimaryKey(nameof(UserID), nameof(IgnoredUserID))]
public class IgnoreUser
{
    [Required]
    public int UserID { get; set; }

    [Required]
    public int IgnoredUserID { get; set; }
}

public class MailQueue
{
    [AutoIncrement]
    [Alias("MailQueueID")]
    public int ID { get; set; }

    [Required]
    public DateTime Created { get; set; }

    [Required]
    [Index]
    [Default(0)]
    public int Status { get; set; }

    [Required]
    [Index]
    public DateTime NextAttempt { get; set; }

    public DateTime? LockedUntil { get; set; }

    [Required]
    [Default(0)]
    public int Tries { get; set; }

    [Required]
    [StringLength(255)]
    public string ToEmail { get; set; }

    [StringLength(255)]
    public string Subject { get; set; }

    [MaxText]
    public string Message { get; set; }

    [StringLength(1000)]
    public string LastError { get; set; }

    public DateTime? SentOn { get; set; }
}

public class Medal
{
    [Required]
    public int BoardID { get; set; }

    [Alias("MedalID")]
    [AutoIncrement]
    [PrimaryKey]
    public int ID { get; set; }

    [Required]
    [StringLength(100)]
    public string Name { get; set; }

    [MaxText]
    public string Description { get; set; }

    [Required]
    [StringLength(100)]
    public string Message { get; set; }

    [StringLength(50)]
    public string Category { get; set; }

    [Required]
    [StringLength(250)]
    public string MedalURL { get; set; }

    [Required]
    [Default(0)]
    public int Flags { get; set; }
}

public class Message
{
    [AutoIncrement]
    [Alias("MessageID")]
    public int ID { get; set; }

    // the copy had lost the attributes of TopicID and UserID, the schema files have the foreign keys and indexes
    [References(typeof(Topic))]
    [Index]
    public int TopicID { get; set; }

    public int? ReplyTo { get; set; }

    [Required]
    public int Position { get; set; }

    [Required]
    public int Indent { get; set; }

    [References(typeof(User))]
    [Index]
    public int UserID { get; set; }

    [StringLength(255)]
    public string UserName { get; set; }

    [Required]
    public DateTime Posted { get; set; }

    [Alias("Message")]
    [MaxText]
    public string MessageText { get; set; }

    [Required]
    [StringLength(39)]
    public string IP { get; set; }

    public DateTime? Edited { get; set; }

    [Required]
    [Default(23)]
    [Index]
    public int Flags { get; set; }

    [StringLength(100)]
    public string EditReason { get; set; }

    [Required]
    [Default(typeof(bool), "0")]
    public bool? IsModeratorChanged { get; set; }

    [StringLength(100)]
    public string DeleteReason { get; set; }

    public int? EditedBy { get; set; }

    [StringLength(255)]
    public string ExternalMessageId { get; set; }

    [StringLength(255)]
    public string UserDisplayName { get; set; }
}

[CompositePrimaryKey(nameof(MessageID), nameof(Edited))]
public class MessageHistory
{
    [References(typeof(Message))]
    [Required]
    public int MessageID { get; set; }

    [MaxText]
    public string Message { get; set; }

    [Required]
    [StringLength(39)]
    public string IP { get; set; }

    [Required]
    public DateTime Edited { get; set; }

    public int? EditedBy { get; set; }

    [StringLength(100)]
    public string EditReason { get; set; }

    [Required]
    [Default(typeof(bool), "0")]
    public bool IsModeratorChanged { get; set; }

    [Required]
    [Default(23)]
    public int Flags { get; set; }
}

public class MessageReported
{
    [Alias("MessageID")]
    [Required]
    public int ID { get; set; }

    [MaxText]
    public string Message { get; set; }

    public bool? Resolved { get; set; }

    public int? ResolvedBy { get; set; }

    public DateTime? ResolvedDate { get; set; }
}

public class MessageReportedAudit
{
    [AutoIncrement]
    public int LogID { get; set; }

    public int? UserID { get; set; }

    [References(typeof(MessageReported))]
    [Required]
    public int MessageID { get; set; }

    public DateTime? Reported { get; set; }

    [Required]
    [Default(1)]
    public int ReportedNumber { get; set; }

    [MaxText]
    public string ReportText { get; set; }
}

public class ModerationAction
{
    [AutoIncrement]
    [Alias("ModerationActionID")]
    public int ID { get; set; }

    [References(typeof(Board))]
    [Required]
    [Index]
    public int BoardID { get; set; }

    [Required]
    public int Action { get; set; }

    [Required]
    public int ModeratorID { get; set; }

    [Index]
    public int? UserID { get; set; }

    public int? ForumID { get; set; }

    public int? TopicID { get; set; }

    public int? MessageID { get; set; }

    public int? ItemID { get; set; }

    [StringLength(255)]
    public string Subject { get; set; }

    [StringLength(255)]
    public string Reason { get; set; }

    [StringLength(255)]
    public string Details { get; set; }

    [Required]
    public DateTime Created { get; set; }

    [Required]
    [Default(0)]
    public int AppealStatus { get; set; }

    [StringLength(1000)]
    public string AppealText { get; set; }

    public DateTime? Appealed { get; set; }

    public int? DecidedBy { get; set; }

    public DateTime? Decided { get; set; }

    [StringLength(1000)]
    public string Answer { get; set; }
}

public class Poll
{
    [Alias("PollID")]
    [AutoIncrement]
    public int ID { get; set; }

    [Required]
    [StringLength(256)]
    public string Question { get; set; }

    public DateTime? Closes { get; set; }

    [Required]
    [Default(1)]
    public int UserID { get; set; }

    [StringLength(255)]
    public string ObjectPath { get; set; }

    [Default(0)]
    public int Flags { get; set; }
}

public class PollVote
{
    [Alias("PollVoteID")]
    [AutoIncrement]
    public int ID { get; set; }

    [References(typeof(Poll))]
    [Required]
    [Index]
    public int PollID { get; set; }

    [Index]
    public int? UserID { get; set; }

    public int? ChoiceID { get; set; }
}

public class PrivateMessage
{
    [Alias("PMessageID")]
    [AutoIncrement]
    public int ID { get; set; }

    [References(typeof(User))]
    [Index]
    [Required]
    public int FromUserId { get; set; }

    [References(typeof(User))]
    [Index]
    [Required]
    public int ToUserId { get; set; }

    [Required]
    public DateTime Created { get; set; }

    [MaxText]
    public string Body { get; set; }

    [Required]
    [Default(23)]
    public int Flags { get; set; }
}

[CompositePrimaryKey(nameof(ProfileDefinitionID), nameof(UserID))]
public class ProfileCustom
{
    [References(typeof(ProfileDefinition))]
    [Required]
    public int ProfileDefinitionID { get; set; }

    [References(typeof(User))]
    [Required]
    public int UserID { get; set; }

    [MaxText]
    public string Value { get; set; }
}

[UniqueConstraint(nameof(ID))]
public class ProfileDefinition
{
    [Alias("ProfileDefinitionID")]
    [AutoIncrement]
    public int ID { get; set; }

    [References(typeof(Board))]
    [Required]
    public int BoardID { get; set; }

    [Required]
    public string Name { get; set; }

    [Required]
    public string DataType { get; set; }

    [Required]
    public string DefaultValue { get; set; }

    [Required]
    public bool Required { get; set; }

    [Required]
    public int Length { get; set; }

    [Required]
    [Default(0)]
    public bool ShowInUserInfo { get; set; }

    [Required]
    [Default(0)]
    public bool ShowOnRegisterPage { get; set; }

    [Required]
    [Default(2)]
    public int ViewPermission { get; set; }
}

[UniqueConstraint(nameof(BoardID), nameof(Name))]
public class Rank
{
    [AutoIncrement]
    [Alias("RankID")]
    public int ID { get; set; }

    [References(typeof(Board))]
    [Required]
    public int BoardID { get; set; }

    [Required]
    [StringLength(50)]
    public string Name { get; set; }

    public int? MinPosts { get; set; }

    [Required]
    [Default(0)]
    public int Flags { get; set; }

    [StringLength(255)]
    public string Style { get; set; }

    [Required]
    [Default(0)]
    public short SortOrder { get; set; }

    [StringLength(128)]
    public string Description { get; set; }

    [Required]
    [Default(0)]
    public int UsrSigChars { get; set; }

    [StringLength(255)]
    public string UsrSigBBCodes { get; set; }

    [Required]
    [Default(0)]
    public int UsrAlbums { get; set; }

    [Required]
    [Default(0)]
    public int UsrAlbumImages { get; set; }
}

public class Registry
{
    [AutoIncrement]
    [Alias("RegistryID")]
    public int ID { get; set; }

    [Required]
    [Index]
    [StringLength(100)]
    public string Name { get; set; }

    [MaxText]
    public string Value { get; set; }

    [References(typeof(Board))]
    [Index]
    public int? BoardID { get; set; }
}

[Alias("Replace_Words")]
public class ReplaceWords
{
    [AutoIncrement]
    public int ID { get; set; }

    [Required]
    [Default(1)]
    public int BoardID { get; set; }

    [StringLength(255)]
    public string BadWord { get; set; }

    [StringLength(255)]
    public string GoodWord { get; set; }
}

[CompositePrimaryKey(nameof(ReputationFromUserID), nameof(ReputationToUserID))]
public class ReputationVote
{
    [References(typeof(User))]
    [Required]
    public int ReputationFromUserID { get; set; }

    [References(typeof(User))]
    [Required]
    public int ReputationToUserID { get; set; }

    [Required]
    public DateTime VoteDate { get; set; }
}

public class ScheduledTopic
{
    [AutoIncrement]
    [Alias("ScheduledTopicID")]
    public int ID { get; set; }

    [References(typeof(User))]
    [Required]
    [Index]
    public int UserID { get; set; }

    [References(typeof(Forum))]
    [Required]
    public int ForumID { get; set; }

    [Required]
    [StringLength(100)]
    public string Subject { get; set; }

    [StringLength(255)]
    public string Description { get; set; }

    [StringLength(255)]
    public string Styles { get; set; }

    [Alias("Message")]
    [MaxText]
    public string MessageText { get; set; }

    [Required]
    [Default(0)]
    public short Priority { get; set; }

    public DateTime? PriorityEnd { get; set; }

    [StringLength(255)]
    public string Tags { get; set; }

    [StringLength(50)]
    public string Version { get; set; }

    [Required]
    [Default(0)]
    public bool Persistent { get; set; }

    [Required]
    [Default(0)]
    public bool Watch { get; set; }

    [StringLength(39)]
    public string IP { get; set; }

    [Required]
    [Index]
    public DateTime PublishAt { get; set; }

    [Required]
    public DateTime Created { get; set; }
}

public class SettingsChange
{
    [AutoIncrement]
    [Alias("SettingsChangeID")]
    public int ID { get; set; }

    [References(typeof(SettingsVersion))]
    [Required]
    [Index]
    public int SettingsVersionID { get; set; }

    [Required]
    [StringLength(255)]
    public string Name { get; set; }

    [Required]
    public bool IsBoard { get; set; }

    [MaxText]
    public string OldValue { get; set; }

    [MaxText]
    public string NewValue { get; set; }
}

public class SettingsVersion
{
    [AutoIncrement]
    [Alias("SettingsVersionID")]
    public int ID { get; set; }

    [References(typeof(Board))]
    [Required]
    [Index]
    public int BoardID { get; set; }

    public int? UserID { get; set; }

    [Required]
    public DateTime Created { get; set; }

    [StringLength(50)]
    public string Source { get; set; }

    public int? RevertOf { get; set; }
}

[Alias("Spam_Words")]
public class SpamWords
{
    [AutoIncrement]
    public int ID { get; set; }

    [Required]
    public int BoardID { get; set; }

    [StringLength(255)]
    public string SpamWord { get; set; }
}

[Alias("Tag")]
public class Tag
{
    [AutoIncrement]
    [Alias("TagID")]
    public int ID { get; set; }

    [References(typeof(Board))]
    [Required]
    public int BoardID { get; set; }

    [Required]
    [MaxText]
    public string TagName { get; set; }
}

public class Thanks
{
    [AutoIncrement]
    [Alias("ThanksID")]
    public int ID { get; set; }

    [References(typeof(User))]
    [Required]
    [Index]
    public int ThanksFromUserID { get; set; }

    [Required]
    [Index]
    public int ThanksToUserID { get; set; }

    [Required]
    [Index]
    public int MessageID { get; set; }

    [Required]
    public DateTime ThanksDate { get; set; }

    [Required]
    [Default(2)]
    public int Reaction { get; set; }
}

public class Topic
{
    [AutoIncrement]
    [Alias("TopicID")]
    public int ID { get; set; }

    [References(typeof(Forum))]
    [Required]
    public int ForumID { get; set; }

    [References(typeof(User))]
    [Required]
    [Index]
    public int UserID { get; set; }

    [StringLength(255)]
    public string UserName { get; set; }

    [Required]
    public DateTime Posted { get; set; }

    [Required]
    [Alias("Topic")]
    [StringLength(100)]
    public string TopicName { get; set; }

    [Required]
    public int Views { get; set; }

    [Required]
    public short Priority { get; set; }

    public int? PollID { get; set; }

    [References(typeof(Topic))]
    public int? TopicMovedID { get; set; }

    [Index]
    public DateTime? LastPosted { get; set; }

    public int? LastMessageID { get; set; }

    [References(typeof(User))]
    public int? LastUserID { get; set; }

    [StringLength(255)]
    public string LastUserName { get; set; }

    [Required]
    public int NumPosts { get; set; }

    [Required]
    [Index]
    public int Flags { get; set; }

    public int? AnswerMessageId { get; set; }

    public int? LastMessageFlags { get; set; }

    [StringLength(255)]
    public string TopicImage { get; set; }

    [StringLength(255)]
    public string Description { get; set; }

    [StringLength(255)]
    public string Status { get; set; }

    [StringLength(255)]
    public string Styles { get; set; }

    public DateTime? LinkDate { get; set; }

    public DateTime? PriorityEnd { get; set; }

    [StringLength(50)]
    public string Version { get; set; }

    [StringLength(255)]
    public string UserDisplayName { get; set; }

    [StringLength(255)]
    public string LastUserDisplayName { get; set; }
}

public class TopicEvent
{
    [AutoIncrement]
    [Alias("TopicEventID")]
    public int ID { get; set; }

    [References(typeof(Topic))]
    [Required]
    [Index(Unique = true)]
    public int TopicID { get; set; }

    [Required]
    [Index]
    public DateTime StartDate { get; set; }

    public DateTime? EndDate { get; set; }

    [Required]
    [Default(typeof(bool), "0")]
    public bool AllDay { get; set; }

    [StringLength(255)]
    public string Location { get; set; }
}

[CompositePrimaryKey(nameof(UserID), nameof(TopicID))]
public class TopicReadTracking
{
    [References(typeof(User))]
    [Required]
    public int UserID { get; set; }

    [References(typeof(Topic))]
    [Required]
    public int TopicID { get; set; }

    [Required]
    public DateTime LastAccessDate { get; set; }
}

[CompositePrimaryKey(nameof(TagID), nameof(TopicID))]
public class TopicTag
{
    [References(typeof(Tag))]
    [Required]
    public int TagID { get; set; }

    [References(typeof(Topic))]
    [Index]
    [Required]
    public int TopicID { get; set; }
}

[UniqueConstraint(nameof(BoardID), nameof(Name))]
public class User
{
    [Alias("UserID")]
    [AutoIncrement]
    public int ID { get; set; }

    [References(typeof(Board))]
    [Required]
    [Index]
    public int BoardID { get; set; }

    [StringLength(255)]
    [Index]
    public string ProviderUserKey { get; set; }

    [Required]
    [Index]
    [StringLength(255)]
    public string Name { get; set; }

    [Required]
    [Index]
    [StringLength(255)]
    [Default("")]
    public string DisplayName { get; set; }

    [StringLength(255)]
    public string Email { get; set; }

    [Required]
    [Index]
    public DateTime Joined { get; set; }

    [Required]
    public DateTime LastVisit { get; set; }

    [StringLength(39)]
    public string IP { get; set; }

    [Required]
    public int NumPosts { get; set; }

    public string TimeZone { get; set; }

    [StringLength(255)]
    public string Avatar { get; set; }

    [MaxText]
    public string Signature { get; set; }

    public byte[] AvatarImage { get; set; }

    [StringLength(50)]
    public string AvatarImageType { get; set; }

    [References(typeof(Rank))]
    [Required]
    public int RankID { get; set; }

    public DateTime? Suspended { get; set; }

    [StringLength(50)]
    public string LanguageFile { get; set; }

    [StringLength(50)]
    public string ThemeFile { get; set; }

    [Required]
    [Default(typeof(bool), "1")]
    public bool AutoWatchTopics { get; set; }

    [Required]
    [Default(typeof(bool), "0")]
    public bool DailyDigest { get; set; }

    [Required]
    [Default(typeof(bool), "1")]
    public bool Activity { get; set; }

    [Default(10)]
    public int? NotificationType { get; set; }

    [Required]
    [Default(0)]
    public int Flags { get; set; }

    [Required]
    [Default(0)]
    public int BlockFlags { get; set; }

    [Required]
    [Default(1)]
    public int Points { get; set; }

    [StringLength(10)]
    public string Culture { get; set; }

    [Index]
    [StringLength(510)]
    public string UserStyle { get; set; }

    [MaxText]
    public string SuspendedReason { get; set; }

    [Required]
    [Default(0)]
    public int SuspendedBy { get; set; }

    [Required]
    [Default(5)]
    public int PageSize { get; set; }
}

[CompositePrimaryKey(nameof(AchievementID), nameof(UserID))]
public class UserAchievement
{
    [References(typeof(User))]
    [Required]
    [Index]
    public int UserID { get; set; }

    [References(typeof(Achievement))]
    [Required]
    public int AchievementID { get; set; }

    [Required]
    public DateTime DateAwarded { get; set; }

    [Required]
    [Default(typeof(bool), "0")]
    public bool Seen { get; set; }

    [Required]
    [Default(typeof(bool), "0")]
    public bool Featured { get; set; }
}

public class UserAlbum
{
    [Alias("AlbumID")]
    [AutoIncrement]
    [Index]
    public int ID { get; set; }

    [Required]
    public int UserID { get; set; }

    [StringLength(255)]
    public string Title { get; set; }

    public int? CoverImageID { get; set; }

    [Required]
    public DateTime Updated { get; set; }
}

public class UserAlbumImage
{
    [Alias("ImageID")]
    [AutoIncrement]
    public int ID { get; set; }

    [References(typeof(UserAlbum))]
    [Required]
    public int AlbumID { get; set; }

    [StringLength(255)]
    public string Caption { get; set; }

    [Required]
    [StringLength(255)]
    public string FileName { get; set; }

    [Required]
    public int Bytes { get; set; }

    [StringLength(50)]
    public string ContentType { get; set; }

    [Required]
    public DateTime Uploaded { get; set; }

    [Required]
    public int Downloads { get; set; }
}

[CompositePrimaryKey(nameof(UserID), nameof(ForumID))]
public class UserForum
{
    [References(typeof(User))]
    [Required]
    public int UserID { get; set; }

    [References(typeof(Forum))]
    [Required]
    public int ForumID { get; set; }

    [References(typeof(AccessMask))]
    [Required]
    public int AccessMaskID { get; set; }

    [Required]
    public DateTime Invited { get; set; }

    [Required]
    public bool Accepted { get; set; }
}

[CompositePrimaryKey(nameof(UserID), nameof(GroupID))]
public class UserGroup
{
    [References(typeof(User))]
    [Required]
    public int UserID { get; set; }

    [References(typeof(Group))]
    [Required]
    public int GroupID { get; set; }
}

[CompositePrimaryKey(nameof(MedalID), nameof(UserID))]
public class UserMedal
{
    [References(typeof(User))]
    [Required]
    public int UserID { get; set; }

    [References(typeof(Medal))]
    [Required]
    public int MedalID { get; set; }

    [StringLength(100)]
    public string Message { get; set; }

    [Required]
    [Default(typeof(bool), "0")]
    public bool Hide { get; set; }

    [Required]
    [Default(255)]
    public byte SortOrder { get; set; }

    [Required]
    public DateTime DateAwarded { get; set; }
}

public class UserNote
{
    [AutoIncrement]
    [Alias("UserNoteID")]
    public int ID { get; set; }

    [References(typeof(User))]
    [Required]
    [Index]
    public int UserID { get; set; }

    [Required]
    public int AuthorID { get; set; }

    [Required]
    [StringLength(1000)]
    public string Note { get; set; }

    [Required]
    public DateTime Created { get; set; }
}

public class UserWarning
{
    [AutoIncrement]
    [Alias("UserWarningID")]
    public int ID { get; set; }

    [References(typeof(User))]
    [Required]
    [Index]
    public int UserID { get; set; }

    [Index]
    public int? MessageID { get; set; }

    [Required]
    public int WarnedBy { get; set; }

    [Required]
    [StringLength(255)]
    public string Reason { get; set; }

    [Required]
    public int Points { get; set; }

    [Required]
    public DateTime Created { get; set; }

    public DateTime? Expires { get; set; }
}

[UniqueConstraint(nameof(ForumID), nameof(UserID))]
public class WatchForum
{
    [Alias("WatchForumID")]
    [AutoIncrement]
    public int ID { get; set; }

    [References(typeof(Forum))]
    [Required]
    public int ForumID { get; set; }

    [References(typeof(User))]
    [Required]
    public int UserID { get; set; }

    [Required]
    public DateTime Created { get; set; }
}

[UniqueConstraint(nameof(TopicID), nameof(UserID))]
public class WatchTopic
{
    [AutoIncrement]
    [Alias("WatchTopicID")]
    public int ID { get; set; }

    [References(typeof(Topic))]
    [Required]
    public int TopicID { get; set; }

    [References(typeof(User))]
    [Required]
    public int UserID { get; set; }

    [Required]
    public DateTime Created { get; set; }
}

[Alias("vaccess")]
public class VAccess
{
    [Required]
    public int UserID { get; set; }

    public int ForumID { get; set; }

    public int? IsAdmin { get; set; }

    public int? IsForumModerator { get; set; }

    public int? IsModerator { get; set; }

    public int? ReadAccess { get; set; }

    public int? PostAccess { get; set; }

    public int? ReplyAccess { get; set; }

    public int? PriorityAccess { get; set; }

    public int? PollAccess { get; set; }

    public int? VoteAccess { get; set; }

    public int? ModeratorAccess { get; set; }

    public int? EditAccess { get; set; }

    public int? DeleteAccess { get; set; }
}

[Alias("vaccess_group")]
public class VaccessGroup
{
    [References(typeof(Board))]
    [Required]
    public int BoardID { get; set; }

    [Required]
    public int UserID { get; set; }

    [Required]
    public int ForumID { get; set; }

    [Required]
    public int AccessMaskID { get; set; }

    [Required]
    public int GroupID { get; set; }

    public int? ReadAccess { get; set; }

    public int? PostAccess { get; set; }

    public int? ReplyAccess { get; set; }

    public int? PriorityAccess { get; set; }

    public int? PollAccess { get; set; }

    public int? VoteAccess { get; set; }

    public int? ModeratorAccess { get; set; }

    public int? EditAccess { get; set; }

    public int? DeleteAccess { get; set; }

    public int? AdminGroup { get; set; }
}

[Alias("vaccess_null")]
public class VaccessNull
{
    [Required]
    public int UserID { get; set; }

    [Required]
    public int ForumID { get; set; }

    [Required]
    public int AccessMaskID { get; set; }

    public int? GroupID { get; set; }

    public int? ReadAccess { get; set; }

    public int? PostAccess { get; set; }

    public int? ReplyAccess { get; set; }

    public int? PriorityAccess { get; set; }

    public int? PollAccess { get; set; }

    public int? VoteAccess { get; set; }

    public int? ModeratorAccess { get; set; }

    public int? EditAccess { get; set; }

    public int? DeleteAccess { get; set; }

    public int? AdminGroup { get; set; }
}

[Alias("vaccess_user")]
public class VaccessUser
{
    [AutoIncrement]
    public int UserID { get; set; }

    public int? ForumID { get; set; }

    public int? AccessMaskID { get; set; }

    public int? GroupID { get; set; }

    public int? ReadAccess { get; set; }

    public int? PostAccess { get; set; }

    public int? ReplyAccess { get; set; }

    public int? PriorityAccess { get; set; }

    public int? PollAccess { get; set; }

    public int? VoteAccess { get; set; }

    public int? ModeratorAccess { get; set; }

    public int? EditAccess { get; set; }

    public int? DeleteAccess { get; set; }

    public int? AdminGroup { get; set; }
}

[Alias("vaccessfull")]
public class VAccessFull
{
    [Required]
    public int UserID { get; set; }

    public int? ForumID { get; set; }

    public int? ReadAccess { get; set; }

    public int? PostAccess { get; set; }

    public int? ReplyAccess { get; set; }

    public int? PriorityAccess { get; set; }

    public int? PollAccess { get; set; }

    public int? VoteAccess { get; set; }

    public int? ModeratorAccess { get; set; }

    public int? EditAccess { get; set; }

    public int? DeleteAccess { get; set; }

    public int? AdminGroup { get; set; }
}
