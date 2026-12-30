// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Data.Common;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

namespace YAF.Orm.Tests;

/// <summary>
/// What only one of the servers has to do in a bulk copy.
/// </summary>
public class BulkCopyServerTests
{
    /// <summary>
    /// Another transaction has a lock the copy has to wait for.
    /// </summary>
    [TestFixtureSource(typeof(Drivers), nameof(Drivers.Fixtures))]
    public class Waiting(TestDriver driver) : DatabaseTest(driver)
    {
        [Test]
        public void The_Timeout_And_The_Token_End_The_Wait()
        {
            this.CheckWait(false);

            if (this.Db.Dialect.Kind == DatabaseKind.PostgreSql)
            {
                // it already waits before the COPY starts
                this.CheckWait(true);
            }
        }

        private void CheckWait(bool isTable)
        {
            var role = new Role { Id = Guid.NewGuid() };
            using var other = this.Database.Open();
            using var transaction = other.BeginTransaction();

            if (isTable)
            {
                other.Execute("LOCK TABLE \"yaf_Role\" IN SHARE MODE");
            }
            else
            {
                // the same key: the copy has to know if this row is committed
                other.Insert(role);
            }

            // PostgreSQL closes the connection after a timeout in the middle of a COPY, so each one has its own
            using var first = this.Database.Open();
            using var second = this.Database.Open();
            first.OperationTimeout = 2;
            second.OperationTimeout = 2;

            var watch = Stopwatch.StartNew();
            Assert.That(() => first.BulkCopy([role]), Throws.InstanceOf<DbException>().Or.InstanceOf<TimeoutException>());
            Assert.That(async () => await second.BulkCopyAsync([role]), Throws.InstanceOf<DbException>().Or.InstanceOf<TimeoutException>());
            Assert.That(watch.Elapsed, Is.LessThan(TimeSpan.FromSeconds(12)));

            if (isTable || this.LooksAtTheToken())
            {
                using var third = this.Database.Open();
                using var source = new CancellationTokenSource(1000);
                third.OperationTimeout = 30;

                watch.Restart();
                Assert.That(async () => await third.BulkCopyAsync([role], source.Token), Throws.InstanceOf<OperationCanceledException>());
                Assert.That(watch.Elapsed, Is.LessThan(TimeSpan.FromSeconds(12)));
            }

            transaction.Rollback();
            Assert.That(this.Db.Count<Role>(), Is.Zero);
            Assert.That(this.Db.BulkCopy([role]), Is.EqualTo(1));
            Assert.That(this.Db.DeleteById<Role>(role.Id), Is.EqualTo(1));
        }

        /// <summary>
        /// Some drivers look at the token only between two rows, not while the server waits.
        /// </summary>
        private bool LooksAtTheToken()
        {
#if NET481
            return this.Db.Dialect.Kind == DatabaseKind.MySql;
#else
            return this.Db.Dialect.Kind != DatabaseKind.SqlServer;
#endif
        }
    }

    [TestFixtureSource(typeof(Drivers), nameof(Drivers.SqlServerFixtures))]
    public class SqlServer(TestDriver driver) : DatabaseTest(driver)
    {
        /// <summary>
        /// The column can store what a DATETIME can't.
        /// </summary>
        [Test]
        public void Dates_Before_The_First_One_Of_A_DateTime()
        {
            this.Db.Execute("DROP TABLE IF EXISTS yaf_Past; CREATE TABLE yaf_Past (ID INT PRIMARY KEY, Day DATETIME2 NOT NULL)");

            try
            {
                var old = new DateTime(1500, 1, 2, 3, 4, 5, DateTimeKind.Utc);
                this.Db.BulkCopy([new Past { ID = 1, Day = old }, new Past { ID = 2, Day = Start }]);

                Assert.That(this.Db.Select<Past>().Select(row => row.Day), Is.EqualTo(new[] { old, Start }));
            }
            finally
            {
                this.Db.Execute("DROP TABLE yaf_Past");
            }
        }

        private class Past
        {
            [Attributes.PrimaryKey]
            public int ID { get; set; }

            public DateTime Day { get; set; }
        }

