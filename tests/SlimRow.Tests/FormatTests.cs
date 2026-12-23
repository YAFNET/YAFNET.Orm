// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

using NUnit.Framework;

namespace SlimRow.Tests;

/// <summary>
/// The formats in the file, and the conversion of the values that are read.
/// </summary>
[TestFixtureSource(typeof(Driver), nameof(Driver.Fixtures))]
public class FormatTests(Driver driver) : DatabaseTest(driver)
{
    private static readonly DateTime Date = new DateTime(2026, 12, 2, 5, 28, 40, DateTimeKind.Utc).AddTicks(9760356);

    private static readonly Guid Key = new("01234567-89ab-cdef-0123-456789abcdef");

    private static User CreateUser()
    {
        return new User
        {
            Name = "it's Ärger 😀 İı",
            IsActive = true,
            Joined = Date,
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
            FileData = [0, 1, 255],
            FileKey = Key,
            Size = 0.1,
            Bytes = long.MaxValue,
            Small = short.MinValue,
            Tiny = byte.MaxValue,
            Level = Level.Member,
            Rights = UserFlags.Host | UserFlags.Guest
        };
    }

    [TestCase(false)]
    [TestCase(true)]
    public void The_File_Has_The_Known_Formats(bool isBulk)
    {
        if (isBulk)
        {
            this.Db.BulkInsert([CreateUser()]);
            this.Db.BulkInsert([CreateAttachment()]);
        }
        else
        {
            this.Db.Insert(CreateUser());
            this.Db.Insert(CreateAttachment());
        }

        Assert.Multiple(() =>
        {
            Assert.That(
                this.ReadRaw("SELECT CAST(Joined AS TEXT), TYPEOF(Joined), HEX(ProviderKey), TYPEOF(ProviderKey), IsActive + 0, TYPEOF(IsActive), TYPEOF(IsDirty), CAST(Level AS TEXT), Rights + 0, TYPEOF(Points) FROM yaf_User"),
                Is.EqualTo(new object[] { "2026-12-02 05:28:40.9760356Z", "text", "67452301AB89EFCD0123456789ABCDEF", "blob", 1L, "integer", "null", "Moderator", 4L, "real" }));
            Assert.That(
                this.ReadRaw("SELECT HEX(FileData), HEX(FileKey), TYPEOF(Size), Bytes + 0, Small + 0, Tiny + 0, CAST(Level AS TEXT), Rights + 0 FROM yaf_Attachment"),
                Is.EqualTo(new object[] { "0001FF", "67452301AB89EFCD0123456789ABCDEF", "real", long.MaxValue, -32768L, 255L, "Member", 5L }));
        });
    }

    [Test]
    public void All_Types_Are_Read_Back()
    {
        var attachment = CreateAttachment();
        attachment.ID = (int)this.Db.Insert(attachment, true);
        var empty = new Attachment { FileData = [] };
        empty.ID = (int)this.Db.Insert(empty, true);
        var user = CreateUser();
        user.ID = (int)this.Db.Insert(user, true);

        Assert.Multiple(() =>
        {
            Assert.That(this.Db.Select<Attachment>(), Is.EqualTo(new[] { attachment, empty }).UsingPropertiesComparer());
            Assert.That(this.Db.Single<User>(), Is.EqualTo(user).UsingPropertiesComparer());
        });
    }

    /// <summary>
    /// Existing files are used with the other driver too.
    /// </summary>
    [Test]
    public void A_File_Of_Another_Driver_Is_Read()
    {
        foreach (var other in Driver.All)
        {
            this.Db.DeleteAll<User>();
            this.Db.DeleteAll<Attachment>();
            var user = CreateUser();
            var attachment = CreateAttachment();

            using (var db = new Database(other.CreateDialect(), this.ConnectionString).Open())
            {
                user.ID = (int)db.Insert(user, true);
                attachment.ID = (int)db.Insert(attachment, true);
            }

            other.ClearPool();

            Assert.Multiple(() =>
            {
                Assert.That(this.Db.Single<User>(x => x.Joined == Date && x.ProviderKey == Key && x.IsActive), Is.EqualTo(user).UsingPropertiesComparer(), other.Name);
                Assert.That(this.Db.Single<Attachment>(x => x.FileKey == Key), Is.EqualTo(attachment).UsingPropertiesComparer(), other.Name);
            });
        }
    }

