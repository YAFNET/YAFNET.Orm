// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Linq;
using System.Threading.Tasks;

using MySql.Data.MySqlClient;

using NUnit.Framework;

namespace SlimRow.Tests;

/// <summary>
/// Options of the driver for MySQL and values that only this database has.
/// </summary>
[TestFixtureSource(typeof(Drivers), nameof(Drivers.MySqlFixtures))]
public class MySqlTests(TestDriver driver) : DatabaseTest(driver)
{
    /// <summary>
    /// With UseAffectedRows an UPDATE reports only the rows that have other values now.
    /// </summary>
    [TestCase(false)]
    [TestCase(true)]
    public async Task Upsert_Of_A_Row_Without_Changes(bool useAffectedRows)
    {
        using var db = this.OpenWith(options => options.UseAffectedRows = useAffectedRows);
        var access = new UserForum { UserID = 1, ForumID = 1, AccessMaskID = 1 };

        Assert.That(db.Upsert(access), Is.True);
        Assert.That(db.Upsert(access), Is.False);
        Assert.That(await db.UpsertAsync(access), Is.False);
        Assert.That(db.Upsert(access, x => x.UserID == 1), Is.False);
        Assert.That(await db.UpsertAsync(access, x => x.UserID == 1), Is.False);
        Assert.That(db.Upsert(new UserForum { UserID = 2 }, x => x.UserID == 2), Is.True);
        Assert.That(db.Count<UserForum>(), Is.EqualTo(2));
    }

    /// <summary>
    /// The driver reads TINYINT(1) as bool.
    /// </summary>
    [Test]
    public void A_Boolean_Column_With_Another_Number()
    {
        this.Db.Insert(NewUser("a"));
        this.Db.Execute("UPDATE yaf_User SET IsActive = 5, IsDirty = 0");

        Assert.Multiple(() =>
        {
            Assert.That(this.Db.Single<User>()!.IsActive, Is.True);
            Assert.That(this.Db.Single<User>()!.IsDirty, Is.False);
            Assert.That(this.Db.Scalar<int>("SELECT IsActive FROM yaf_User"), Is.EqualTo(5));
            Assert.That(this.Db.Scalar<long>("SELECT IsDirty FROM yaf_User"), Is.Zero);
            Assert.That(this.Db.Scalar<object>("SELECT IsActive FROM yaf_User"), Is.True);
        });

        this.Db.Execute("UPDATE yaf_User SET IsActive = -1");
        Assert.That(this.Db.Single<User>()!.IsActive, Is.True);
        Assert.That(() => this.Db.Scalar<int>("SELECT IsActive FROM yaf_User"), Throws.TypeOf<OverflowException>(), "the driver has no method for it");
    }

    /// <summary>
    /// MySQL does not delete from a table that a sub-query reads, MariaDB does. The library passes the error of the server on.
    /// </summary>
    [Test]
    public void Delete_With_A_Subquery_On_The_Same_Table()
    {
        this.Db.InsertAll([NewUser("a"), NewUser("b")]);
        var first = this.Db.From<User>("first").Where(x => x.Name == "a").Select(x => x.ID);

        if (this.Driver == MySqlDriver.MariaDb)
        {
            Assert.That(this.Db.Delete<User>(x => Sql.In(x.ID, first)), Is.EqualTo(1));
        }
        else
        {
            Assert.That(() => this.Db.Delete<User>(x => Sql.In(x.ID, first)), Throws.TypeOf<MySqlException>().With.Property("Number").EqualTo(1093));
        }
    }

    /// <summary>
    /// The driver reads CHAR(36) as Guid if it can.
    /// </summary>
    [Test]
    public void A_Text_In_A_Guid_Column()
    {
        this.Db.InsertAll([NewUser("a"), NewUser("b")]);
        this.Db.Execute("UPDATE yaf_User SET ProviderKey = 'none' WHERE UserID = 2");
        const string Sql = "SELECT ProviderKey FROM yaf_User ORDER BY UserID";

        Assert.Multiple(() =>
        {
            Assert.That(this.Db.Column<string>(Sql), Is.EqualTo(new[] { Guid.Empty.ToString(), "none" }));
            Assert.That(this.Db.Column<object>(Sql), Is.EqualTo(new object[] { Guid.Empty, "none" }));
            Assert.That(() => this.Db.Column<Guid>(Sql), Throws.TypeOf<FormatException>().Or.TypeOf<InvalidCastException>());
        });
    }

    [Test]
    public void Dates_With_AllowZeroDateTime()
    {
        this.Db.Insert(NewUser("a"));
        using var db = this.OpenWith(options => options.AllowZeroDateTime = true);

        Assert.That(db.Single<User>()!.Joined, Is.EqualTo(Start));
        Assert.That(db.Single<User>()!.Joined.Kind, Is.EqualTo(DateTimeKind.Utc));
    }

    /// <summary>
    /// The driver doubles the backslash of a parameter only if it has to.
    /// </summary>
    [Test]
    public void Backslashes_Without_Escapes()
    {
        this.Db.Execute("SET SESSION sql_mode = CONCAT(@@sql_mode, ',NO_BACKSLASH_ESCAPES')");
        using var db = this.OpenWith(_ => { });
        this.Db.Execute("SET SESSION sql_mode = DEFAULT");
        db.Insert(NewUser(@"a\b'c"));

        Assert.That(db.Single<User>(x => x.Name == @"a\b'c")!.Name, Is.EqualTo(@"a\b'c"));
        Assert.That(db.Column<string>(db.From<User>().Where(x => x.Name.Contains(@"\b")).Select(x => x.Name)).Single(), Is.EqualTo(@"a\b'c"));
    }

    private DatabaseConnection OpenWith(Action<MySqlConnectionStringBuilder> change)
    {
        var options = new MySqlConnectionStringBuilder(this.ConnectionString);
        change(options);

        return new Database(this.Database.Dialect, options.ConnectionString).Open();
    }
}