        /// <summary>
        /// By default SqlBulkCopy leaves out both.
        /// </summary>
        [Test]
        public void Triggers_And_Constraints_Work()
        {
            this.Db.Execute("CREATE TABLE Stat (N INT NOT NULL); INSERT INTO Stat VALUES (0)");
            this.Db.Execute("CREATE TRIGGER TR_Copy ON UserRole AFTER INSERT AS UPDATE Stat SET N = N + (SELECT COUNT(*) FROM inserted)");
            this.Db.Execute("ALTER TABLE UserRole ADD CONSTRAINT CK_Copy CHECK (RoleID < 100)");

            try
            {
                Assert.That(this.Db.BulkCopy(Enumerable.Range(1, 20).Select(i => new UserRole { UserID = 1, RoleID = i })), Is.EqualTo(20));
                Assert.That(this.Db.Scalar<int>("SELECT N FROM Stat"), Is.EqualTo(20));
                Assert.That(() => this.Db.BulkCopy([new UserRole { UserID = 2, RoleID = 1 }, new UserRole { UserID = 2, RoleID = 100 }]), Throws.InstanceOf<DbException>());
                Assert.That(this.Db.Count<UserRole>(), Is.EqualTo(20));
            }
            finally
            {
                this.Db.Execute("DROP TRIGGER TR_Copy; DROP TABLE Stat; ALTER TABLE UserRole DROP CONSTRAINT CK_Copy");
            }
        }
    }

    /// <summary>
    /// The driver only looks at the token between two rows. If the server ends the connection after that, it is an error with the number 0.
    /// </summary>
    [TestFixtureSource(typeof(Drivers), nameof(Drivers.SqlServerFixtures))]
    public class SqlServerCancellation(TestDriver driver) : DatabaseTest(driver)
    {
        [Test]
        public void An_Error_After_The_Cancellation_Is_A_Cancellation()
        {
            this.Db.Execute("CREATE TRIGGER TR_End ON UserRole AFTER INSERT AS BEGIN WAITFOR DELAY '00:00:02'; RAISERROR('end', 20, 1) WITH LOG; END");

            try
            {
                using var db = this.Database.Open();
                using var source = new CancellationTokenSource(500);

                Assert.That(
                    async () => await db.BulkCopyAsync([new UserRole { UserID = 1, RoleID = 1 }], source.Token),
                    Throws.TypeOf<OperationCanceledException>().With.InnerException.InstanceOf<DbException>());
                Assert.That(this.Db.Count<UserRole>(), Is.Zero);
            }
            finally
            {
                this.Db.Execute("DROP TRIGGER TR_End");
            }
        }
    }

    [TestFixtureSource(typeof(Drivers), nameof(Drivers.MySqlFixtures))]
    public class MySql(TestDriver driver) : DatabaseTest(driver)
    {
        [Test]
        public void Both_Settings_Are_Needed()
        {
            var text = new DbConnectionStringBuilder { ConnectionString = this.ConnectionString, ["AllowLoadLocalInfile"] = "False" }.ConnectionString;

            using (var db = new Database(this.Db.Dialect, text).Open())
            {
                IsNotAllowed(db);
            }

            this.Db.Execute("SET GLOBAL local_infile = OFF");

            try
            {
                using var db = this.Database.Open();
                IsNotAllowed(db);
            }
            finally
            {
                this.Db.Execute("SET GLOBAL local_infile = ON");
            }

            Assert.That(this.Db.Count<User>(), Is.Zero);
        }

        private static void IsNotAllowed(DatabaseConnection db)
        {
            const string Settings = "AllowLoadLocalInfile=true in the connection string and local_infile=ON";

            Assert.That(() => db.BulkCopy([NewUser("a")]), Throws.TypeOf<NotSupportedException>().With.Message.Contains(Settings));
            Assert.That(async () => await db.BulkCopyAsync([NewUser("a")]), Throws.TypeOf<NotSupportedException>().With.Message.Contains(Settings));
            Assert.That(db.BulkInsert([NewUser("a")]), Is.EqualTo(1), "the connection can still be used");
            db.DeleteAll<User>();
        }
    }
}
