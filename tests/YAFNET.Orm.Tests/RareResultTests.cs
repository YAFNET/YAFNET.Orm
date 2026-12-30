// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections;
using System.Collections.Generic;
using System.Data;
using System.Linq;

using NUnit.Framework;

using YAF.Orm.Attributes;

namespace YAF.Orm.Tests;

/// <summary>
/// Results, connections and transactions as only some drivers have them. No database is needed.
/// </summary>
[TestFixture]
public class RareResultTests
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
    public void The_First_Of_Two_Columns_With_One_Name_Is_Read()
    {
        // the DataTable of the tests has no two columns with the same name, a query has; the class is internal
        var create = typeof(Dialect).Assembly.GetType("YAF.Orm.Reading.DynamicRow", true)!.GetMethod("Create")!;
        var row = (IDictionary<string, object?>)create.Invoke(null, [new[] { "a", "a", "b" }, new object?[] { 1, 2, 3 }])!;

        Assert.That(row, Is.EqualTo(new Dictionary<string, object?> { ["a"] = 1, ["b"] = 3 }));
    }

    [Test]
    public void Two_Properties_For_One_Column()
    {
        this.connection.SetRow(("Name", "a"), ("Second", "b"));
        var row = this.db.Single<TwoNames>("x")!;

        Assert.That((row.First, row.Second), Is.EqualTo(("a", "b")));
    }

    [Test]
    public void The_Class_Of_A_Row_Can_Be_Created()
    {
        this.connection.SetRow(("ID", 5));

        Assert.Multiple(() =>
        {
            Assert.That(this.db.Select<Pair>("x").Single().ID, Is.EqualTo(5));
            Assert.That(this.db.Select<int?>("x"), Is.EqualTo(new int?[] { 5 }));
            Assert.That(this.db.Select<int>("x"), Is.EqualTo(new[] { 5 }));
            Assert.That(() => this.db.Select<AbstractRow>("x"), Throws.InvalidOperationException.With.Message.Contains("can't be created"));
            Assert.That(() => this.db.Select<RowWithoutConstructor>("x"), Throws.InvalidOperationException.With.Message.Contains("can't be created"));
        });
    }

    [Test]
    public void Types_Of_A_Driver_Are_Converted()
    {
        var date = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);

        Assert.Multiple(() =>
        {
            Assert.That(this.Read<DateTimeOffset>(date), Is.EqualTo(new DateTimeOffset(date)));
            Assert.That(() => this.Read<DateTimeOffset>(5), Throws.TypeOf<InvalidCastException>());
            Assert.That(() => this.Read<Version>(date), Throws.InvalidOperationException);
            Assert.That(() => this.Read<int>(Level.Member), Throws.TypeOf<InvalidCastException>(), "an enum of the driver is no number");
        });
    }

    [Test]
    public void DbNull_Is_Null_In_A_Condition()
    {
        this.connection.SetRow(("Name", "a"));
        this.db.Where<User>(new Hashtable { ["Name"] = DBNull.Value });

        Assert.That(this.connection.Commands.Single().CommandText, Does.EndWith("\"Name\" IS NULL"));
    }

    [Test]
    public void Rows_Of_A_Class_Without_A_Table_In_The_Query()
    {
        this.connection.SetRow(("ForumID", 5));
        var query = this.db.From<Topic>().RawJoin("INNER JOIN x ON 1 = 1").Join<User>((t, u) => u.ID == t.UserID);

        Assert.That(this.db.Select<Forum>(query).Single().ID, Is.EqualTo(5));
        Assert.That(this.connection.Commands.Last().CommandText, Does.StartWith("SELECT \"yaf_Topic\"."), "Forum is not joined");

        this.connection.SetRow(("UserID", 6));
        Assert.That(this.db.Select<User>(query.Join<Forum>((t, f) => f.ID == t.ForumID)).Single().ID, Is.EqualTo(6));
        Assert.That(this.connection.Commands.Last().CommandText, Does.StartWith("SELECT \"yaf_User\"."));
    }

    [Test]
    public void Several_Entities_With_A_Selected_Text()
    {
        this.connection.SetRow(("UserID", 1), ("RoleID", 2), ("OtherUserID", 3), ("OtherRoleID", 4));
        var query = this.db.From<UserRole>().Join<UserRole>((a, b) => a.UserID == b.RoleID, "b").Select("*");
        var (first, second) = this.db.SelectMulti<UserRole, UserRole>(query).Single();

        Assert.That((first.UserID, first.RoleID, second.UserID, second.RoleID), Is.EqualTo((1, 2, 3, 4)));
    }

    /// <summary>
    /// A database can find rows for other keys, for example with another collation. They belong to none of the entities.
    /// </summary>
    [Test]
    public void A_Row_That_Was_Not_Asked_For_Is_No_Reference()
    {
        this.connection.SetRow(("ID", 1), ("ParentID", 2), ("ForumID", 7));
        var row = this.db.LoadSelect<Child>().Single();

        Assert.That((row.ParentID, row.Parent), Is.EqualTo((2, (Parent?)null)));
    }

    /// <summary>
    /// A list has no row whose foreign key is NULL.
    /// </summary>
    [Test]
    public void A_Row_Without_A_Key_Belongs_To_No_List()
    {
        this.connection.Result = new DataTable { Columns = { { "ID", typeof(int) }, { "ParentID", typeof(int) } } };
        this.connection.Result.Rows.Add(1, DBNull.Value);
        this.connection.Result.Rows.Add(2, 1);
        var rows = this.db.LoadSelect<TreeNode>();

        Assert.That(rows[0].Children!.Select(row => row.ID), Is.EqualTo(new[] { 2 }));
        Assert.That(rows[1].Children, Is.Empty);
    }

    [Test]
    public void The_Foreign_Key_Of_A_Reference_Has_To_Be_Clear()
    {
        this.connection.SetRow(("ID", 1), ("ParentID", 1), ("OwnerID", 1), ("OtherID", 1));

        Assert.Multiple(() =>
        {
            Assert.That(this.db.LoadSelect<WithTwoKeys>().Single().Owner!.ID, Is.EqualTo(1));
            Assert.That(() => this.db.LoadSelect<WithoutKey>(), Throws.InvalidOperationException.With.Message.Contains("needs a property with References"));
            Assert.That(() => this.db.LoadSelect<WithWrongName>(), Throws.InvalidOperationException.With.Message.Contains("belongs to the reference Someone"));
            Assert.That(() => this.db.LoadSelect<WithList>(), Throws.InvalidOperationException.With.Message.Contains("belongs to the reference."));
        });
    }

    [Test]
    public void An_Upsert_Looks_At_The_Key()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Runs(new User()), Is.EqualTo("INSERT"));
            Assert.That(Runs(new User { ID = 5 }), Does.StartWith("UPDATE"));
            Assert.That(Runs(new LongKey()), Is.EqualTo("INSERT"));
            Assert.That(Runs(new LongKey { ID = 5 }), Does.StartWith("UPDATE"));
            Assert.That(Runs(new OptionalKey()), Is.EqualTo("INSERT"));
            Assert.That(Runs(new OptionalKey { ID = 0 }), Is.EqualTo("INSERT"));
            Assert.That(Runs(new OptionalKey { ID = 5 }), Does.StartWith("UPDATE"));
            Assert.That(Runs(new UserForum()), Does.StartWith("UPDATE"), "a composite key is never generated");
            Assert.That(Runs(new Parent()), Does.StartWith("UPDATE"), "the application gives the key");
        });

        string Runs<T>(T entity)
            where T : class
        {
            this.connection.Commands.Clear();
            this.db.Upsert(entity);

            return string.Join(" ", this.connection.Commands.Select(command => command.CommandText.Split(' ')[0]));
        }
    }

    /// <summary>
    /// The first error has ended the transaction, the one after it only says that it is gone.
    /// </summary>
    [Test]
    public void The_First_Error_Explains_A_Lost_Transaction()
    {
        var dialect = new DialectThatEnds();
        using var other = new Database(dialect, string.Empty).Wrap(this.connection);
        using var transaction = other.BeginTransaction();
        var isNested = false;

        other.BeforeExecute = _ =>
        {
            if (!isNested)
            {
                isNested = true;
                this.connection.Error = new TimeoutException("first");
                Assert.That(() => other.Execute("inner"), Throws.TypeOf<TimeoutException>());
                this.connection.Error = new TimeoutException("second");
            }
        };

        Assert.That(() => other.Execute("outer"), Throws.TypeOf<TimeoutException>().With.Message.EqualTo("second"));
        Assert.That(() => other.Execute("next"), Throws.InvalidOperationException.With.InnerException.Message.EqualTo("first"));
    }

    [TestCase(ConnectionState.Closed, true)]
    [TestCase(ConnectionState.Broken, true)]
    [TestCase(ConnectionState.Executing, false)]
    public void The_State_Of_The_Connection_Ends_A_Transaction(ConnectionState state, bool isEnded)
    {
        using var transaction = this.db.BeginTransaction();
        this.connection.ChangeState(state);

        Assert.That(this.db.CurrentTransaction == null, Is.EqualTo(isEnded));
    }

    [Test]
    public void Wrap_Knows_The_Transaction_Of_A_Wrapped_Connection()
    {
        using var transaction = this.db.BeginTransaction();
        var database = new Database(new FakeDialect(), string.Empty);
        using var known = database.Wrap(this.db);
        using var given = database.Wrap(this.db, transaction);

        Assert.That((known.CurrentTransaction, given.CurrentTransaction), Is.EqualTo((transaction, transaction)));
        Assert.That(() => database.Wrap(new StrangeConnection()), Throws.ArgumentException.With.Message.Contains(nameof(StrangeConnection)));
    }

    /// <summary>
    /// What the databases do differently, each with the schema of its own.
    /// </summary>
    [TestCaseSource(typeof(Check), nameof(Check.Dialects))]
    public void Changes_Of_A_Table(Dialect dialect)
    {
        using var other = new Database(new DialectWithSchema(dialect), string.Empty).Wrap(this.connection);
        this.connection.SetRow(("Name", "other"));
        var canAlter = dialect.Kind != DatabaseKind.Sqlite;

        Assert.That(
            () => other.AlterColumn<Child>(x => x.ParentID),
            canAlter ? Throws.InvalidOperationException.With.Message.Contains("is not in the database") : Throws.TypeOf<NotSupportedException>().With.Message.Contains("RebuildTable"));

        this.connection.Commands.Clear();
        other.AddColumn<Child>(x => x.ParentID);
        Assert.That(this.connection.Commands.Single().CommandText, canAlter ? Does.Not.Contain("REFERENCES") : Does.Contain("REFERENCES"));

        Assert.That(other.DropFunction("f"), Is.EqualTo(canAlter));
        Assert.That(this.connection.Commands.Any(command => command.CommandText == "DROP FUNCTION other"), Is.EqualTo(canAlter));
    }