    [Test]
    public void Kinds_Of_Dates()
    {
        var unspecified = DateTime.SpecifyKind(Date, DateTimeKind.Unspecified);
        DateTime[] dates = [Date, Date.ToLocalTime(), unspecified];
        var users = dates.Select(date => new User { Name = date.Kind.ToString(), Joined = date, LastVisit = date }).ToList();
        this.Db.InsertAll(users);
        this.Db.BulkInsert(users);
        this.Db.UpdateOnly(() => new User { LastVisit = dates[1] }, x => x.ID == 1);
        this.Db.Execute("UPDATE yaf_User SET LastVisit = @date WHERE UserID = 2", new { date = new DateTimeOffset(Date).ToOffset(TimeSpan.FromHours(5)) });

        var rows = this.Db.Select<User>();

        Assert.Multiple(() =>
        {
            Assert.That(rows, Has.Count.EqualTo(6));
            Assert.That(rows.Select(x => x.Joined), Has.All.EqualTo(Date));
            Assert.That(rows.Select(x => x.LastVisit), Has.All.EqualTo(Date));
            Assert.That(rows.Select(x => x.Joined.Kind).Concat(rows.Select(x => x.LastVisit!.Value.Kind)), Has.All.EqualTo(DateTimeKind.Utc));
            Assert.That(this.Db.Column<string>("SELECT DISTINCT Joined FROM yaf_User"), Is.EqualTo(new[] { "2026-12-02 05:28:40.9760356Z" }));
            Assert.That(this.Db.Count<User>(x => x.Joined == unspecified && x.LastVisit == dates[1]), Is.EqualTo(6));
            Assert.That(this.Db.Scalar<DateTimeOffset>("SELECT Joined FROM yaf_User"), Is.EqualTo(new DateTimeOffset(Date)));
        });
    }

    [TestCase("2026-12-02 05:28:40Z", "2026-12-02T05:28:40.0000000")]
    [TestCase("2026-12-02 05:28:40.5Z", "2026-12-02T05:28:40.5000000")]
    [TestCase("2026-12-02 05:28:40.0000001Z", "2026-12-02T05:28:40.0000001")]
    [TestCase("2026-12-02 05:28:40", "2026-12-02T05:28:40.0000000")]
    [TestCase("2026-12-02T05:28:40.25Z", "2026-12-02T05:28:40.2500000")]
    [TestCase("2026-12-02 05:28:40+02:00", "2026-12-02T03:28:40.0000000")]
    [TestCase("2026-12-02", "2026-12-02T00:00:00.0000000")]
    [TestCase("2024-02-29 23:59:59.9999999Z", "2024-02-29T23:59:59.9999999")]
    [TestCase("0001-01-01 00:00:00Z", "0001-01-01T00:00:00.0000000")]
    [TestCase("9999-12-31 23:59:59.9999999Z", "9999-12-31T23:59:59.9999999")]
    public void Texts_Of_Dates(string text, string expected)
    {
        var date = this.Db.Scalar<DateTime>("SELECT @text", new { text });

        Assert.That(date.ToString("yyyy-MM-ddTHH:mm:ss.fffffff", System.Globalization.CultureInfo.InvariantCulture), Is.EqualTo(expected));
        Assert.That(date.Kind, Is.EqualTo(DateTimeKind.Utc));
    }

    [TestCase("2026-02-29 05:28:40Z")]
    [TestCase("2026-13-01 05:28:40Z")]
    [TestCase("2026-12-02 24:00:00Z")]
    [TestCase("yesterday")]
    [TestCase("")]
    public void A_Text_That_Is_No_Date_Throws(string text)
    {
        Assert.That(() => this.Db.Scalar<DateTime>("SELECT @text AS d", new { text }), Throws.TypeOf<FormatException>().With.Message.Contains("'d'"));
    }

    [TestCase("fa-IR")]
    [TestCase("tr-TR")]
    [TestCase("de-DE")]
    public void Other_Cultures(string culture)
    {
        using var scope = new CultureScope(culture);
        var users = this.AddUsers();
        this.Db.InsertAll(users);

        var rows = this.Db.Select<User>();
        rows.ForEach(x => x.ID = ((x.ID - 1) % 40) + 1);

        Assert.Multiple(() =>
        {
            Assert.That(rows, Is.EqualTo(users.Concat(users)).UsingPropertiesComparer());
            Assert.That(this.Db.Scalar<string>("SELECT 1.5"), Is.EqualTo("1.5"));
            Assert.That(this.Db.Scalar<string>("SELECT -5"), Is.EqualTo("-5"));
            Assert.That(this.Db.Scalar<string>("SELECT Joined FROM yaf_User WHERE UserID = 1"), Is.EqualTo("2026-01-01 01:00:00.0000001Z"));

            // another upper case i must not hide a column
            Assert.That(this.Db.Single<User>("SELECT USERID, LASTVISIT, isactive, NAME FROM yaf_User WHERE UserID = 2")!.IsActive, Is.True);
            Assert.That(this.Db.Single<User>("SELECT userid FROM yaf_User WHERE UserID = 2")!.ID, Is.EqualTo(2));
        });
    }

