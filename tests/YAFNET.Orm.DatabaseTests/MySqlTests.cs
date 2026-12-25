// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Data.Common;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using MySqlConnector;

using NUnit.Framework;

namespace YAF.Orm.Tests;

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
    /// The server rolls back the whole transaction of the victim, but the driver does not notice it: the next commands would be saved at once.
    /// </summary>
    [TestCase(false)]
    [TestCase(true)]
    public async Task No_Command_Runs_After_A_Deadlock(bool isAsync)
    {
        this.AddUsers();
        using var other = this.Database.Open();
        using var otherTransaction = other.BeginTransaction();

        using (var transaction = this.Db.BeginTransaction())
        {
            // the server chooses the transaction that has changed fewer rows
            this.Db.UpdateOnly(() => new User { Flags = 1 }, x => x.ID == 1);
            other.UpdateOnly(() => new User { Flags = 2 }, x => x.ID > 1);
            var waiting = Task.Run(() => other.UpdateOnly(() => new User { Flags = 2 }, x => x.ID == 1));

            var error = Assert.Catch<MySqlException>(() => this.Db.UpdateOnly(() => new User { Flags = 1 }, x => x.ID == 2));
            Assert.That(error!.Number, Is.EqualTo(1213));
            await waiting;
            otherTransaction.Rollback();

            await this.CheckLost(transaction, isAsync, error);
        }

        Assert.That(this.Db.Count<User>(x => x.Name == "late"), Is.Zero);
        Assert.That(this.Db.Insert(NewUser("next")), Is.EqualTo(1));
    }

    /// <summary>
    /// MariaDB rolls back a transaction that wants to change a row another one has changed since it was read. MySQL changes the row.
    /// </summary>
    [TestCase(false)]
    [TestCase(true)]
    public async Task No_Command_Runs_After_A_Conflict_In_MariaDB(bool isAsync)
    {
        this.AddUsers();

        using (var transaction = this.Db.BeginTransaction())
        {
            this.Db.Insert(NewUser("first"));
            this.Db.SingleById<User>(1);

            using (var other = this.Database.Open())
            {
                other.UpdateOnly(() => new User { Flags = 2 }, x => x.ID == 1);
            }

            if (this.Driver.Name != "MariaDb")
            {
                Assert.That(this.Db.UpdateOnly(() => new User { Flags = 1 }, x => x.ID == 1), Is.EqualTo(1));
                transaction.Commit();
                Assert.That(this.Db.Count<User>(x => x.Name == "first"), Is.EqualTo(1));

                return;
            }

            var error = Assert.Catch<MySqlException>(() => this.Db.UpdateOnly(() => new User { Flags = 1 }, x => x.ID == 1));
            Assert.That(error!.Number, Is.EqualTo(1020));

            using (var command = this.Db.InnerConnection.CreateCommand())
            {
                command.Transaction = transaction.InnerTransaction;
                command.CommandText = "SELECT @@in_transaction";
                Assert.That(Convert.ToInt32(command.ExecuteScalar()), Is.Zero, "the server has no transaction");
            }

            await this.CheckLost(transaction, isAsync, error);
        }

        Assert.That(this.Db.Count<User>(x => x.Name == "first" || x.Name == "late"), Is.Zero);
    }

    /// <summary>
    /// After this error only the statement is rolled back.
    /// </summary>
    [Test]
    public void The_Transaction_Goes_On_After_A_Timeout_Of_A_Lock()
    {
        this.AddUsers();
        this.Db.Execute("SET SESSION innodb_lock_wait_timeout = 1");
        using var other = this.Database.Open();
        using var otherTransaction = other.BeginTransaction();
        other.UpdateOnly(() => new User { Flags = 2 }, x => x.ID == 1);

        using (var transaction = this.Db.BeginTransaction())
        {
            this.Db.Insert(NewUser("first"));
            var error = Assert.Catch<MySqlException>(() => this.Db.UpdateOnly(() => new User { Flags = 1 }, x => x.ID == 1));
            Assert.That(error!.Number, Is.EqualTo(1205));
            this.Db.Insert(NewUser("second"));
            transaction.Commit();
        }

        Assert.That(this.Db.Count<User>(x => x.Name == "first" || x.Name == "second"), Is.EqualTo(2));
    }

    /// <summary>
    /// The driver reads TINYINT(1) as bool, every number but 0 is 1.
    /// </summary>
    [Test]
    public void A_Boolean_Column_With_Another_Number()
    {
        this.Db.Insert(NewUser("a"));

        foreach (var number in new[] { 5, -1 })
        {
            this.Db.Execute("UPDATE yaf_User SET IsActive = @number, IsDirty = 0", new { number });

            Assert.Multiple(() =>
            {
                Assert.That(this.Db.Single<User>()!.IsActive, Is.True);
                Assert.That(this.Db.Single<User>()!.IsDirty, Is.False);
                Assert.That(this.Db.Scalar<int>("SELECT IsActive FROM yaf_User"), Is.EqualTo(1));
                Assert.That(this.Db.Scalar<long>("SELECT IsDirty FROM yaf_User"), Is.Zero);
                Assert.That(this.Db.Scalar<string>("SELECT IsActive FROM yaf_User"), Is.EqualTo("1"));
                Assert.That(this.Db.Scalar<object>("SELECT IsActive FROM yaf_User"), Is.True);
            });
        }
    }

    /// <summary>
    /// Without the option of the driver a boolean column has numbers.
    /// </summary>
    [Test]
    public void TreatTinyAsBoolean_Is_False()
    {
        using var db = this.OpenWith(options => options.TreatTinyAsBoolean = false);
        db.InsertAll([new User { Name = "a", Joined = Start, IsActive = true, IsDirty = false }, NewUser("b")]);

        Assert.Multiple(() =>
        {
            Assert.That(db.Select(db.From<User>().OrderBy(x => x.ID)).Select(x => (x.IsActive, x.IsDirty)), Is.EqualTo(new (bool, bool?)[] { (true, false), (false, null) }));
            Assert.That(db.Column<string>(db.From<User>().Where(x => x.IsActive).Select(x => x.Name)), Is.EqualTo(new[] { "a" }));
            Assert.That(db.Scalar<bool>("SELECT IsActive FROM yaf_User WHERE Name = 'a'"), Is.True);
        });

        foreach (var number in new[] { 5, -1 })
        {
            db.Execute("UPDATE yaf_User SET IsActive = @number", new { number });

            Assert.That(db.Select<User>().Select(x => x.IsActive), Has.All.True);
            Assert.That(db.Column<int>("SELECT IsActive FROM yaf_User"), Has.All.EqualTo(number));
            Assert.That(db.Scalar<object>("SELECT IsActive FROM yaf_User"), Is.EqualTo(number));
        }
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
    /// The driver reads CHAR(36) as Guid and throws if it is another text. The option GuidFormat changes this.
    /// </summary>
    [Test]
    public void A_Text_In_A_Guid_Column()
    {
        this.Db.InsertAll([NewUser("a"), NewUser("b")]);
        this.Db.Execute("UPDATE yaf_User SET ProviderKey = 'none' WHERE UserID = 2");
        const string Sql = "SELECT ProviderKey FROM yaf_User ORDER BY UserID";
        using var db = this.OpenWith(options => options.GuidFormat = MySqlGuidFormat.None);

        Assert.Multiple(() =>
        {
            Assert.That(() => this.Db.Column<string>(Sql), Throws.TypeOf<FormatException>().With.Message.Contains("none"));
            Assert.That(() => this.Db.Column<object>(Sql), Throws.TypeOf<FormatException>());
            Assert.That(() => this.Db.Column<Guid>(Sql), Throws.TypeOf<FormatException>());
            Assert.That(db.Column<string>(Sql), Is.EqualTo(new[] { Guid.Empty.ToString(), "none" }));
            Assert.That(db.Column<object>(Sql), Is.EqualTo(new object[] { Guid.Empty.ToString(), "none" }));
            Assert.That(() => db.Column<Guid>(Sql), Throws.TypeOf<FormatException>());
        });
    }

    /// <summary>
    /// A GUID is stored in the same way, whatever format the application has for its own columns.
    /// </summary>
    [TestCase(MySqlGuidFormat.Default)]
    [TestCase(MySqlGuidFormat.None)]
    [TestCase(MySqlGuidFormat.Char36)]
    [TestCase(MySqlGuidFormat.Char32)]
    [TestCase(MySqlGuidFormat.Binary16)]
    [TestCase(MySqlGuidFormat.TimeSwapBinary16)]
    [TestCase(MySqlGuidFormat.LittleEndianBinary16)]
    public void Guids_With_Other_Formats(MySqlGuidFormat format)
    {
        var key = new Guid("01234567-89ab-cdef-0123-456789abcdef");
        using var db = this.OpenWith(options => options.GuidFormat = format);
        db.Insert(new User { Name = "a", Joined = Start, ProviderKey = key });
        db.BulkInsert([new User { Name = "b", Joined = Start, ProviderKey = key }]);

        Assert.Multiple(() =>
        {
            Assert.That(db.Select<User>().Select(x => x.ProviderKey), Is.EqualTo(new[] { key, key }));
            Assert.That(db.Column<string>("SELECT ProviderKey FROM yaf_User"), Is.EqualTo(new[] { key.ToString(), key.ToString() }));
            Assert.That(db.Column<string>("SELECT CONCAT('#', ProviderKey) FROM yaf_User"), Has.All.EqualTo("#" + key));
            Assert.That(db.Count<User>(x => x.ProviderKey == key), Is.EqualTo(2));
            Assert.That(db.Execute("DELETE FROM yaf_User WHERE ProviderKey = @key", new { key }), Is.EqualTo(2));
        });
    }

    [TestCase(false, false)]
    [TestCase(true, false)]
    [TestCase(false, true)]
    public void Zero_Dates(bool allow, bool convert)
    {
        using var db = this.OpenWith(options =>
        {
            options.AllowZeroDateTime = allow;
            options.ConvertZeroDateTime = convert;
        });

        // the server only stores them without its strict mode
        db.Execute("SET SESSION sql_mode = ''");
        db.InsertAll([NewUser("a"), NewUser("b")]);
        db.Execute("UPDATE yaf_User SET Joined = '0000-00-00' WHERE UserID = 2");

        var first = db.SingleById<User>(1)!;
        Assert.That((first.Joined, first.Joined.Kind), Is.EqualTo((Start, DateTimeKind.Utc)));
        Assert.That(db.Scalar<object>("SELECT Joined FROM yaf_User WHERE UserID = 1"), Is.EqualTo(Start));

        if (convert)
        {
            Assert.That(db.SingleById<User>(2)!.Joined, Is.EqualTo(DateTime.MinValue));
        }
        else
        {
            Assert.That(
                () => db.SingleById<User>(2),
                allow ? Throws.TypeOf<MySqlConversionException>() : Throws.TypeOf<InvalidCastException>().With.Message.Contains("'Joined'"));
        }

        // the connection can still be used
        Assert.That(db.Count<User>(x => x.Joined == Start), Is.EqualTo(1));
    }

    /// <summary>
    /// The driver has an option for the kind of the dates, the dates of the library are always in UTC.
    /// </summary>
    [TestCase(MySqlDateTimeKind.Unspecified)]
    [TestCase(MySqlDateTimeKind.Utc)]
    [TestCase(MySqlDateTimeKind.Local)]
    public void Dates_With_DateTimeKind(MySqlDateTimeKind kind)
    {
        using var db = this.OpenWith(options => options.DateTimeKind = kind);
        db.InsertAll([NewUser("a"), new User { Name = "b", Joined = Start.ToLocalTime() }]);

        Assert.Multiple(() =>
        {
            Assert.That(this.ReadRaw("SELECT CAST(Joined AS CHAR) FROM yaf_User WHERE UserID = 2")[0], Is.EqualTo(Start.ToString("yyyy-MM-dd HH:mm:ss")));
            Assert.That(db.Select<User>().Select(x => (x.Joined, x.Joined.Kind)), Has.All.EqualTo((Start, DateTimeKind.Utc)));
            Assert.That(db.Count<User>(x => x.Joined == Start), Is.EqualTo(2));
            Assert.That(((DateTime)db.Scalar<object>("SELECT Joined FROM yaf_User")!).Kind, Is.EqualTo(DateTimeKind.Utc));
        });
    }

    /// <summary>
    /// The fraction of a second is also cut off from a date that is only compared. A stored date is equal to itself, and only &lt;= finds a row of the
    /// current second.
    /// </summary>
    [Test]
    public void Dates_In_Conditions_Have_No_Fraction()
    {
        var saved = Start.AddMilliseconds(300);
        var now = Start.AddMilliseconds(700);
        this.Db.Insert(new User { Name = "a", Joined = saved });

        Assert.Multiple(() =>
        {
            Assert.That(this.Db.Single<User>()!.Joined, Is.EqualTo(Start));
            Assert.That(this.Db.Exists<User>(x => x.Joined == saved), Is.True);
            Assert.That(this.Db.Exists<User>(x => x.Joined < now), Is.False);
            Assert.That(this.Db.Exists<User>(x => x.Joined <= now), Is.True);
            Assert.That(this.Db.Exists<User>(x => x.Joined < now.AddSeconds(1)), Is.True);
            Assert.That(this.Db.Column<int>(this.Db.From<User>().Where(x => x.Joined < now).Select(x => x.ID).ToInlineSql()), Is.Empty);
            Assert.That(this.Db.Column<int>(this.Db.From<User>().Where(x => x.Joined <= now).Select(x => x.ID).ToInlineSql()), Has.Count.EqualTo(1));
            Assert.That(this.Db.Column<int>("SELECT UserID FROM yaf_User WHERE Joined < @now", new { now }), Is.Empty);
        });
    }

    /// <summary>
    /// The driver doubles the backslash of a parameter, unless the option says that the server takes it literally.
    /// </summary>
    [Test]
    public void Backslashes_Without_Escapes()
    {
        using var db = this.OpenWith(options => options.NoBackslashEscapes = true);
        db.Execute("SET SESSION sql_mode = CONCAT(@@sql_mode, ',NO_BACKSLASH_ESCAPES')");
        db.Insert(NewUser(@"a\b'c"));

        Assert.That(db.Single<User>(x => x.Name == @"a\b'c")!.Name, Is.EqualTo(@"a\b'c"));
        Assert.That(db.Column<string>(db.From<User>().Where(x => x.Name.Contains(@"\b")).Select(x => x.Name)).Single(), Is.EqualTo(@"a\b'c"));
    }

    /// <summary>
    /// The driver always sends utf8mb4, whatever the option says. A column with utf8mb3 has no room for an emoji, the server reports it.
    /// </summary>
    [TestCase("utf8mb4")]
    [TestCase("utf8")]
    [TestCase("latin1")]
    public void Text_Encodings(string characterSet)
    {
        using var db = this.OpenWith(options => options["CharSet"] = characterSet);
        const string Text = "it's Ärger İı 漢字";
        const string Emoji = "👩‍👩‍👧 😀";
        db.Execute("CREATE TEMPORARY TABLE Encoding (New VARCHAR(50) CHARACTER SET utf8mb4, Old VARCHAR(50) CHARACTER SET utf8mb3)");
        db.Execute("INSERT INTO Encoding VALUES (@text, @text)", new { text = Text });
        db.Execute("INSERT INTO Encoding (New) VALUES (@text)", new { text = Emoji });

        Assert.Multiple(() =>
        {
            Assert.That(db.Select<(string, string)>("SELECT New, Old FROM Encoding ORDER BY Old DESC"), Is.EqualTo(new[] { (Text, Text), (Emoji, null!) }));
            Assert.That(db.Scalar<int>("SELECT COUNT(*) FROM Encoding WHERE New = @text AND Old = @text", new { text = Text }), Is.EqualTo(1));
            Assert.That(db.Scalar<int>("SELECT COUNT(*) FROM Encoding WHERE New = @text", new { text = Emoji }), Is.EqualTo(1));
            Assert.That(db.Scalar<string>("SELECT HEX(New) FROM Encoding WHERE Old IS NULL"), Does.EndWith("20F09F9880"));
            Assert.That(
                () => db.Execute("INSERT INTO Encoding (Old) VALUES (@text)", new { text = Emoji }),
                Throws.TypeOf<MySqlException>().With.Property("Number").EqualTo(1366));
        });
    }

    /// <summary>
    /// A parameter that is NULL has no collation, so it can be compared with every column.
    /// </summary>
    [Test]
    public void Null_And_Collations()
    {
        this.Db.Execute("CREATE TEMPORARY TABLE Collations (A VARCHAR(50) COLLATE utf8mb4_bin, B VARCHAR(50) CHARACTER SET utf8mb3)");
        this.Db.Execute("INSERT INTO Collations VALUES (@text, @nothing)", new { text = "a", nothing = (string?)null });

        Assert.That(
            this.Db.Scalar<int>("SELECT COUNT(*) FROM Collations WHERE COALESCE(@nothing, A) = A AND COALESCE(B, @nothing) IS NULL", new { nothing = (string?)null }),
            Is.EqualTo(1));
    }

    /// <summary>
    /// The driver only runs a command with the transaction that is open. The one of the driver has to be given to Wrap.
    /// </summary>
    [Test]
    public void Transactions_Of_The_Driver()
    {
        using var raw = this.OpenRaw();
        var transaction = raw.BeginTransaction();

        using (var db = this.Database.Wrap(raw))
        {
            Assert.That(() => db.Insert(NewUser("a")), Throws.InvalidOperationException.With.Message.Contains("transaction"));
        }

        using (var db = this.Database.Wrap(raw, transaction))
        {
            db.Insert(NewUser("a"));
            transaction.Commit();
            Assert.That(db.CurrentTransaction, Is.Null);
            db.Insert(NewUser("b"));
        }

        using (var db = this.Database.Wrap(raw, transaction))
        {
            db.Insert(NewUser("c"));
            using var command = db.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = "SELECT 1";
            Assert.That(() => command.ExecuteScalar(), Throws.InvalidOperationException, "the transaction has ended");
        }

        Assert.That(this.Db.Count<User>(), Is.EqualTo(3));
    }

    [Test]
    public void A_Disposed_Connection_Can_Not_Be_Used_Again()
    {
        var raw = this.OpenRaw();
        raw.Dispose();
        var db = this.Database.Open();
        db.Close();
        db.Open();
        Assert.That(db.Scalar<int>("SELECT 1"), Is.EqualTo(1));
        db.Dispose();

        Assert.Multiple(() =>
        {
            Assert.That(() => this.Database.Wrap(raw), Throws.InvalidOperationException.With.Message.Contains("Closed"));
            Assert.That(() => raw.Open(), Throws.TypeOf<ObjectDisposedException>());
            Assert.That(() => db.Open(), Throws.TypeOf<ObjectDisposedException>());
        });
    }

    /// <summary>
    /// The server gives a result and no error if it stops one of these functions, so the command seems to be complete.
    /// </summary>
    [Test]
    public async Task A_Stopped_Function_Without_An_Error()
    {
        using var source = new CancellationTokenSource(400);
        var watch = Stopwatch.StartNew();
        await this.Db.ExecuteAsync("DO SLEEP(10)", token: source.Token);
        this.Db.OperationTimeout = 1;
        this.Db.Execute("DO SLEEP(10)");

        Assert.That(watch.Elapsed, Is.LessThan(TimeSpan.FromSeconds(8)));
        Assert.That(this.Db.Scalar<int>("SELECT 1"), Is.EqualTo(1));
    }

    /// <summary>
    /// Options that applications have in their configuration, with the names MySql.Data had for them.
    /// </summary>
    [Test]
    public void Options_Of_Existing_Connection_Strings()
    {
        var known = new MySqlConnectionStringBuilder(this.ConnectionString);
        var text = $"Data Source={known.Server};Port={known.Port};Initial Catalog={known.Database};UID={known.UserID};PWD={known.Password};CharSet=utf8;"
                   + "SslMode=None;AllowPublicKeyRetrieval=True;AllowLoadLocalInfile=True;Allow User Variables=True;Convert Zero Datetime=True;"
                   + "Allow Zero Datetime=False;Persist Security Info=False;Connect Timeout=30;Default Command Timeout=60;Pooling=True;Min Pool Size=0;"
                   + "Max Pool Size=20;Connection Lifetime=0;Connection Reset=True;Use Compression=False;Old Guids=False;Treat Tiny As Boolean=True;"
                   + "Keepalive=60;Protocol=Socket;Auto Enlist=False;Use Affected Rows=False;Interactive Session=False";
        using var db = new Database(this.Database.Dialect, text).Open();
        db.Insert(NewUser("😀"));

        Assert.That(db.Single<User>()!.Name, Is.EqualTo("😀"));
        Assert.That(db.Scalar<string>("SELECT @value := 'a'"), Is.EqualTo("a"));
    }

    [TestCase("Allow Batch=True")]
    [TestCase("Check Parameters=False")]
    [TestCase("Integrated Security=False")]
    [TestCase("Logging=False")]
    [TestCase("Procedure Cache Size=25")]
    [TestCase("Respect Binary Flags=False")]
    [TestCase("Ssl-Mode=None")]
    [TestCase("Use Performance Monitor=False")]
    public void Options_The_Driver_Does_Not_Know(string option)
    {
        var database = new Database(this.Database.Dialect, this.ConnectionString + ";" + option);
        var message = $"Option '{option.Split('=')[0]}' not supported.";

        Assert.That(() => database.Open(), Throws.ArgumentException.With.Message.StartsWith(message).IgnoreCase);
        Assert.That(async () => await database.OpenAsync(), Throws.ArgumentException.With.Message.StartsWith(message).IgnoreCase);
    }

    private async Task CheckLost(DatabaseTransaction transaction, bool isAsync, Exception error)
    {
        if (isAsync)
        {
            Assert.That(async () => await this.Db.InsertAsync(NewUser("late")), Throws.InvalidOperationException.With.InnerException.SameAs(error));
            Assert.That(async () => await transaction.CommitAsync(), Throws.InvalidOperationException.With.InnerException.SameAs(error));
            await transaction.RollbackAsync();
        }
        else
        {
            Assert.That(() => this.Db.Insert(NewUser("late")), Throws.InvalidOperationException.With.InnerException.SameAs(error));
            Assert.That(() => this.Db.InsertAll([NewUser("late"), NewUser("late")]), Throws.InvalidOperationException);
            Assert.That(() => transaction.Commit(), Throws.InvalidOperationException.With.InnerException.SameAs(error));
        }
    }

    private DatabaseConnection OpenWith(Action<MySqlConnectionStringBuilder> change)
    {
        var options = new MySqlConnectionStringBuilder(this.ConnectionString);
        change(options);

        return new Database(this.Database.Dialect, options.ConnectionString).Open();
    }

    /// <summary>
    /// The driver throws if it can't roll back, but the connection is closed then.
    /// </summary>
    [Test]
    public void A_Lost_Connection_Can_Be_Opened_Again()
    {
        this.Db.BeginTransaction();
        var id = this.Db.Scalar<long>("SELECT CONNECTION_ID()");

        using (var other = this.Database.Open())
        {
            other.Execute("KILL " + id);
        }

        Thread.Sleep(500);
        Assert.That(() => this.Db.Close(), Throws.Exception);
        Assert.That(this.Db.State, Is.EqualTo(System.Data.ConnectionState.Closed));
        this.Db.Open();
        Assert.That(this.Db.Scalar<int>("SELECT 1"), Is.EqualTo(1));
    }
}
