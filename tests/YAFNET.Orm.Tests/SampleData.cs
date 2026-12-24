// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;

namespace YAF.Orm.Tests;

/// <summary>
/// Users without NULL, and conditions that have to find the same users in a database as in a list. The dates have the precision of the
/// database.
/// </summary>
internal static class SampleData
{
    public static readonly DateTime Start = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    public static List<User> CreateUsers(Func<DateTime, DateTime> round)
    {
        return
        [
            .. Enumerable.Range(1, 40).Select(i => new User
            {
                ID = i,
                BoardID = (i % 3) + 1,
                Name = "User" + i,
                Email = i + "@example.com",
                Flags = i % 16,
                IsActive = i % 2 == 0,
                IsDirty = i % 5 == 0,
                Joined = round(Start.AddHours(i).AddTicks(i)),
                LastVisit = Start.AddDays(i),
                ProviderKey = new Guid(i, 0, 0, new byte[8]),
                RankID = i % 4,
                Points = i / 4m,
                Rights = (UserFlags)(i % 8),
                Level = (Level)(i % 3)
            })
        ];
    }

    public static Expression<Func<User, bool>>[] CreateConditions(Func<DateTime, DateTime> round)
    {
        var zero = 0;
        var ids = new List<int> { 3, 5, 99 };
        int?[] ranks = [1, null];
        var date = round(Start.AddHours(7).AddTicks(7));
        var end = round(Start.AddHours(9).AddTicks(5));
        var key = new Guid(9, 0, 0, new byte[8]);

        return
        [
            x => x.ID == 5,
            x => x.ID != 5 && x.ID < 10,
            x => x.IsActive,
            x => !x.IsActive && x.ID > 20,
            x => x.IsActive == false || x.IsDirty == true,
            x => x.IsActive != x.IsDirty!.Value,
            x => x.IsActive ^ x.ID > 10,
            x => (x.Flags & 4) == 4,
            x => (x.Flags & 4) != 4 && (x.Flags | 1) == 3,
            x => (x.Flags ^ 5) == 1,
            x => (x.Flags & ~5) == 0,
            x => (x.Flags + 1 & 4) == 4,
            x => (x.Flags & 4) + 1 == 5,
            x => (x.Flags & 1) == 1 == x.IsActive,
            x => x.ID - (x.BoardID - 1) == 4,
            x => x.ID - x.BoardID - 1 == 4,
            x => x.ID * (x.ID / 4) == 60,
            x => x.ID / 4 * 4 == x.ID,
            x => x.ID % 7 == 3,
            x => 100 / (x.ID * 2) == 5,
            x => -x.ID + 10 > 3,
            x => x.ID - -x.BoardID > 40,
            x => (double)x.ID / 8 == 2.5,
            x => x.Points > 2.25m && x.Points <= 3m,
            x => x.Points == 5,
            x => x.ID == 1 || x.ID == 2 && x.BoardID == 3,
            x => (x.ID == 1 || x.ID == 2) && x.BoardID == 3,
            x => !(x.ID > 5 || x.IsActive),
            x => (x.ID > 20 ? x.BoardID : x.ID) == 2,
            x => x.BoardID == 2 && (x.ID > 20 ? x.IsActive : x.ID == 1),
            x => ids.Contains(x.ID),
            x => !ids.Contains(x.ID) && x.ID < 8,
            x => ranks.Contains(x.RankID),
            x => !ranks.Contains(x.RankID),
            x => (x.RankID ?? 0) == zero,
            x => x.RankID.GetValueOrDefault() == 2,
            x => x.RankID.HasValue && x.RankID.Value > 2,
            x => x.Joined == date,
            x => x.Joined > date && x.Joined <= end,
            x => x.ProviderKey == key,
            x => x.Rights == UserFlags.Guest,
            x => (x.Rights & UserFlags.Host) == UserFlags.Host,
            x => x.Level == Level.Moderator,
            x => x.Level != Level.New && x.ID < 10,
            x => x.Name == "User5",
            x => x.Name.StartsWith("User1"),
            x => x.Name.EndsWith("7"),
            x => x.Email!.Contains("3@"),
            x => x.Email!.StartsWith(x.Name.Substring(4)),
            x => x.Name.Length == 5,
            x => x.Name.Substring(4, 1) == "3",
            x => x.Name.ToUpper() == "user8".ToUpper(),
            x => x.Name + ":" + x.Email == "User9:9@example.com",
            x => string.IsNullOrEmpty(x.Email) || x.ID == 4,
            x => x.ID == zero || zero == 1
        ];
    }
}