    [Test]
    public void Null_Is_The_Default_Value()
    {
        this.Db.Execute("INSERT INTO yaf_Attachment DEFAULT VALUES");
        var row = this.Db.Single<Attachment>();
        const string Nulls = "SELECT NULL AS ID, NULL AS Joined, NULL AS ProviderKey, NULL AS IsActive, NULL AS Level, NULL AS Name, NULL AS Points";

        Assert.Multiple(() =>
        {
            Assert.That(row, Is.EqualTo(new Attachment { ID = 1 }).UsingPropertiesComparer());
            Assert.That(this.Db.Single<User>(Nulls)!.Joined, Is.EqualTo(default(DateTime)));
            Assert.That(this.Db.Single<User>(Nulls)!.Name, Is.Null);
            Assert.That(this.Db.Single<(int, bool, Guid, string?, Level)>("SELECT NULL, NULL, NULL, NULL, NULL"), Is.EqualTo((0, false, Guid.Empty, (string?)null, Level.New)));
        });
    }

    /// <summary>
    /// Section 10.1: in every method, synchronous and asynchronous.
    /// </summary>
    [Test]
    public async Task Null_In_Every_Method()
    {
        this.Db.Execute("INSERT INTO yaf_Attachment DEFAULT VALUES");
        this.Db.Insert(new Duel { UserID = 1 });
        const string Sql = "SELECT 1 AS ID, NULL AS Bytes FROM yaf_Attachment";
        var query = this.Db.From<Attachment>().Select(x => new { x.ID, x.Bytes });
        var join = this.Db.From<Duel>().LeftJoin<Attachment>((d, a) => a.ID == d.OpponentID);

        Assert.That((await Same(this.Db.Select<Attachment>(), this.Db.SelectAsync<Attachment>())).Single().Bytes, Is.Zero);
        Assert.That((await Same(this.Db.Select<Attachment>(Sql), this.Db.SelectAsync<Attachment>(Sql))).Single().Bytes, Is.Zero);
        Assert.That(await Same(this.Db.Select<(int, long)>(query), this.Db.SelectAsync<(int, long)>(query)), Is.EqualTo(new[] { (1, 0L) }));
        Assert.That((await Same(this.Db.Single(query), this.Db.SingleAsync(query)))!.Bytes, Is.Zero);
        Assert.That((await Same(this.Db.SingleById<Attachment>(1), this.Db.SingleByIdAsync<Attachment>(1)))!.Bytes, Is.Zero);
        Assert.That((await Same(this.Db.SelectByIds<Attachment>(new[] { 1 }), this.Db.SelectByIdsAsync<Attachment>(new[] { 1 }))).Single().Bytes, Is.Zero);
        Assert.That((await Same(this.Db.LoadSelect<Duel>(), this.Db.LoadSelectAsync<Duel>())).Single().OpponentID, Is.Null);
        Assert.That((await Same(this.Db.LoadSingleById<Duel>(1), this.Db.LoadSingleByIdAsync<Duel>(1)))!.Opponent, Is.Null);
        Assert.That((await Same(this.Db.SelectMulti<Duel, Attachment>(join), this.Db.SelectMultiAsync<Duel, Attachment>(join))).Single().Item2.Bytes, Is.Zero);
        Assert.That(await Same(this.Db.Column<long>("SELECT NULL"), this.Db.ColumnAsync<long>("SELECT NULL")), Is.EqualTo(new[] { 0L }));
        Assert.That(await Same(this.Db.ColumnDistinct<long>("SELECT NULL"), this.Db.ColumnDistinctAsync<long>("SELECT NULL")), Is.EqualTo(new[] { 0L }));
        Assert.That((await Same(this.Db.Dictionary<int, long>(query), this.Db.DictionaryAsync<int, long>(query)))[1], Is.Zero);
        Assert.That(this.Db.Lookup<int, long>(query)[1], Is.EqualTo(new[] { 0L }));
        Assert.That((await this.Db.LookupAsync<int, long>(query))[1], Is.EqualTo(new[] { 0L }));
        Assert.That(await Same(this.Db.Scalar<bool>("SELECT NULL"), this.Db.ScalarAsync<bool>("SELECT NULL")), Is.False);
        Assert.That(await Same(this.Db.Scalar<Attachment, long>(x => x.Bytes), this.Db.ScalarAsync<Attachment, long>(x => x.Bytes)), Is.Zero);
    }

