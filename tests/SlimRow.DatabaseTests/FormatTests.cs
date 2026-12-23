// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Linq;

using NUnit.Framework;

using SlimRow.Attributes;

namespace SlimRow.Tests;

/// <summary>
/// The values in the columns of the servers, written and read.
/// </summary>
[TestFixtureSource(typeof(Drivers), nameof(Drivers.Fixtures))]
public class FormatTests(TestDriver driver) : DatabaseTest(driver)
{
    private static readonly DateTime Date = new DateTime(2026, 12, 2, 5, 28, 40, DateTimeKind.Utc).AddTicks(9789999);

    private static readonly Guid Key = new("01234567-89ab-cdef-0123-456789abcdef");

    private User CreateUser()
    {
        return new User
        {
            Name = "it's Ärger 😀 İı 漢字",
            IsActive = true,
            Joined = this.Driver.Round(Date),
            ProviderKey = Key,
            Points = 1.25m,
            Rights = UserFlags.Guest,
            Level = Level.Moderator
        };
    }

    private static Attachment CreateAttachment()
    {
        return new Attachment
        {
            FileData = [.. Enumerable.Range(0, 60000).Select(i => (byte)i)],
            FileKey = Key,
            Size = 0.1,
            Bytes = long.MaxValue,
            Small = short.MinValue,
            Tiny = byte.MaxValue,
            Level = Level.Member,
            Rights = UserFlags.Host | UserFlags.Guest
        };
    }

    /// <summary>
    /// The values are read without the library.
    /// </summary>
    [TestCase(false)]
    [TestCase(true)]
    public void Another_Program_Reads_The_Values(bool isBulk)
    {
        var user = this.CreateUser();
        user.Joined = Date;

        if (isBulk)
        {
            this.Db.BulkInsert([user]);
            this.Db.BulkInsert([CreateAttachment()]);
        }
        else
        {
            this.Db.Insert(user);
            this.Db.Insert(CreateAttachment());
        }

        var row = this.ReadRaw(this.Quote("SELECT Name, IsActive, IsDirty, Joined, ProviderKey, Points, Rights, Level FROM yaf_User"));
        var file = this.ReadRaw(this.Quote("SELECT FileData, FileKey, Size, Bytes, Small, Tiny, Level, Rights FROM yaf_Attachment"));

        Assert.Multiple(() =>
        {
            Assert.That(row, Is.EqualTo(new object?[] { user.Name, true, null, this.Driver.Round(Date), Key, 1.25m, 4, "Moderator" }));
            Assert.That(file, Is.EqualTo(new object[] { CreateAttachment().FileData!, Key, 0.1, long.MaxValue, -32768, 255, "Member", 5 }));
        });
    }

    [Test]
    public void All_Types_Are_Read_Back()
    {
        var attachment = CreateAttachment();
        attachment.ID = (int)this.Db.Insert(attachment, true);
        var empty = new Attachment { FileData = [] };
        empty.ID = (int)this.Db.Insert(empty, true);
        var user = this.CreateUser();
        user.ID = (int)this.Db.Insert(user, true);

        Assert.Multiple(() =>
        {
            Assert.That(this.Db.Select(this.Db.From<Attachment>().OrderBy(x => x.ID)), Is.EqualTo(new[] { attachment, empty }).UsingPropertiesComparer());
            Assert.That(this.Db.Single<User>(), Is.EqualTo(user).UsingPropertiesComparer());
            Assert.That(this.Db.Single<User>()!.Joined.Kind, Is.EqualTo(DateTimeKind.Utc));
        });
    }

    /// <summary>
    /// The value is a parameter, a part of the SQL text and a value of the database, and is the same each time.
    /// </summary>
    [TestCase("2026-12-02 05:28:40.9789999")]
    [TestCase("2026-12-02 05:28:40.0019999")]
    [TestCase("2026-12-02 05:28:59.9999999")]
    [TestCase("1753-01-01 00:00:00")]
    [TestCase("2024-02-29 23:59:59")]
    [TestCase("9999-12-31 23:59:59")]
    public void Dates_As_Parameter_And_Text(string text)
    {
        var date = DateTime.SpecifyKind(DateTime.Parse(text, System.Globalization.CultureInfo.InvariantCulture), DateTimeKind.Utc);
        var user = NewUser("a");
        user.Joined = date;
        this.Db.Insert(user);
        this.Db.Execute(this.Quote("UPDATE yaf_User SET LastVisit = " + this.Db.Dialect.QuoteValue(date)));

        var row = this.Db.Single<User>(x => x.Joined == date && x.LastVisit == date);
        var inline = this.Db.Single<User>(this.Db.From<User>().Where(x => x.Joined == date && x.LastVisit == date).ToInlineSql());

        Assert.Multiple(() =>
        {
            Assert.That(row, Is.Not.Null);
            Assert.That(inline, Is.Not.Null);
            Assert.That((row?.Joined, row?.LastVisit), Is.EqualTo((this.Driver.Round(date), this.Driver.Round(date))));
        });
    }