#if !NET481

    [TestCaseSource(typeof(Check), nameof(Check.Dialects))]
    public void An_Activity_Has_The_Name_Of_The_Database(Dialect dialect)
    {
        var names = new List<object?>();
        using var listener = new System.Diagnostics.ActivityListener
        {
            ShouldListenTo = source => source.Name == Database.ActivitySourceName,
            Sample = (ref System.Diagnostics.ActivityCreationOptions<System.Diagnostics.ActivityContext> _) => System.Diagnostics.ActivitySamplingResult.AllData,
            ActivityStopped = activity => names.Add(activity.GetTagItem("db.system.name"))
        };
        System.Diagnostics.ActivitySource.AddActivityListener(listener);

        using var other = new Database(new DialectWithSchema(dialect), string.Empty).Wrap(this.connection);
        other.Execute("x");

        Assert.That(names, Is.EqualTo(new[] { dialect.Kind switch
        {
            DatabaseKind.SqlServer => "microsoft.sql_server",
            DatabaseKind.MySql => "mysql",
            DatabaseKind.PostgreSql => "postgresql",
            _ => "sqlite"
        } }));
    }

#endif

    private T? Read<T>(object value)
    {
        this.connection.SetRow(("c", value));

        return this.db.Scalar<T>("x");
    }

    private struct Pair
    {
        public int ID { get; set; }
    }

    private abstract class AbstractRow
    {
        public int ID { get; set; }
    }

    private sealed class RowWithoutConstructor(int id)
    {
        public int ID { get; set; } = id;
    }

    private sealed class TwoNames
    {
        [Alias("Name")]
        public string? First { get; set; }

        [Alias("Name")]
        public string? Second { get; set; }
    }

    private sealed class LongKey
    {
        [AutoIncrement]
        public long ID { get; set; }

        public string? Name { get; set; }
    }

    private sealed class OptionalKey
    {
        [AutoIncrement]
        public int? ID { get; set; }

        public string? Name { get; set; }
    }

    private sealed class Parent
    {
        [PrimaryKey]
        public int ID { get; set; }

        public string? Name { get; set; }
    }

    private sealed class Child
    {
        [PrimaryKey]
        public int ID { get; set; }

        [References(typeof(Parent))]
        public int ParentID { get; set; }

        [Reference]
        public Parent? Parent { get; set; }
    }

    private sealed class TreeNode
    {
        [PrimaryKey]
        public int ID { get; set; }

        [References(typeof(TreeNode))]
        public int? ParentID { get; set; }

        [Reference]
        public List<TreeNode>? Children { get; set; }
    }

    private sealed class WithTwoKeys
    {
        [PrimaryKey]
        public int ID { get; set; }

        [References(typeof(Parent))]
        public int OwnerID { get; set; }

        [References(typeof(Parent))]
        public int OtherID { get; set; }

        [Reference]
        public Parent? Owner { get; set; }
    }

    private sealed class WithWrongName
    {
        [PrimaryKey]
        public int ID { get; set; }

        [References(typeof(Parent))]
        public int OwnerID { get; set; }

        [References(typeof(Parent))]
        public int OtherID { get; set; }

        [Reference]
        public Parent? Someone { get; set; }
    }

    private sealed class WithoutKey
    {
        [PrimaryKey]
        public int ID { get; set; }

        [Reference]
        public Parent? Parent { get; set; }
    }

    private sealed class WithList
    {
        [PrimaryKey]
        public int ID { get; set; }

        [Reference]
        public List<ListItem>? Items { get; set; }
    }

    private sealed class ListItem
    {
        [PrimaryKey]
        public int ID { get; set; }

        [References(typeof(WithList))]
        public int OwnerID { get; set; }

        [References(typeof(WithList))]
        public int OtherID { get; set; }
    }

    /// <summary>
    /// Has the kind and the schema of a database, but works with every connection.
    /// </summary>
    private sealed class DialectWithSchema(Dialect dialect) : FakeDialect
    {
        public override DatabaseKind Kind => dialect.Kind;

        protected override Schemas.SchemaDialect CreateSchemaDialect()
        {
            return dialect.Schema;
        }
    }

    private sealed class DialectThatEnds : FakeDialect
    {
        protected override bool EndsTransaction(Exception exception)
        {
            return true;
        }
    }

    /// <summary>
    /// A connection that is not one of ADO.NET, for example of a tool that measures the commands.
    /// </summary>
    private sealed class StrangeConnection : IDbConnection
    {
        [System.Diagnostics.CodeAnalysis.AllowNull]
        public string ConnectionString { get; set; } = string.Empty;

        public int ConnectionTimeout => 0;

        public string Database => string.Empty;

        public ConnectionState State => ConnectionState.Open;

        public IDbTransaction BeginTransaction() => throw new NotSupportedException();

        public IDbTransaction BeginTransaction(IsolationLevel il) => throw new NotSupportedException();

        public void ChangeDatabase(string databaseName) => throw new NotSupportedException();

        public void Close() => throw new NotSupportedException();

        public IDbCommand CreateCommand() => throw new NotSupportedException();

        public void Open() => throw new NotSupportedException();

        public void Dispose()
        {
            // nothing is open
        }
    }
}