    [Test]
    public void Numbers_Are_Converted_And_Checked()
    {
        Assert.Multiple(() =>
        {
            Assert.That(this.Db.Scalar<int>("SELECT 5.0"), Is.EqualTo(5));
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
            Assert.That(() => this.Db.Scalar<int>("SELECT 1e10"), Throws.TypeOf<OverflowException>());
            Assert.That(() => this.Db.Scalar<long>("SELECT 1e30"), Throws.TypeOf<OverflowException>());
            Assert.That(() => this.Db.Scalar<byte>("SELECT -1"), Throws.TypeOf<OverflowException>());
            Assert.That(() => this.Db.Scalar<short>("SELECT 32768"), Throws.TypeOf<OverflowException>());
            Assert.That(() => this.Db.Scalar<float>("SELECT 1e300"), Throws.TypeOf<OverflowException>());
            Assert.That(() => this.Db.Scalar<decimal>("SELECT 1e300"), Throws.TypeOf<OverflowException>());

            // a driver would give 0 for these
            Assert.That(() => this.Db.Scalar<int>("SELECT 'abc'"), Throws.TypeOf<InvalidCastException>());
            Assert.That(() => this.Db.Scalar<bool>("SELECT 'true'"), Throws.TypeOf<InvalidCastException>());
            Assert.That(() => this.Db.Scalar<byte[]>("SELECT 'abc'"), Throws.TypeOf<InvalidCastException>());
            Assert.That(() => this.Db.Scalar<Guid>("SELECT x'01'"), Throws.TypeOf<InvalidCastException>());
            Assert.That(() => this.Db.Scalar<DateTime>("SELECT 5"), Throws.TypeOf<InvalidCastException>());
            Assert.That(() => this.Db.Scalar<Level>("SELECT 'Admin'"), Throws.TypeOf<FormatException>());
            Assert.That(() => this.Db.Scalar<Version>("SELECT 1"), Throws.InvalidOperationException);
        });
    }

    /// <summary>
    /// In SQLite each value has its own type, also in one column.
    /// </summary>
    [Test]
    public void Rows_With_Different_Types_In_A_Column()
    {
        this.Db.InsertAll(new[] { 5m, 5.5m, 0m }.Select(points => new User { Name = "a", Points = points }));

        Assert.Multiple(() =>
        {
            Assert.That(this.Db.Column<decimal>("SELECT Points FROM yaf_User ORDER BY UserID"), Is.EqualTo(new[] { 5m, 5.5m, 0m }));
            Assert.That(this.Db.Column<object>("SELECT 1 UNION ALL SELECT 'a' UNION ALL SELECT NULL UNION ALL SELECT 1.5"), Is.EqualTo(new object?[] { 1L, "a", null, 1.5 }));
        });
    }

    [Test]
    public void Mapping_By_Name()
    {
        this.Db.Insert(CreateUser());

        Assert.Multiple(() =>
        {
            // the name of the column comes before the one of the property
            Assert.That(this.Db.Single<User>("SELECT 1 AS ID, 2 AS UserID")!.ID, Is.EqualTo(2));
            Assert.That(this.Db.Single<User>("SELECT 1 AS ID, 'x' AS Unknown")!.ID, Is.EqualTo(1));
            Assert.That(this.Db.Single<User>("SELECT 1 AS UserID, 2 AS UserID")!.ID, Is.EqualTo(1));
            Assert.That(this.Db.Single<User>("SELECT 1 AS UserID, 'x' AS Display")!.Display, Is.Empty, "Ignore");
            Assert.That(() => this.Db.Single<User>("SELECT 1 AS a, 2 AS b"), Throws.InvalidOperationException.With.Message.Contains("a, b"));
            Assert.That(() => this.Db.Select<IHaveId>("SELECT 1 AS ID"), Throws.InvalidOperationException);
            Assert.That(() => this.Db.Select<ReadingTests.TopicRow>("SELECT '1.0' AS Version"), Throws.InvalidOperationException.With.Message.Contains("Version"));
        });
    }

    [Test]
    public void The_Text_Null_Is_Not_Null()
    {
        this.Db.InsertAll([new User { Name = "null", Email = "null" }, new User { Name = "b" }]);
        var name = "null";

        Assert.Multiple(() =>
        {
            Assert.That(this.Db.Select<User>(x => x.Email == name).Select(x => x.ID), Is.EqualTo(new[] { 1 }));
            Assert.That(this.Db.Where<User>(new { Email = "null" }).Select(x => x.ID), Is.EqualTo(new[] { 1 }));
            Assert.That(this.Db.Select<User>("SELECT * FROM yaf_User WHERE Email = @name", new { name }).Single().Email, Is.EqualTo("null"));
            Assert.That(this.Db.Scalar<int>("SELECT @value IS NULL", new { value = DBNull.Value }), Is.EqualTo(1));
        });
    }
}
