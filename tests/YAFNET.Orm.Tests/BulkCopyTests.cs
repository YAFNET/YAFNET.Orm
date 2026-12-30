// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

namespace YAF.Orm.Tests;

/// <summary>
/// The bulk copy of the drivers. It has to store the same as BulkInsert.
/// </summary>
[TestFixtureSource(typeof(Drivers), nameof(Drivers.Fixtures))]
public class BulkCopyTests(TestDriver driver) : DatabaseTest(driver)
{
    private bool HasBulkCopy => this.Db.Dialect.Kind != DatabaseKind.Sqlite;

    [Test]
    public async Task The_Rows_Are_Those_Of_BulkInsert()
    {
        var users = this.CreateUsers();
        users.Add(new User { Name = "tab\t line\r\n \\N back\\slash 'quote' \"x\" ,; \u00e4\u20ac\U0001F600", Email = string.Empty, Points = 1.005m, Joined = Start.AddTicks(1234567), Rights = UserFlags.Guest });
        users.Add(new User { Name = "local", Joined = DateTime.SpecifyKind(Start, DateTimeKind.Local), Points = -1234567.995m });
        Attachment[] files =
        [
            new() { FileData = [0, 1, 9, 10, 13, 34, 39, 92, 255], FileKey = Guid.NewGuid(), Size = 0.1, Bytes = long.MinValue, Small = short.MinValue, Tiny = 255, Level = Level.Moderator, Rights = UserFlags.Host },
            new() { FileData = [], Size = -1e-300, Bytes = long.MaxValue },
            new()
        ];

        var counts = new[]
        {
            this.Db.BulkInsert(users),
            this.Db.BulkCopy(users),
            await this.Db.BulkCopyAsync(users),
            this.Db.BulkInsert(files),
            this.Db.BulkCopy(files),
            await this.Db.BulkCopyAsync(files)
        };

        var userRows = this.Db.Select(this.Db.From<User>().OrderBy(x => x.ID));
        var fileRows = this.Db.Select(this.Db.From<Attachment>().OrderBy(x => x.ID));
        Assert.That(userRows.Select(x => x.ID), Is.Unique.And.All.GreaterThan(0), "the database gives the keys");
        userRows.ForEach(x => x.ID = 0);
        fileRows.ForEach(x => x.ID = 0);

        Assert.Multiple(() =>
        {
            Assert.That(counts, Is.EqualTo(new[] { users.Count, users.Count, users.Count, 3, 3, 3 }));

            for (var i = 1; i < 3; i++)
            {
                Assert.That(userRows.Skip(i * users.Count).Take(users.Count), Is.EqualTo(userRows.Take(users.Count)).UsingPropertiesComparer());
                Assert.That(fileRows.Skip(i * 3).Take(3), Is.EqualTo(fileRows.Take(3)).UsingPropertiesComparer());
            }

            Assert.That(userRows[users.Count + 40].Name, Is.EqualTo(users[40].Name));
            Assert.That(userRows[users.Count + 40].Email, Is.Empty);
            Assert.That(this.Db.CurrentTransaction, Is.Null);
        });
    }

    [Test]
    public async Task An_Empty_List()
    {
        Assert.That(this.Db.BulkCopy(new List<User>()), Is.Zero);
        Assert.That(await this.Db.BulkCopyAsync(new List<User>()), Is.Zero);
        Assert.That(this.Db.CurrentTransaction, Is.Null);
        Assert.That(() => this.Db.BulkCopy<User>(null!), Throws.ArgumentNullException);
    }

    /// <summary>
    /// If the entities were collected first, all rows would have the last number.
    /// </summary>
    [Test]
    public async Task The_Entities_Are_Read_One_After_The_Other()
    {
        IEnumerable<UserRole> OneObject()
        {
            var role = new UserRole { UserID = 1 };

            for (var i = 0; i < 1500; i++)
            {
                role.RoleID = i;
                yield return role;
            }
        }

        Assert.That(this.Db.BulkCopy(OneObject()), Is.EqualTo(1500));
        Assert.That(this.Db.Count<UserRole>(), Is.EqualTo(1500));
        this.Db.DeleteAll<UserRole>();
        Assert.That(await this.Db.BulkCopyAsync(OneObject()), Is.EqualTo(1500));
        Assert.That(this.Db.Scalar<UserRole, int>(x => Sql.Max(x.RoleID)), Is.EqualTo(1499));
    }