    [Test]
    public void Kinds_Of_Dates()
    {
        var date = this.Driver.Round(Date);
        DateTime[] dates = [date, date.ToLocalTime(), DateTime.SpecifyKind(date, DateTimeKind.Unspecified)];
        var users = dates.Select(value => new User { Name = value.Kind.ToString(), Joined = value, LastVisit = value }).ToList();
        this.Db.InsertAll(users);
        this.Db.BulkInsert(users);
        this.Db.UpdateOnly(() => new User { LastVisit = dates[1] }, x => x.ID == 1);
        this.Db.Execute(this.Quote("UPDATE yaf_User SET LastVisit = @date WHERE UserID = 2"), new { date = new DateTimeOffset(date).ToOffset(TimeSpan.FromHours(5)) });

        var rows = this.Db.Select<User>();

        Assert.Multiple(() =>
        {
            Assert.That(rows, Has.Count.EqualTo(6));
            Assert.That(rows.Select(x => x.Joined), Has.All.EqualTo(date));
            Assert.That(rows.Select(x => x.LastVisit), Has.All.EqualTo(date));
            Assert.That(rows.Select(x => x.Joined.Kind).Concat(rows.Select(x => x.LastVisit!.Value.Kind)), Has.All.EqualTo(DateTimeKind.Utc));
            Assert.That(this.Db.Count<User>(x => x.Joined == dates[2] && x.LastVisit == dates[1]), Is.EqualTo(6));
            Assert.That(this.Db.Scalar<DateTimeOffset>(this.Quote("SELECT Joined FROM yaf_User")), Is.EqualTo(new DateTimeOffset(date)));
            Assert.That(((DateTime)this.Db.Scalar<object>(this.Quote("SELECT Joined FROM yaf_User"))!).Kind, Is.EqualTo(DateTimeKind.Utc));
        });
    }

    [TestCase(4000)]
    [TestCase(4001)]
    [TestCase(500000)]
    public void Long_Texts(int length)
    {
        var text = string.Concat(Enumerable.Repeat("Ä😀'\\\r\n", (length / 7) + 1)).Substring(0, length);
        this.Db.InsertAll([new Message { Text = text }, new Message { Text = string.Empty }, new Message()]);

        Assert.Multiple(() =>
        {
            Assert.That(this.Db.Select(this.Db.From<Message>().OrderBy(x => x.ID)).Select(x => x.Text), Is.EqualTo(new[] { text, string.Empty, null }));
            Assert.That(this.Db.Column<int>(this.Db.From<Message>().Where(x => x.Text == text).Select(x => x.ID)), Is.EqualTo(new[] { 1 }));
            Assert.That(this.Db.Column<int>(this.Db.From<Message>().Where(x => x.Text == text).Select(x => x.ID).ToInlineSql()), Is.EqualTo(new[] { 1 }));
        });
    }

    /// <summary>
    /// SQL Server takes a backslash at the end of a line as the sign that the literal goes on in the next one.
    /// </summary>
    [TestCase("a\\\r\nb")]
    [TestCase("a\\\nb")]
    [TestCase("a\\\rb")]
    [TestCase("a\\\r\r\nb\\\r")]
    [TestCase("a\\\\\r\n\r\nb")]
    [TestCase("a\\\n\\\n\\")]
    [TestCase("\\\r\n'\\\n'")]
    public void A_Backslash_Before_A_Line_Break(string text)
    {
        this.Db.Insert(new Message { Text = text });
        var query = this.Db.From<Message>().Where(x => x.Text == text).Select(x => x.ID);

        Assert.That(this.Db.Scalar<string>("SELECT " + this.Db.Dialect.QuoteValue(text)), Is.EqualTo(text));
        Assert.That(this.Db.Column<int>(query), Is.EqualTo(new[] { 1 }));
        Assert.That(this.Db.Column<int>(query.ToInlineSql()), Is.EqualTo(new[] { 1 }));
    }

    [Test]
    public void Guids()
    {
        this.Db.Insert(this.CreateUser());
        var column = this.Quote("SELECT ProviderKey FROM yaf_User");

        Assert.Multiple(() =>
        {
            Assert.That(this.Db.Scalar<Guid>(column), Is.EqualTo(Key));
            Assert.That(this.Db.Scalar<string>(column), Is.EqualTo(Key.ToString()));
            Assert.That(this.Db.Scalar<object>(column), Is.EqualTo(Key));
            Assert.That(this.Db.Count<User>(x => x.ProviderKey == Key), Is.EqualTo(1));
            Assert.That(this.Db.Scalar<int>(this.Quote("SELECT COUNT(*) FROM yaf_User WHERE ProviderKey = ") + this.Db.Dialect.QuoteValue(Key)), Is.EqualTo(1));
            Assert.That(this.Db.Execute(this.Quote("DELETE FROM yaf_User WHERE ProviderKey = @key"), new { key = Key }), Is.EqualTo(1));
        });
    }

