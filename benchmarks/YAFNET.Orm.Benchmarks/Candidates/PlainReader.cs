// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Data.Common;

using YAF.Orm.Sqlite;

namespace YAF.Orm.Benchmarks;

/// <summary>
/// Reads the entities by hand: typed getters, the columns by position, nothing that is not needed.
/// </summary>
/// <param name="database">The database: in SQLite, dates are texts, GUIDs are blobs and bools are numbers.</param>
internal sealed class PlainReader(BenchmarkDatabase database)
{
    private readonly bool isSqlite = database != BenchmarkDatabase.SqlServer;

    /// <summary>
    /// Gets the names of the columns in the order the methods need them.
    /// </summary>
    public static string GetColumns<T>(string? prefix = null)
    {
        return string.Join(", ", Array.ConvertAll(typeof(T).GetProperties(), property => prefix + property.Name));
    }

    public Message ReadMessage(DbDataReader reader, int start = 0)
    {
        return new Message
        {
            ID = reader.GetInt32(start),
            TopicID = reader.GetInt32(start + 1),
            MemberID = reader.IsDBNull(start + 2) ? null : reader.GetInt32(start + 2),
            Subject = reader.IsDBNull(start + 3) ? null : reader.GetString(start + 3),
            Body = reader.GetString(start + 4),
            Posted = this.ReadDate(reader, start + 5),
            Edited = reader.IsDBNull(start + 6) ? null : this.ReadDate(reader, start + 6),
            IsApproved = this.ReadBoolean(reader, start + 7),
            Flags = reader.GetInt32(start + 8),
            Rating = reader.IsDBNull(start + 9) ? null : reader.GetDouble(start + 9),
            RowKey = this.ReadGuid(reader, start + 10)
        };
    }

    public Topic ReadTopic(DbDataReader reader, int start = 0)
    {
        return new Topic
        {
            ID = reader.GetInt32(start),
            ForumID = reader.GetInt32(start + 1),
            Title = reader.GetString(start + 2),
            Views = reader.GetInt32(start + 3),
            LastPosted = reader.IsDBNull(start + 4) ? null : this.ReadDate(reader, start + 4),
            IsLocked = this.ReadBoolean(reader, start + 5)
        };
    }

    public Member ReadMember(DbDataReader reader, int start = 0)
    {
        return new Member
        {
            ID = reader.GetInt32(start),
            Name = reader.GetString(start + 1),
            Email = reader.IsDBNull(start + 2) ? null : reader.GetString(start + 2),
            Joined = this.ReadDate(reader, start + 3),
            IsActive = this.ReadBoolean(reader, start + 4),
            Points = reader.GetInt32(start + 5)
        };
    }

    public Profile ReadProfile(DbDataReader reader, int start = 0)
    {
        return new Profile
        {
            ID = reader.GetInt32(start),
            BoardID = reader.GetInt32(start + 1),
            Name = reader.GetString(start + 2),
            DisplayName = reader.GetString(start + 3),
            Email = reader.IsDBNull(start + 4) ? null : reader.GetString(start + 4),
            PasswordHash = reader.IsDBNull(start + 5) ? null : reader.GetString(start + 5),
            ProviderKey = this.ReadGuid(reader, start + 6),
            Joined = this.ReadDate(reader, start + 7),
            LastVisit = this.ReadDate(reader, start + 8),
            LastPosted = reader.IsDBNull(start + 9) ? null : this.ReadDate(reader, start + 9),
            Birthday = reader.IsDBNull(start + 10) ? null : this.ReadDate(reader, start + 10),
            TimeZone = reader.IsDBNull(start + 11) ? null : reader.GetString(start + 11),
            Culture = reader.IsDBNull(start + 12) ? null : reader.GetString(start + 12),
            Theme = reader.IsDBNull(start + 13) ? null : reader.GetString(start + 13),
            Location = reader.IsDBNull(start + 14) ? null : reader.GetString(start + 14),
            Homepage = reader.IsDBNull(start + 15) ? null : reader.GetString(start + 15),
            Occupation = reader.IsDBNull(start + 16) ? null : reader.GetString(start + 16),
            Interests = reader.IsDBNull(start + 17) ? null : reader.GetString(start + 17),
            Signature = reader.IsDBNull(start + 18) ? null : reader.GetString(start + 18),
            Avatar = reader.IsDBNull(start + 19) ? null : reader.GetString(start + 19),
            Gender = reader.GetInt32(start + 20),
            Flags = reader.GetInt32(start + 21),
            RankID = reader.GetInt32(start + 22),
            Points = reader.GetInt32(start + 23),
            PostCount = reader.GetInt32(start + 24),
            ThanksGiven = reader.GetInt32(start + 25),
            ThanksReceived = reader.GetInt32(start + 26),
            Warnings = reader.GetInt32(start + 27),
            PageSize = reader.GetInt32(start + 28),
            UnreadMessages = reader.IsDBNull(start + 29) ? null : reader.GetInt32(start + 29),
            FriendCount = reader.IsDBNull(start + 30) ? null : reader.GetInt32(start + 30),
            ActivityLevel = reader.IsDBNull(start + 31) ? null : reader.GetInt32(start + 31),
            ReferrerID = reader.IsDBNull(start + 32) ? null : reader.GetInt32(start + 32),
            Score = reader.GetDouble(start + 33),
            Rating = reader.IsDBNull(start + 34) ? null : reader.GetDouble(start + 34),
            IsActive = this.ReadBoolean(reader, start + 35),
            IsApproved = this.ReadBoolean(reader, start + 36),
            IsSuspended = this.ReadBoolean(reader, start + 37),
            IsHidden = this.ReadBoolean(reader, start + 38),
            ShowEmail = this.ReadBoolean(reader, start + 39),
            ShowSignature = this.ReadBoolean(reader, start + 40),
            NotifyByMail = this.ReadBoolean(reader, start + 41),
            NotifyReplies = this.ReadBoolean(reader, start + 42),
            DigestEnabled = reader.IsDBNull(start + 43) ? null : this.ReadBoolean(reader, start + 43),
            Suspended = reader.IsDBNull(start + 44) ? null : this.ReadDate(reader, start + 44)
        };
    }

    public DateTime ReadDate(DbDataReader reader, int ordinal)
    {
        return this.isSqlite ? SqliteDate.Parse(reader.GetString(ordinal)) : DateTime.SpecifyKind(reader.GetDateTime(ordinal), DateTimeKind.Utc);
    }

    private bool ReadBoolean(DbDataReader reader, int ordinal)
    {
        return this.isSqlite ? reader.GetInt64(ordinal) != 0 : reader.GetBoolean(ordinal);
    }

    private Guid ReadGuid(DbDataReader reader, int ordinal)
    {
        // GetBytes of Microsoft.Data.Sqlite opens a stream, GetGuid of System.Data.SQLite does not read a blob in every column
        if (database != BenchmarkDatabase.SystemDataSqlite)
        {
            return reader.GetGuid(ordinal);
        }

        var bytes = new byte[16];
        reader.GetBytes(ordinal, 0, bytes, 0, bytes.Length);

        return new Guid(bytes);
    }
}