    [Test]
    public void An_Error_Takes_Back_Everything()
    {
        var roles = Enumerable.Range(0, 1000).Select(i => new Role { Id = new Guid(i, 0, 0, new byte[8]) }).ToList();
        roles.Add(roles[0]);

        IEnumerable<Role> Broken()
        {
            yield return roles[0];
            yield return roles[1];
            throw new InvalidTimeZoneException("source");
        }

        Assert.Multiple(() =>
        {
            foreach (var rows in new[] { roles, Broken(), [roles[0], null!] })
            {
                Assert.That(() => this.Db.BulkCopy(rows), Throws.Exception);
                Assert.That(this.Db.Count<Role>(), Is.Zero);
                Assert.That(async () => await this.Db.BulkCopyAsync(rows), Throws.Exception);
                Assert.That(this.Db.Count<Role>(), Is.Zero);
                Assert.That(this.Db.CurrentTransaction, Is.Null);
            }

            Assert.That(() => this.Db.BulkCopy(Broken()), Throws.TypeOf<InvalidTimeZoneException>());
            Assert.That(async () => await this.Db.BulkCopyAsync(Broken()), Throws.TypeOf<InvalidTimeZoneException>());
            Assert.That(this.Db.BulkCopy(roles.Take(5)), Is.EqualTo(5), "the connection can still be used");
        });
    }

    [Test]
    public void Values_The_Column_Can_Not_Have()
    {
        List<User> wrongUsers = [NewUser(null!)];

        if (this.HasBulkCopy)
        {
            // SQLite does not check the length
            wrongUsers.AddRange([NewUser(new string('x', 256)), new User { Name = "a", Joined = Start, Points = 1e20m }]);
        }

        Assert.Multiple(() =>
        {
            foreach (var wrong in wrongUsers)
            {
                Assert.That(() => this.Db.BulkInsert([NewUser("a"), wrong]), Throws.Exception);
                Assert.That(() => this.Db.BulkCopy([NewUser("a"), wrong]), Throws.Exception);
                Assert.That(async () => await this.Db.BulkCopyAsync([NewUser("a"), wrong]), Throws.Exception);
            }

            Assert.That(this.Db.Count<User>(), Is.Zero);
        });
    }

    [Test]
    public async Task An_Open_Transaction_Is_Used()
    {
        using (this.Db.BeginTransaction())
        {
            this.Db.BulkCopy([NewUser("a")]);
            await this.Db.BulkCopyAsync([NewUser("b")]);
            Assert.That(this.Db.Count<User>(), Is.EqualTo(2));
        }

        Assert.That(this.Db.Count<User>(), Is.Zero);

        using (var transaction = this.Db.BeginTransaction())
        {
            this.Db.BulkCopy([NewUser("a")]);
            await this.Db.BulkCopyAsync([NewUser("b")]);
            transaction.Commit();
        }

        Assert.That(this.Db.Count<User>(), Is.EqualTo(2));
    }

    [Test]
    public void Cancellation_Takes_Back_Everything()
    {
        using var source = new CancellationTokenSource();

        IEnumerable<Message> Messages()
        {
            for (var i = 0; i < 5000; i++)
            {
                // more than a driver sends at once
                if (i == 3000)
                {
                    source.Cancel();
                }

                yield return new Message { Text = new string('x', 8000) };
            }
        }

        Assert.That(async () => await this.Db.BulkCopyAsync(Messages(), source.Token), Throws.InstanceOf<OperationCanceledException>());
        Assert.That(this.Db.Count<Message>(), Is.Zero);
        Assert.That(async () => await this.Db.BulkCopyAsync([NewUser("a")], source.Token), Throws.InstanceOf<OperationCanceledException>());
        Assert.That(this.Db.BulkCopy([NewUser("a")]), Is.EqualTo(1));
    }

    [Test]
    public void The_Callbacks_Are_Not_Called()
    {
        this.Db.AfterExecute = command => this.Commands.Add(command.CommandText);
        this.Db.BulkCopy([NewUser("a")]);

        Assert.That(this.Commands, Has.Count.EqualTo(this.HasBulkCopy ? 0 : 2));
    }

#if !NET481

    [Test]
    public void Activities()
    {
        var activities = new List<System.Diagnostics.Activity>();
        using var listener = new System.Diagnostics.ActivityListener
        {
            ShouldListenTo = source => source.Name == Database.ActivitySourceName,
            Sample = (ref System.Diagnostics.ActivityCreationOptions<System.Diagnostics.ActivityContext> _) => System.Diagnostics.ActivitySamplingResult.AllData,
            ActivityStopped = activities.Add
        };

        System.Diagnostics.ActivitySource.AddActivityListener(listener);
        var role = new Role { Name = "secret" };
        this.Db.BulkCopy([role]);
        Assert.That(() => this.Db.BulkCopy([role]), Throws.Exception);

        Assert.Multiple(() =>
        {
            Assert.That(activities, Has.Count.EqualTo(2));
            Assert.That(activities[0].GetTagItem("db.query.text"), Does.Contain("yaf_Role").And.Contain("Name").And.Not.Contain("secret"));
            Assert.That(activities[1].Status, Is.EqualTo(System.Diagnostics.ActivityStatusCode.Error));
        });
    }

#endif
}
