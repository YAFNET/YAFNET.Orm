// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Linq;

namespace YAF.Orm.Benchmarks;

/// <summary>
/// The rows of the tables. They are the same in each process.
/// </summary>
internal static class SampleRows
{
    public const int Count = 500;

    /// <summary>
    /// The first time. Its fraction can be stored in the type datetime of SQL Server.
    /// </summary>
    private static readonly DateTime Start = new(2026, 1, 1, 12, 30, 15, 120, DateTimeKind.Utc);

    /// <summary>
    /// 50 topics have 10 messages each.
    /// </summary>
    public static Message CreateMessage(int number)
    {
        return new Message
        {
            TopicID = (number % 50) + 1,
            MemberID = number % 10 == 0 ? null : (number % 40) + 1,
            Subject = number % 4 == 0 ? null : $"Subject of the message {number}",
            Body = $"This is the text of the message with the number {number}. It has some more words, like a short answer.",
            Posted = Start.AddMinutes(number),
            Edited = number % 3 == 0 ? Start.AddMinutes(number + 7) : null,
            IsApproved = number % 7 != 0,
            Flags = number % 16,
            Rating = number % 5 == 0 ? null : number / 8.0,
            RowKey = new Guid(number, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10)
        };
    }

    public static IEnumerable<Message> Messages => Enumerable.Range(1, Count).Select(CreateMessage);

    public static IEnumerable<Topic> Topics => Enumerable.Range(1, 50).Select(number => new Topic
    {
        ForumID = (number % 5) + 1,
        Title = $"Title of the topic {number}",
        Views = number * 11,
        LastPosted = number % 6 == 0 ? null : Start.AddHours(number),
        IsLocked = number % 9 == 0
    });

    public static IEnumerable<Member> Members => Enumerable.Range(1, 40).Select(number => new Member
    {
        Name = $"Member {number}",
        Email = number % 4 == 0 ? null : $"member{number}@example.com",
        Joined = Start.AddDays(-number),
        IsActive = number % 8 != 0,
        Points = number * 3
    });

    public static IEnumerable<Profile> Profiles => Enumerable.Range(1, Count).Select(number => new Profile
    {
        BoardID = number % 21,
        Name = $"Name {number}",
        DisplayName = $"DisplayName {number}",
        Email = number % 3 == 0 ? null : $"Email {number}",
        PasswordHash = number % 4 == 0 ? null : $"PasswordHash {number}",
        ProviderKey = new Guid(number, 10, 9, 8, 7, 6, 5, 4, 3, 2, 1),
        Joined = Start.AddMinutes(number * 9),
        LastVisit = Start.AddMinutes(number * 10),
        LastPosted = number % 3 == 0 ? null : Start.AddMinutes(number * 11),
        Birthday = number % 4 == 0 ? null : Start.AddMinutes(number * 12),
        TimeZone = number % 5 == 0 ? null : $"TimeZone {number}",
        Culture = number % 6 == 0 ? null : $"Culture {number}",
        Theme = number % 2 == 0 ? null : $"Theme {number}",
        Location = number % 3 == 0 ? null : $"Location {number}",
        Homepage = number % 4 == 0 ? null : $"Homepage {number}",
        Occupation = number % 5 == 0 ? null : $"Occupation {number}",
        Interests = number % 6 == 0 ? null : $"Interests {number}",
        Signature = number % 2 == 0 ? null : $"Signature {number}",
        Avatar = number % 3 == 0 ? null : $"Avatar {number}",
        Gender = number % 154,
        Flags = number % 161,
        RankID = number % 168,
        Points = number % 175,
        PostCount = number % 182,
        ThanksGiven = number % 189,
        ThanksReceived = number % 196,
        Warnings = number % 203,
        PageSize = number % 210,
        UnreadMessages = number % 3 == 0 ? null : number % 217,
        FriendCount = number % 4 == 0 ? null : number % 224,
        ActivityLevel = number % 5 == 0 ? null : number % 231,
        ReferrerID = number % 6 == 0 ? null : number % 238,
        Score = number / 4.0,
        Rating = number % 3 == 0 ? null : number / 4.0,
        IsActive = number % 3 == 0,
        IsApproved = number % 4 == 0,
        IsSuspended = number % 5 == 0,
        IsHidden = number % 6 == 0,
        ShowEmail = number % 7 == 0,
        ShowSignature = number % 2 == 0,
        NotifyByMail = number % 3 == 0,
        NotifyReplies = number % 4 == 0,
        DigestEnabled = number % 2 == 0 ? null : number % 5 == 0,
        Suspended = number % 3 == 0 ? null : Start.AddMinutes(number * 46)
    });
}
