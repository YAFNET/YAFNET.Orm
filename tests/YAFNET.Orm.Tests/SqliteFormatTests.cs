// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

using NUnit.Framework;

namespace YAF.Orm.Tests;

/// <summary>
/// The formats in the file of SQLite, and the conversion of the values that are read.
/// </summary>
[TestFixtureSource(typeof(Drivers), nameof(Drivers.Fixtures))]
public class SqliteFormatTests(TestDriver driver) : DatabaseTest(driver)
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
        foreach (var other in Drivers.All)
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
    /// The texts of a file can be UTF-16, their bytes are not those of the known formats then.
    /// </summary>
    [Test]
    public void A_File_With_Another_Encoding()
    {
        using var db = new Database(this.Driver.CreateDialect(), "Data Source=:memory:").Open();
        db.Execute("PRAGMA encoding = 'UTF-16'");
        db.Execute("CREATE TABLE Texts (Joined TEXT, Name TEXT, ProviderKey BLOB)");
        db.Execute("INSERT INTO Texts VALUES (@date, @name, @key)", new { date = Date, name = "Ärger 😀", key = Key });

        Assert.Multiple(() =>
        {
            Assert.That(db.Scalar<string>("PRAGMA encoding"), Does.StartWith("UTF-16"));
            Assert.That(db.Single<(DateTime, string, Guid)>("SELECT * FROM Texts"), Is.EqualTo((Date, "Ärger 😀", Key)));
        });
    }

    /// <summary>
    /// The type is asked for again in each row and column.
    /// </summary>
    [Test]
    public void The_Type_Of_A_Value_Is_Not_The_One_Before()
    {
        const string Sql = "SELECT 1 AS a, '2' AS b, x'03' AS c UNION ALL SELECT 'x', NULL, NULL UNION ALL SELECT NULL, 1.5, x'' UNION ALL SELECT 2.0, 7, NULL";

        Assert.Multiple(() =>
        {
            Assert.That(
                this.Db.Select<(string?, string?, byte[]?)>(Sql),
                Is.EqualTo(new (string?, string?, byte[]?)[] { ("1", "2", [3]), ("x", null, null), (null, "1.5", []), ("2", "7", null) }));
            Assert.That(
                this.Db.Select<(object?, object?)>("SELECT 1, NULL UNION ALL SELECT NULL, 'a'"),
                Is.EqualTo(new (object?, object?)[] { (1L, null), (null, "a") }));
            Assert.That(
                () => this.Db.Select<(string?, long)>("SELECT 'a', 1 UNION ALL SELECT 'b', 'c'"),
                Throws.TypeOf<InvalidCastException>());
        });
    }

    [TestCase(15)]
    [TestCase(17)]
    public void A_Blob_With_Another_Length_Is_No_Guid(int length)
    {
        Assert.That(
            () => this.Db.Scalar<Guid>("SELECT @bytes", new { bytes = new byte[length] }),
            Throws.TypeOf<InvalidCastException>().With.Message.Contains($"{length} bytes"));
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

    /// <summary>
    /// A column of SQLite can have values of each type.
    /// </summary>
    [Test]
    public void Values_Of_Another_Type()
    {
        Assert.Multiple(() =>
        {
            Assert.That(this.Db.Scalar<bool>("SELECT 0.5"), Is.True);
            Assert.That(this.Db.Scalar<bool>("SELECT 0.0"), Is.False);
            Assert.That(this.Db.Scalar<object>("SELECT X'0102'"), Is.EqualTo(new byte[] { 1, 2 }));
            Assert.That(() => this.Db.Scalar<double>("SELECT 'a'"), Throws.TypeOf<InvalidCastException>().With.Message.Contains("not a number"));
            Assert.That(() => this.Db.Scalar<decimal>("SELECT X'01'"), Throws.TypeOf<InvalidCastException>().With.Message.Contains("not a number"));
            Assert.That(() => this.Db.Scalar<string>("SELECT X'01'"), Throws.TypeOf<InvalidCastException>().With.Message.Contains("not a text"));
            Assert.That(() => this.Db.Scalar<Guid>("SELECT 5"), Throws.TypeOf<InvalidCastException>().With.Message.Contains("not a GUID"));
            Assert.That(() => this.Db.Scalar<DateTime>("SELECT '2026-1x-01 00:00:00Z'"), Throws.Exception);
        });
    }
}