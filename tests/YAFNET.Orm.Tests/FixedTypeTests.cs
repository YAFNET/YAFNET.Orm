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
/// Reading from a driver whose columns have a type, and closing everything after an error. No database is needed.
/// </summary>
[TestFixture]
public class FixedTypeTests
{
    private FakeConnection connection = null!;

    private DatabaseConnection db = null!;

    [SetUp]
    public void Open()
    {
        this.connection = new FakeConnection();
        this.db = new Database(new FakeDialect(), string.Empty).Wrap(this.connection);
    }

    [TearDown]
    public void Close()
    {
        this.db.Dispose();
        this.connection.Dispose();
    }

    [Test]
    public void Numbers_Are_Converted()
    {
        Assert.Multiple(() =>
        {
            foreach (var number in new object[] { (sbyte)5, (byte)5, (short)5, (ushort)5, 5, 5u, 5L, 5ul, 5f, 5d, 5m })
            {
                var name = number.GetType().Name;
                Assert.That(this.Read<int>(number), Is.EqualTo(5), name);
                Assert.That(this.Read<long?>(number), Is.EqualTo(5), name);
                Assert.That(this.Read<short>(number), Is.EqualTo(5), name);
                Assert.That(this.Read<byte>(number), Is.EqualTo(5), name);
                Assert.That(this.Read<double>(number), Is.EqualTo(5), name);
                Assert.That(this.Read<float>(number), Is.EqualTo(5), name);
                Assert.That(this.Read<decimal>(number), Is.EqualTo(5), name);
                Assert.That(this.Read<bool>(number), Is.True, name);
                Assert.That(this.Read<string>(number), Is.EqualTo("5"), name);
                Assert.That(this.Read<UserFlags>(number), Is.EqualTo(UserFlags.Host | UserFlags.Guest), name);
                Assert.That(this.Read<object>(number), Is.EqualTo(number).And.TypeOf(number.GetType()), name);
            }

            Assert.That(this.Read<int>(true), Is.EqualTo(1));
            Assert.That(this.Read<bool>(false), Is.False);
            Assert.That(() => this.Read<int>(long.MaxValue), Throws.TypeOf<OverflowException>().With.Message.Contains("'c'"));
            Assert.That(() => this.Read<int>(1e20m), Throws.TypeOf<OverflowException>());
            Assert.That(() => this.Read<int>(1e20), Throws.TypeOf<OverflowException>());
            Assert.That(() => this.Read<int>("5"), Throws.TypeOf<InvalidCastException>().With.Message.Contains("'c'"));
            Assert.That(() => this.Read<DateTime>(5), Throws.TypeOf<InvalidCastException>());
        });
    }

    [Test]
    public void Other_Types_Are_Converted()
    {
        var key = Guid.NewGuid();
        var date = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);