    /// <summary>
    /// COUNT, SUM and MAX of a view have 64 bits or are decimal.
    /// </summary>
    [Test]
    public void Numbers_Of_A_View()
    {
        this.AddUsers();
        var large = this.Db.Dialect.Kind == DatabaseKind.MySql ? "SIGNED" : "BIGINT";
        this.Db.Execute(this.Quote(
            $"""
             CREATE VIEW yaf_UserView AS
               SELECT BoardID, COUNT(*) AS Members, CAST(MAX(Flags) AS {large}) AS Flags, SUM(RankID) AS Ranks FROM yaf_User GROUP BY BoardID
             """));

        var rows = this.Db.Select(this.Db.From<UserView>().Where(x => x.Flags == 15).OrderBy(x => x.BoardID));
        var expected = this.CreateUsers()
            .GroupBy(x => x.BoardID)
            .OrderBy(x => x.Key)
            .Select(x => new UserView
            {
                BoardID = x.Key,
                Members = x.Count(),
                Flags = x.Max(user => user.Flags),
                Ranks = x.Sum(user => user.RankID!.Value)
            })
            .Where(x => x.Flags == 15)
            .ToList();

        Assert.That(expected, Has.Count.EqualTo(2));
        Assert.That(rows, Is.EqualTo(expected).UsingPropertiesComparer());
        Assert.That(this.Db.Column<bool>(this.Db.From<UserView>().Select(x => x.Flags)), Is.EqualTo(new[] { true, true, true }));
    }

    [Test]
    public void Numbers_Are_Converted_And_Checked()
    {
        Assert.Multiple(() =>
        {
            Assert.That(this.Db.Scalar<int>("SELECT -2.9"), Is.EqualTo(-2), "a fraction is cut off like in C#");
            Assert.That(this.Db.Scalar<double>("SELECT 5"), Is.EqualTo(5d));
            Assert.That(this.Db.Scalar<float>("SELECT 0.5"), Is.EqualTo(0.5f));
            Assert.That(this.Db.Scalar<decimal>("SELECT 0.1"), Is.EqualTo(0.1m));
            Assert.That(this.Db.Scalar<bool>("SELECT 4 & 6"), Is.True);
            Assert.That(this.Db.Scalar<bool>("SELECT 4 & 3"), Is.False);
            Assert.That(this.Db.Scalar<char>("SELECT 'x'"), Is.EqualTo('x'));
            Assert.That(this.Db.Scalar<Level>("SELECT 2"), Is.EqualTo(Level.Moderator));
            Assert.That(this.Db.Scalar<Level?>("SELECT 'Member'"), Is.EqualTo(Level.Member));
            Assert.That(this.Db.Scalar<Guid>("SELECT '01234567-89ab-cdef-0123-456789abcdef'"), Is.EqualTo(Key));
            Assert.That(() => this.Db.Scalar<int>("SELECT 5000000000 AS n"), Throws.TypeOf<OverflowException>().With.Message.Contains("'n'"));
            Assert.That(() => this.Db.Scalar<short>("SELECT 32768"), Throws.TypeOf<OverflowException>());
            Assert.That(() => this.Db.Scalar<byte>("SELECT -1"), Throws.TypeOf<OverflowException>());
            Assert.That(() => this.Db.Scalar<int>("SELECT 'abc'"), Throws.TypeOf<InvalidCastException>());
            Assert.That(() => this.Db.Scalar<byte[]>("SELECT 'abc'"), Throws.TypeOf<InvalidCastException>());
            Assert.That(() => this.Db.Scalar<DateTime>("SELECT 5"), Throws.TypeOf<InvalidCastException>());
        });
    }

    /// <summary>
    /// An untyped parameter would be a text for the server, which can't be stored in a column with bytes, or has no known type.
    /// </summary>
    [Test]
    public void Null_Is_Stored_In_Every_Column()
    {
        this.Db.Insert(CreateAttachment());
        this.Db.UpdateOnly(() => new Attachment { FileData = null, FileKey = null, Size = null, Tiny = null, Level = null, Rights = null });
        this.Db.Execute(this.Quote("UPDATE yaf_Attachment SET Size = @value"), new { value = (double?)null });

        Assert.That(
            this.ReadRaw(this.Quote("SELECT FileData, FileKey, Size, Tiny, Level, Rights FROM yaf_Attachment")),
            Is.EqualTo(new object?[] { null, null, null, null, null, null }));
        Assert.That(this.Db.Count<Attachment>(x => x.FileData == null && x.FileKey == null), Is.EqualTo(1));
    }

    [Alias("UserView")]
    public class UserView
    {
        public int BoardID { get; set; }

        public int Members { get; set; }

        public int Flags { get; set; }

        public int Ranks { get; set; }
    }
}
