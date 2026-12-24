// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;

namespace YAF.Orm.DatabaseTests.YafModels;

/// <summary>
/// The tables of YAF.NET 4.x in the order they are created.
/// </summary>
internal static class YafTables
{
    public static readonly Type[] InOrder =
    [
        typeof(Board),
        typeof(Rank),
        typeof(User),
        typeof(Category),
        typeof(Forum),
        typeof(Topic),
        typeof(Message),
        typeof(Thanks),
        typeof(Buddy),
        typeof(UserAlbum),
        typeof(UserAlbumImage),
        typeof(Active),
        typeof(ActiveAccess),
        typeof(Activity),
        typeof(AdminPageUserAccess),
        typeof(Group),
        typeof(BannedIP),
        typeof(BannedName),
        typeof(BannedEmail),
        typeof(BannedUserAgent),
        typeof(BannedCountry),
        typeof(CheckEmail),
        typeof(Poll),
        typeof(Choice),
        typeof(PollVote),
        typeof(AccessMask),
        typeof(ForumAccess),
        typeof(MessageHistory),
        typeof(MessageReported),
        typeof(MessageReportedAudit),
        typeof(WatchForum),
        typeof(WatchTopic),
        typeof(Attachment),
        typeof(UserGroup),
        typeof(UserForum),
        typeof(PrivateMessage),
        typeof(ReplaceWords),
        typeof(SpamWords),
        typeof(Registry),
        typeof(EventLog),
        typeof(BBCode),
        typeof(Medal),
        typeof(GroupMedal),
        typeof(UserMedal),
        typeof(Achievement),
        typeof(UserAchievement),
        typeof(Draft),
        typeof(Bookmark),
        typeof(UserWarning),
        typeof(UserNote),
        typeof(CannedReply),
        typeof(ModerationAction),
        typeof(SettingsVersion),
        typeof(SettingsChange),
        typeof(MailQueue),
        typeof(ScheduledTopic),
        typeof(TopicEvent),
        typeof(EventAttendee),
        typeof(IgnoreUser),
        typeof(TopicReadTracking),
        typeof(ForumReadTracking),
        typeof(ReputationVote),
        typeof(Tag),
        typeof(TopicTag),
        typeof(ProfileDefinition),
        typeof(ProfileCustom),
        typeof(DeviceSubscription),
        typeof(AspNetUsers),
        typeof(AspNetRoles),
        typeof(AspNetUserClaims),
        typeof(AspNetUserLogins),
        typeof(AspNetUserRoles),
        typeof(AspNetUserPasskeys)
    ];
}