        Assert.Multiple(() =>
        {
            Assert.That(this.Read<Guid>(key), Is.EqualTo(key));
            Assert.That(this.Read<Guid?>(key.ToString()), Is.EqualTo(key));
            Assert.That(this.Read<Guid>(key.ToByteArray()), Is.EqualTo(key));
            Assert.That(this.Read<string>(key), Is.EqualTo(key.ToString()));
            Assert.That(this.Read<byte[]>(new byte[] { 1, 2 }), Is.EqualTo(new byte[] { 1, 2 }));
            Assert.That(this.Read<Level>("Moderator"), Is.EqualTo(Level.Moderator));
            Assert.That(this.Read<char>("x"), Is.EqualTo('x'));

            Assert.That(this.Read<DateTime>(DateTime.SpecifyKind(date, DateTimeKind.Unspecified)), Is.EqualTo(date));
            Assert.That(this.Read<DateTime>(DateTime.SpecifyKind(date, DateTimeKind.Unspecified)).Kind, Is.EqualTo(DateTimeKind.Utc));
            Assert.That(((DateTime)this.Read<object>(DateTime.SpecifyKind(date, DateTimeKind.Unspecified))!).Kind, Is.EqualTo(DateTimeKind.Utc));
            Assert.That(this.Read<DateTime>(new DateTimeOffset(date).ToOffset(TimeSpan.FromHours(2))), Is.EqualTo(date));
        });
    }

    /// <summary>
    /// SELECT NULL has a type as well, most drivers say string.
    /// </summary>
    [TestCase(typeof(string))]
    [TestCase(typeof(int))]
    public void Null_Is_Read_From_A_Column_Of_Any_Type(Type type)
    {
        this.connection.SetNull("Joined", type);

        Assert.Multiple(() =>
        {
            Assert.That(this.db.Scalar<int>("x"), Is.Zero);
            Assert.That(this.db.Scalar<Guid?>("x"), Is.Null);
            Assert.That(this.db.Scalar<byte[]>("x"), Is.Null);
            Assert.That(this.db.Scalar<Level>("x"), Is.EqualTo(Level.New));
            Assert.That(this.db.Single<User>("x")!.Joined, Is.EqualTo(default(DateTime)));
            Assert.That(this.db.Scalar<object>("x"), Is.Null);
        });
    }

    /// <summary>
    /// A debugger shows every exception, also one that is caught. The message for a value is only thrown when there is one.
    /// </summary>
    [Test]
    public void Null_Of_Another_Type_Throws_Nothing_Inside()
    {
        var thread = Environment.CurrentManagedThreadId;
        var thrown = new List<Exception>();
        this.connection.SetNull("Date", typeof(int));
        AppDomain.CurrentDomain.FirstChanceException += Add;

        try
        {
            Assert.That(this.db.Single<WithDate>("x")!.Date, Is.Null);
        }
        finally
        {
            AppDomain.CurrentDomain.FirstChanceException -= Add;
        }

        Assert.That(thrown, Is.Empty);

        this.connection.SetRow(("Date", 5));
        Assert.That(() => this.db.Single<WithDate>("x"), Throws.TypeOf<InvalidCastException>().With.Message.Contains("'Date'").And.Message.Contains("System.Int32 can't be read as System.DateTime"));

        void Add(object? sender, System.Runtime.ExceptionServices.FirstChanceExceptionEventArgs e)
        {
            if (Environment.CurrentManagedThreadId == thread)
            {
                thrown.Add(e.Exception);
            }
        }
    }

    /// <summary>
    /// The same names with other types need another compiled reader.
    /// </summary>
    [Test]
    public void The_Type_Of_A_Column_Belongs_To_The_Layout()
    {
        this.connection.SetRow(("UserID", 5), ("Name", "a"));
        var first = this.db.Single<User>("x");
        this.connection.SetRow(("UserID", 6L), ("Name", "b"));
        var second = this.db.Single<User>("x");

        Assert.That((first!.ID, second!.ID, second.Name), Is.EqualTo((5, 6, "b")));
    }

    [Test]
    public void A_Dialect_Without_Driver_Can_Not_Open()
    {
        Assert.That(() => new Database(new FakeDialect(), "x").Open(), Throws.TypeOf<NotSupportedException>().With.Message.Contains("Wrap"));
    }

    [Test]
    public async Task Synchronous_And_Asynchronous_Calls_Stay_Apart()
    {
        this.connection.SetRow(("UserID", 5));
        this.db.Select<User>("x");
        this.db.Execute("x");
        var rows = await this.db.SelectAsync<User>("x");
        var count = await this.db.ExecuteAsync("x");

        Assert.Multiple(() =>
        {
            Assert.That(rows.Single().ID, Is.EqualTo(5));
            Assert.That(count, Is.Zero, "-1 is no number of rows");
            Assert.That(this.connection.Commands.Select(x => (x.SyncCalls, x.AsyncCalls)), Is.EqualTo(new[] { (1, 0), (1, 0), (0, 1), (0, 1) }));
        });

        this.EnsureClosed();
    }

    [Test]
    public void Commands_And_Readers_Are_Closed_After_An_Error()
    {
        // the row can't be read
        this.connection.SetRow(("UserID", long.MaxValue));
        Assert.That(() => this.db.Select<User>("x"), Throws.TypeOf<OverflowException>());
        Assert.That(async () => await this.db.SelectAsync<User>("x"), Throws.TypeOf<OverflowException>());
        Assert.That(() => this.db.Single<User>("x"), Throws.TypeOf<OverflowException>());
        Assert.That(this.connection.Commands, Has.All.Property("Reader").Not.Null);

        // the row reader can't be compiled
        this.connection.SetRow(("unknown", 1));
        Assert.That(() => this.db.Select<User>("x"), Throws.InvalidOperationException);
        Assert.That(async () => await this.db.SelectAsync<User>("x"), Throws.InvalidOperationException);

        // the command fails
        this.connection.Error = new TimeoutException();
        Assert.That(() => this.db.Select<User>("x"), Throws.TypeOf<TimeoutException>());
        Assert.That(async () => await this.db.SelectAsync<User>("x"), Throws.TypeOf<TimeoutException>());
        Assert.That(() => this.db.Execute("x"), Throws.TypeOf<TimeoutException>());
        Assert.That(async () => await this.db.ExecuteAsync("x"), Throws.TypeOf<TimeoutException>());

        // the callback fails
        this.connection.Error = null;
        this.db.BeforeExecute = _ => throw new TimeoutException();
        Assert.That(() => this.db.Execute("x"), Throws.TypeOf<TimeoutException>());

        Assert.That(this.connection.Commands, Has.Count.EqualTo(10));
        this.EnsureClosed();
    }

    [Test]
    public void A_Command_Is_Closed_If_A_Parameter_Fails()
    {
        using var other = new Database(new DialectWithoutParameters(), string.Empty).Wrap(this.connection);

        Assert.That(() => other.Execute("a = @a", new { a = 1 }), Throws.TypeOf<NotSupportedException>());
        Assert.That(this.connection.Commands, Has.Count.EqualTo(1));
        this.EnsureClosed();
    }

    [Test]
    public void The_Database_Of_The_Connection_Can_Change()
    {
        this.db.ChangeDatabase("other");

        Assert.That((this.connection.Database, this.db.Database), Is.EqualTo(("other", "other")));
    }

    [Test]
    public void No_Key_For_A_New_Row()
    {
        this.connection.Result = new System.Data.DataTable { Columns = { { "UserID", typeof(int) } } };

        Assert.That(() => this.db.Insert(new User(), true), Throws.InvalidOperationException.With.Message.Contains("no key for the new row of User"));
    }

    [Test]
    public void Values_That_Do_Not_Fit()
    {
        Assert.That(() => this.Read<float>(1e300), Throws.TypeOf<OverflowException>());
        Assert.That(this.Read<float>(double.PositiveInfinity), Is.EqualTo(float.PositiveInfinity));
        Assert.That(() => this.Read<char>("xy"), Throws.TypeOf<FormatException>().With.Message.Contains("single character"));
    }

    [Test]
    public async Task Scalar_Without_Columns()
    {
        this.connection.Result = new System.Data.DataTable();

        for (var i = 0; i < 2; i++)
        {
            Assert.That(this.db.Scalar<int>("x"), Is.Zero);
            Assert.That(await this.db.ScalarAsync<int>("x"), Is.Zero);
            Assert.That(this.db.Scalar<string>("x"), Is.Null);
            Assert.That(await this.db.ScalarAsync<DateTime?>("x"), Is.Null);

            // PostgreSQL can have rows without columns
            this.connection.Result.Rows.Add();
        }

        Assert.That(() => this.db.Column<int>("x"), Throws.InvalidOperationException.With.Message.Contains("Execute"));
        this.EnsureClosed();
    }

    [Test]
    public void Parameters_Of_The_Driver()
    {
        this.db.Execute("a = @a AND b = @b AND a <> @a", new Dictionary<string, object?> { ["a"] = Level.Member, ["b"] = null });
        var command = this.connection.Commands.Single();

        Assert.Multiple(() =>
        {
            Assert.That(command.CommandText, Is.EqualTo("a = @a AND b = @b AND a <> @a"));
            Assert.That(command.Parameters.Cast<FakeParameter>().Select(x => (x.ParameterName, x.Value)), Is.EqualTo(new[] { ("@a", (object)1), ("@b", DBNull.Value) }));
        });
    }

    [Test]
    public void A_Null_Has_The_Type_Of_Its_Property()
    {
        var dialect = new DialectWithTypes();
        using var other = new Database(dialect, string.Empty).Wrap(this.connection);
        other.Execute("@a, @b, @c", new { a = (DateTimeOffset?)null, b = (TimeSpan?)null, c = (Level?)null });

        Assert.That(dialect.Types, Is.EqualTo(new[] { typeof(DateTime), typeof(long), typeof(int) }));
    }

    [Test]
    public void SelectMulti_Needs_All_Columns()
    {
        this.connection.SetRow(("TopicID", 1));
        var query = this.db.From<Topic>().Join<Forum>((t, f) => t.ForumID == f.ID);

        Assert.That(
            () => this.db.SelectMulti<Topic, Forum>(query),
            Throws.InvalidOperationException.With.Message.Contains("The result has 1 columns, Topic, Forum have 11"));
        this.EnsureClosed();
    }

    [Test]
    public void A_Reference_Needs_A_Setter()
    {
        this.connection.SetRow(("ID", 1), ("ForumID", 2));

        Assert.That(
            () => this.db.LoadSelect<WithReadOnlyReference>(),
            Throws.InvalidOperationException.With.Message.Contains("WithReadOnlyReference.Forum has no public setter"));
    }

    /// <summary>
    /// The key of the cached row readers, the class is internal.
    /// </summary>
    [Test]
    public void Layouts_With_The_Same_Columns_Are_Equal()
    {
        var first = ReadLayout("a", typeof(int));
        string[] names = ["a"];

        Assert.Multiple(() =>
        {
            Assert.That(first.Equals(ReadLayout("a", typeof(int))), Is.True);
            Assert.That(first.GetHashCode(), Is.EqualTo(ReadLayout("a", typeof(int)).GetHashCode()));
            Assert.That(first.Equals(ReadLayout("A", typeof(int))), Is.False);
            Assert.That(first.Equals(ReadLayout("a", typeof(long))), Is.False);
            Assert.That(first.Equals("a"), Is.False);

            // a driver without fixed types, and names that are used again
            Assert.That(first.Equals(ReadLayout("a", typeof(int), new DialectWithoutFixedTypes())), Is.False);
            Assert.That(ReadLayout("a", typeof(int), new DialectWithoutFixedTypes()).Equals(first), Is.False);
            Assert.That(ReadLayout("a", typeof(int), new DialectWithoutFixedTypes()).Equals(ReadLayout("a", typeof(long), new DialectWithoutFixedTypes())), Is.True);
            Assert.That(ReadLayout("a", typeof(int), null, names).Equals(ReadLayout("a", typeof(int), null, names)), Is.True);
            Assert.That(first.Equals(ReadLayout("a", typeof(int), null, null, typeof(Forum))), Is.False);
            Assert.That(first.Equals(ReadLayout("a", typeof(int), null, null, typeof(User), 1)), Is.False);
        });

        static object ReadLayout(string name, Type type, Dialect? dialect = null, string[]? names = null, Type? result = null, int shapeNumber = 0)
        {
            var assembly = typeof(Dialect).Assembly;
            var shape = Enum.ToObject(assembly.GetType("YAF.Orm.Reading.RowShape", true)!, shapeNumber);
            using var reader = new System.Data.DataTable { Columns = { { name, type } } }.CreateDataReader();

            return assembly.GetType("YAF.Orm.Reading.RowLayout", true)!.GetMethod("Read")!.Invoke(null, [dialect ?? new FakeDialect(), reader, result ?? typeof(User), shape, names])!;
        }
    }

    private T? Read<T>(object value)
    {
        this.connection.SetRow(("c", value));

        return this.db.Scalar<T>("x");
    }

    private void EnsureClosed()
    {
        Assert.That(this.connection.Commands, Has.All.Property("IsDisposed").True);
        Assert.That(this.connection.Commands.Where(x => x.Reader != null).Select(x => x.Reader!.IsClosed), Has.All.True);
    }

    private sealed class WithDate
    {
        public DateTime? Date { get; set; }
    }

    private sealed class WithReadOnlyReference
    {
        public int ID { get; set; }

        [Attributes.References(typeof(Forum))]
        public int ForumID { get; set; }

        [Attributes.Reference]
        public Forum? Forum { get; private set; }
    }

    private sealed class DialectWithTypes : FakeDialect
    {
        public List<Type> Types { get; } = [];

        protected override void SetParameter(System.Data.Common.DbParameter parameter, SqlParameterValue value)
        {
            this.Types.Add(GetParameterType(value));
            base.SetParameter(parameter, value);
        }
    }

    private sealed class DialectWithoutFixedTypes : FakeDialect
    {
        protected override bool HasFixedColumnTypes => false;
    }

    private sealed class DialectWithoutParameters : FakeDialect
    {
        protected override void SetParameter(System.Data.Common.DbParameter parameter, SqlParameterValue value)
        {
            throw new NotSupportedException();
        }
    }
}