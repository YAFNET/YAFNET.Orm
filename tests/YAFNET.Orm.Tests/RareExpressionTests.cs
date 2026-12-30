// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Linq.Expressions;

using NUnit.Framework;

namespace YAF.Orm.Tests;

/// <summary>
/// Forms of an expression that are rare in an application: known values at unusual places, and calls that only look like a known one.
/// </summary>
[TestFixture]
public class RareExpressionTests
{
    private static int Board { get; set; } = 5;

    private int OwnBoard { get; set; } = 6;

    [Test]
    public void A_Known_Condition_On_Each_Side()
    {
        var isKnown = false;

        Check.Where(q => q.Where(x => (isKnown ? x.IsActive : true) && x.ID == 1), "[UserID] = @p0");
        Check.Where(q => q.Where(x => (isKnown ? x.IsActive : false) && x.ID == 1), "1 = 0");
        Check.Where(q => q.Where(x => x.ID == 1 && (isKnown ? x.IsActive : true)), "[UserID] = @p0");
        Check.Where(q => q.Where(x => x.ID == 1 && (isKnown ? x.IsActive : false)), "1 = 0");
        Check.Where(q => q.Where(x => (isKnown ? x.IsActive : true) || x.ID == 1), "1 = 1");
        Check.Where(q => q.Where(x => (isKnown ? x.IsActive : false) || x.ID == 1), "[UserID] = @p0");
        Check.Where(q => q.Where(x => x.ID == 1 || (isKnown ? x.IsActive : true)), "1 = 1");
        Check.Where(q => q.Where(x => x.ID == 1 || (isKnown ? x.IsActive : false)), "[UserID] = @p0");
        Check.Where(q => q.Where(x => (isKnown ? x.IsActive : true) ? x.ID == 1 : x.ID == 2), "[UserID] = @p0");
        Check.Where(q => q.Where(x => (isKnown ? x.IsActive : false) ? x.ID == 1 : x.ID == 2), "[UserID] = @p0");
    }

    /// <summary>
    /// The conditions of several calls are joined, too.
    /// </summary>
    [Test]
    public void A_Known_Condition_In_A_Call_Of_Its_Own()
    {
        var isOn = true;

        Check.Where(q => q.Where(x => isOn).Where(x => x.ID == 1), "[UserID] = @p0");
        Check.Where(q => q.Where(x => !isOn).Where(x => x.ID == 1), "1 = 0");
        Check.Where(q => q.Where(x => isOn).Or(x => x.ID == 1), "1 = 1");
        Check.Where(q => q.Where(x => !isOn).Or(x => x.ID == 1), "[UserID] = @p0");
    }

    [Test]
    public void Null_Of_A_Calculation_And_Of_A_Condition()
    {
        bool? unknown = null;

        Check.Where(q => q.Where(x => (x.RankID + 1) == null), "([RankID] + @p0) IS NULL");
        Assert.That(Text(Check.SqlServer, x => (x.ID == 1) == unknown), Does.StartWith("CASE WHEN [UserID] = @p0").And.EndWith("END IS NULL"));
        Check.Where(q => q.Where(x => (object)x.Name == DBNull.Value), "[Name] IS NULL");
    }

    [Test]
    public void Null_As_A_Text_That_Is_Searched()
    {
        string? nothing = null;
        var statement = Check.Sqlite.From<User>().Where(x => x.Name.Contains(nothing!)).Select("1").ToSql();

        Assert.That(Check.Values(statement), Is.EqualTo(new object?[] { null }));
    }

    [Test]
    public void The_Text_Of_Another_Column_Is_Searched()
    {
        var starts = Text(Check.PostgreSql, x => x.Name.StartsWith(x.Email!));
        var ends = Text(Check.PostgreSql, x => x.Name.EndsWith(x.Email!));
        var contains = Text(Check.PostgreSql, x => x.Name.Contains(x.Email!));

        Assert.Multiple(() =>
        {
            Assert.That(starts, Does.Contain("|| '%'").And.Not.Contain("'%' ||"));
            Assert.That(ends, Does.Contain("'%' ||").And.Not.Contain("|| '%'"));
            Assert.That(contains, Does.Contain("'%' ||").And.Contain("|| '%'"));
        });
    }

    [Test]
    public void Methods_With_Other_Arguments_Have_No_Sql()
    {
        var culture = CultureInfo.InvariantCulture;

        Assert.Multiple(() =>
        {
            Rejects(x => x.Name.ToLower(culture) == "a");
            Rejects(x => x.Name.ToUpper(culture) == "A");
            Rejects(x => x.Name.Trim('a') == "b");
            Rejects(x => x.Name.StartsWith("a", StringComparison.Ordinal));
            Rejects(x => x.Name.EndsWith("a", StringComparison.Ordinal));
            Rejects(x => x.Name.Replace("a", "b") == "b");
            Rejects(x => x.Name.PadLeft(5) == "b");
            Rejects(x => x.Name.PadRight(5) == "b");
            Rejects(x => x.Name.TrimStart() == "b");
            Rejects(x => x.Name.TrimEnd() == "b");
            Rejects(x => x.Name.Insert(1, "a") == "b");
            Rejects(x => x.Name.Remove(1) == "b");
            Rejects(x => x.Name.Normalize() == "b");
            Rejects(x => x.Name.IsNormalized());
            Rejects(x => x.Name.CompareTo("a") == 0);
            Rejects(x => x.Name.LastIndexOf('a') == 0);
            Rejects(x => string.Concat(x.Name, x.Email) == "b");
            Rejects(x => string.IsNullOrWhiteSpace(x.Name));
            Rejects(x => string.Join(",", new[] { x.Name, x.Email }) == "b");
#if !NET481
            Rejects(x => x.Name.Contains("a", StringComparison.Ordinal));
#endif
        });
    }

    [Test]
    public void Only_The_Contains_Of_A_List_Is_Known()
    {
        var ids = new[] { 1, 2 };
        var numbers = new Numbers();
        IEqualityComparer<int>? none = null;

        Check.Where(q => q.Where(x => Enumerable.Contains(ids, x.ID, none)), "[UserID] IN (@p0, @p1)");
        Check.Where(q => q.Where(x => Enumerable.Contains(Numbers.Of(3), x.ID)), "[UserID] IN (@p0)");
        Check.Where(q => q.Where(x => Enumerable.Contains(Numbers.Between(3, 5), x.ID)), "[UserID] IN (@p0, @p1, @p2)");
        Check.Where(q => q.Where(x => Enumerable.Contains(numbers.All(), x.ID)), "[UserID] IN (@p0, @p1)");
        Check.Where(q => q.Where(x => Enumerable.Contains((int[])numbers, x.ID)), "[UserID] IN (@p0, @p1)");

        Assert.Multiple(() =>
        {
            Rejects(x => numbers.Contains(x.ID));
            Rejects(x => numbers.Contains(x.ID, 5));
            Rejects(x => Numbers.Contains(ids, x.ID, null));
            Rejects(x => Enumerable.Contains(ids, x.ID, x.IsActive ? null : EqualityComparer<int>.Default));
        });
    }

    [Test]
    public void Numbers_Of_Several_Types()
    {
        var isKnown = false;

        Assert.Multiple(() =>
        {
            Assert.That(OfAttachment(x => x.Size % 2 == 1), Does.Contain("[Size]"));
            Assert.That(OfAttachment(x => (ulong)x.Bytes == 5), Does.EndWith("[Bytes] = @p0"));
            Assert.That(Text(Check.SqlServer, x => (ulong)(long)x.ID == 5), Is.EqualTo("[UserID] = @p0"));
            Assert.That(OfAttachment(x => (short)x.Bytes == 5), Does.EndWith("[Bytes] = @p0"));
            Assert.That(Text(Check.SqlServer, x => (isKnown ? x.RankID : null) == (long?)x.ID), Is.EqualTo("[UserID] IS NULL"));
            Assert.That(Text(Check.SqlServer, x => ~x.Flags == 5), Is.EqualTo("(~[Flags]) = @p0"));
            Assert.That(Text(Check.SqlServer, x => (!x.IsDirty) == true), Is.EqualTo("[IsDirty] = 0"));
        });

        static string OfAttachment(Expression<Func<Attachment, bool>> condition)
        {
            return Check.SqlServer.From<Attachment>().Where(condition).Select("1").ToSql().Text;
        }
    }

    /// <summary>
    /// In SQL such a comparison is never true.
    /// </summary>
    [Test]
    public void Less_Or_Greater_Than_Null()
    {
        DateTime? never = null;
        int? nothing = null;

        Check.Where(q => q.Where(x => x.ID > nothing), "[UserID] > NULL");
        Check.Where(q => q.Where(x => nothing < x.ID), "NULL < [UserID]");
        Assert.That(Text(Check.SqlServer, x => x.Joined > never), Is.EqualTo("[Joined] > NULL"));
    }

    [Test]
    public void Texts_Are_Joined()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Text(Check.PostgreSql, x => x.Name + (x.Email ?? "a") == "b"), Does.Contain("COALESCE(\"Name\", '')").And.Contain("COALESCE(COALESCE(\"Email\", @p0), '')"));
            Assert.That(Text(Check.PostgreSql, x => x.Name + x.Email + "c" == "b"), Does.Not.Contain("COALESCE((").And.Not.Contain("COALESCE(COALESCE"));
            Assert.That(Check.PostgreSql.From<User>().GroupBy(x => x.BoardID).Select(x => Sql.Join(x.Name, null!)).ToSql().Text, Does.Contain("STRING_AGG("));
        });
    }

    [Test]
    public void An_Enum_As_Text_Beside_Something_Else()
    {
        Check.Where(q => q.Where(x => x.Level == Sql.Raw<Level>("'New'")), "[Level] = ('New')");
        Check.Where(q => q.Where(x => Sql.Raw<Level>("'New'") == x.Level), "('New') = [Level]");
        Check.Where(q => q.Where(x => Level.New == x.Level), "@p0 = [Level]");

        Assert.Multiple(() =>
        {
            Rejects(x => (int)x.Level == x.ID, "stored as text");
            Rejects(x => x.ID == (int)x.Level, "stored as text");
            Assert.That(() => Mixed((u, o) => u.Level == o.Level).ToSql(), Throws.TypeOf<NotSupportedException>().With.Message.Contains("with the same enum"));
            Assert.That(() => Mixed((u, o) => (int)u.Level == (int)o.Other).ToSql(), Throws.TypeOf<NotSupportedException>().With.Message.Contains("with the same enum"));
            Assert.That(() => Mixed((u, o) => o.Level == u.Level).ToSql(), Throws.TypeOf<NotSupportedException>().With.Message.Contains("with the same enum"));
            Rejects(x => (int)x.Level == (int)x.Rights, "stored as text");
        });

        static Query<User> Mixed(Expression<Func<User, WithNumber, bool>> condition)
        {
            return Check.Sqlite.From<User>().Join<WithNumber>((u, o) => u.ID == o.ID).Where(condition);
        }
    }

    [Test]
    public void A_New_Object_That_Is_A_Value()
    {
        var statement = Check.Sqlite.From<User>().Select(x => new DateTime(2026, 1, 2)).ToSql();
        Assert.That(Check.Values(statement), Is.EqualTo(new object[] { "2026-01-02 00:00:00Z" }));

        Assert.That(Check.SqlServer.From<User>().Select(x => new Tuple<int, string>(x.ID, x.Name)).ToSql().Text, Does.StartWith("SELECT [yaf_User].[UserID] AS [item1], [yaf_User].[Name] AS [item2]"));
        Assert.That(() => Check.Sqlite.From<User>().OrderBy(x => new Tuple<int>(x.ID)), Throws.TypeOf<NotSupportedException>());
    }

    /// <summary>
    /// Only ToLower and ToUpper of a value have to change the same letters as the database.
    /// </summary>
    [Test]
    public void A_Method_Of_A_Value_Beside_A_Column()
    {
        var name = " Ab ";
        var number = 5;

        Assert.Multiple(() =>
        {
            Assert.That(Value(x => x.Name == name.Trim()), Is.EqualTo("Ab"));
            Assert.That(Value(x => x.Name.ToLower() == name.Trim()), Is.EqualTo("Ab"));
            Assert.That(Value(x => x.Name.ToLower() == number.ToString()), Is.EqualTo("5"));
            Assert.That(Value(x => x.Name.ToLower() == name.ToLowerInvariant()), Is.EqualTo(" ab "));
            Assert.That(Value(x => x.Name.ToLower() == name.ToUpper()), Is.EqualTo(" AB "));
        });
    }

    [Test]
    public void A_Value_Without_A_Type_In_The_Database()
    {
        object version = new Version(1, 0);

        Rejects(x => (object)x.Name == version, "has no type in the database");
    }

    /// <summary>
    /// Values do not depend on the language of the request, also in a lambda that has to be compiled.
    /// </summary>
    [Test]
    [SetCulture("tr-TR")]
    public void Upper_And_Lower_Case_Of_Values()
    {
        var name = "Ii";
        var isOn = true;
        var one = 1;
        List<string> names = ["Ii"];
        var loud = new Loud();

        Assert.Multiple(() =>
        {
            Assert.That(Value(x => x.Name == name.ToUpper()), Is.EqualTo("II"));
            Assert.That(Value(x => x.Name == name.ToLower()), Is.EqualTo("ii"));
            Assert.That(Value(x => x.Name == name.ToLower(CultureInfo.InvariantCulture)), Is.EqualTo("ii"));
            Assert.That(Value(x => x.Name == names.Select(n => n.ToUpper()).First()), Is.EqualTo("II"));
            Assert.That(Value(x => x.Name == names.Select(n => n.ToLower()).First()), Is.EqualTo("ii"));
            Assert.That(Value(x => x.Name == names.Select(n => n.ToUpper(CultureInfo.InvariantCulture)).First()), Is.EqualTo("II"));
            Assert.That(Value(x => x.Name == names.Select(n => n.Trim()).First()), Is.EqualTo("Ii"));
            Assert.That(Value(x => x.Name == names.Select(n => loud.ToUpper()).First()), Is.EqualTo("loud"));
            Assert.That(Value(x => x.IsActive == (!isOn && one == 1)), Is.EqualTo(false));
        });
    }

    [Test]
    public void Only_A_Property_Of_The_Class_Names_A_Column()
    {
        using var connection = new FakeConnection();
        using var db = new Database(new FakeDialect(), string.Empty).Wrap(connection);
        var user = new User();

        Assert.Multiple(() =>
        {
            Assert.That(() => db.AlterColumn<User>(x => Board), Throws.TypeOf<NotSupportedException>().With.Message.Contains("does not name a property"));
            Assert.That(() => db.AlterColumn<User>(x => this.OwnBoard), Throws.TypeOf<NotSupportedException>().With.Message.Contains("does not name a property"));
            Assert.That(() => db.AlterColumn<User>(x => user.Name), Throws.TypeOf<NotSupportedException>().With.Message.Contains("does not name a property"));
            Assert.That(() => db.AlterColumn<User>(x => x.Name.Length), Throws.TypeOf<NotSupportedException>().With.Message.Contains("does not name a property"));
            Assert.That(() => db.DropIndex<User>(x => new object()), Throws.TypeOf<NotSupportedException>().With.Message.Contains("does not name a property"));
            Assert.That(() => db.AlterColumn<User>(x => 5), Throws.TypeOf<NotSupportedException>().With.Message.Contains("does not name a property"));
        });
    }

    /// <summary>
    /// The parameters of the same class are counted, those of the outer query on their own.
    /// </summary>
    [Test]
    public void Several_Tables_Of_One_Class_Inside_And_Outside()
    {
        var inner = Check.Sqlite.From<Topic>("i")
            .Where<Topic, Forum, Forum, Topic>((t, f, g, o) => t.ForumID == Sql.Outer(g.ID) && t.ForumID != Sql.Outer(f.ID) && t.ID != Sql.Outer(o.ID))
            .Select(t => Sql.Count("1"));
        var outer = Check.Sqlite.From<Forum>("a")
            .Join<Forum>((a, b) => a.ID == b.ParentID, "b")
            .Join<Forum, Topic>((a, t) => t.ForumID == a.ID, "t")
            .Select(a => Sql.Query<int>(inner));

        Assert.That(
            outer.ToSql().Text,
            Does.Contain("WHERE \"i\".\"ForumID\" = \"b\".\"ForumID\" AND \"i\".\"ForumID\" <> \"a\".\"ForumID\" AND \"i\".\"TopicID\" <> \"t\".\"TopicID\""));
    }

    /// <summary>
    /// A parameter that is used in both queries is counted in both.
    /// </summary>
    [Test]
    public void A_Parameter_For_The_Inner_And_The_Outer_Query()
    {
        var inner = Check.Sqlite.From<Forum>("i")
            .Join<Forum>((i, j) => i.ID == j.ParentID, "j")
            .Where<Forum, Forum>((f, g) => f.ID == Sql.Outer(f.ID) && g.ID == Sql.Outer(g.ID))
            .Select(f => Sql.Count("1"));
        var outer = Check.Sqlite.From<Forum>("a").Join<Forum>((a, b) => a.ID == b.ParentID, "b").Select(a => Sql.Query<int>(inner));

        Assert.That(
            outer.ToSql().Text,
            Does.Contain("WHERE \"i\".\"ForumID\" = \"a\".\"ForumID\" AND \"j\".\"ForumID\" = \"b\".\"ForumID\""));
    }

    [Test]
    public void A_Selected_Text_In_A_Subquery_And_A_Union()
    {
        var ids = Check.SqlServer.From<Topic>().Select("UserID");
        var all = Check.SqlServer.From<Topic>();

        Assert.Multiple(() =>
        {
            Assert.That(Check.SqlServer.From<User>().Where(x => Sql.In(x.ID, ids)).ToSql().Text, Does.Contain("IN (SELECT UserID FROM"));
            Assert.That(() => Check.SqlServer.From<User>().Where(x => Sql.In(x.ID, all)).ToSql(), Throws.InvalidOperationException.With.Message.Contains("one column"));
            Assert.That(ids.UnionAll(Check.SqlServer.From<Topic>().Select("UserID")).OrderBy("1").ToSql().Text, Does.EndWith(" ORDER BY 1"));
            Assert.That(
                Check.SqlServer.From<Topic>().UnionAll(Check.SqlServer.From<Topic>()).OrderBy(x => x.ID).ToSql().Text,
                Does.EndWith(" ORDER BY 1"));

            // SQL Server needs an order for a limit
            Assert.That(Check.SqlServer.From<Topic>().Select("COUNT(1)").Skip(1).ToSql().Text, Does.Contain(" ORDER BY 1 OFFSET"));
            Assert.That(Check.SqlServer.From<UserRole>().SelectDistinct().Skip(1).ToSql().Text, Does.Contain(" ORDER BY 1, 2 OFFSET"));
            Assert.That(Check.SqlServer.From<Topic>().Select(x => new { A = Sql.Max(x.ID), B = Sql.Min(x.ID) }).Skip(1).ToSql().Text, Does.Contain(" ORDER BY 1, 2 OFFSET"));
        });
    }

    [Test]
    public void Update_Add_Only_Adds_Numbers()
    {
        var builder = new StatementBuilder(Check.Sqlite);

        Assert.Multiple(() =>
        {
            Assert.That(builder.UpdateAdd(() => new Topic { Views = Sql.Raw<int>("1 + 1") }).Text, Does.EndWith("\"Views\" = \"Views\" + 1 + 1"));
            Assert.That(() => builder.UpdateAdd(() => new User { Rights = UserFlags.Host }), Throws.TypeOf<NotSupportedException>().With.Message.Contains("not a number"));
            Assert.That(() => builder.UpdateAdd(() => new User { Joined = DateTime.MinValue }), Throws.TypeOf<NotSupportedException>().With.Message.Contains("not a number"));
            Assert.That(() => builder.UpdateAdd(() => new User { IsActive = true }), Throws.TypeOf<NotSupportedException>().With.Message.Contains("not a number"));
            Assert.That(() => builder.UpdateOnly(() => new WithList { Names = { "a" } }), Throws.TypeOf<NotSupportedException>().With.Message.Contains("WithList.Names is not a column"));
        });
    }

    [Test]
    public void Parameters_Are_The_Properties_That_Can_Be_Read()
    {
        var text = "@Number, @WriteOnly, @Hidden, @Item, @Text";
        var statement = Check.Sqlite.From<User>().Where(text, new Arguments { Number = 5, Text = "b" }).Select("1").ToSql();

        Assert.That(statement.Text, Does.EndWith("@p0, @WriteOnly, @Hidden, @Item, @p1"));
        Assert.That(Check.Values(statement), Is.EqualTo(new object[] { 5, "b" }));
        Assert.That(new ParameterTypes().Read(), Is.EqualTo((typeof(object), typeof(int))));
    }

    [Test]
    public void The_Type_Of_A_Parameter()
    {
        Assert.That(ToParameter(null), Is.EqualTo(((object?)null, typeof(object))));
        Assert.That(ToParameter(5), Is.EqualTo(((object?)5, typeof(int))));

        static (object? Value, Type Type) ToParameter(object? value)
        {
            // the class that writes the text is internal
            var writer = typeof(Dialect).Assembly.GetType("YAF.Orm.Text.SqlWriter", true)!;
            var parameter = ((SqlStatement)writer.GetMethod("ToStatement")!.Invoke(null, [Check.Sqlite, SqlFragment.Parameter(value), null])!).Parameters.Single();

            return (parameter.Value, parameter.Type);
        }
    }

    /// <summary>
    /// The start and the end of the texts that only PostgreSQL has.
    /// </summary>
    [TestCase("'a' = @a", "'a' = @p0")]
    [TestCase("E'\\'@a' = @a", "E'\\'@a' = @p0")]
    [TestCase("e'\\'@a' = @a", "e'\\'@a' = @p0")]
    [TestCase("x=E'\\'@a' OR 1 = @a", "x=E'\\'@a' OR 1 = @p0")]
    [TestCase("nameE'\\' = @a", "nameE'\\' = @p0")]
    [TestCase("1 = @a AND $abc", "1 = @p0 AND $abc")]
    [TestCase("1 = @a AND $t$ @a", "1 = @p0 AND $t$ @a")]
    public void Texts_For_PostgreSql(string sql, string expected)
    {
        var text = Check.PostgreSql.From<User>().Select("1").Where(sql, new { a = 1 }).ToSql().Text;

        Assert.That(text.Substring(text.IndexOf(" WHERE ", StringComparison.Ordinal) + 7).Trim('(', ')'), Is.EqualTo(expected));
    }

    private static string Text(Dialect dialect, Expression<Func<User, bool>> condition)
    {
        var text = dialect.From<User>().Where(condition).Select("1").ToSql().Text;

        return text.Substring(text.IndexOf(" WHERE ", StringComparison.Ordinal) + 7).Replace(dialect.QuoteName("yaf_User") + ".", string.Empty);
    }

    private static object? Value(Expression<Func<User, bool>> condition)
    {
        return Check.Values(Check.PostgreSql.From<User>().Where(condition).ToSql()).DefaultIfEmpty(false).Single();
    }

    private static void Rejects(Expression<Func<User, bool>> condition, string message = "")
    {
        Assert.That(
            () => Check.Sqlite.From<User>().Where(condition).ToSql(),
            Throws.TypeOf<NotSupportedException>().With.Message.Contains(message),
            condition.ToString());
    }

    /// <summary>
    /// Has methods with the names of known ones.
    /// </summary>
    private sealed class Numbers
    {
        public static explicit operator int[](Numbers numbers)
        {
            return numbers.All();
        }

        public static int[] Of(int number)
        {
            return [number];
        }

        public static int[] Between(int first, int last)
        {
            return [.. Enumerable.Range(first, last - first + 1)];
        }

        public static bool Contains(int[] numbers, int number, object? other)
        {
            return other == null && numbers.Length == number;
        }

        public int[] All()
        {
            return [1, this.GetHashCode()];
        }

        public bool Contains(int number)
        {
            return this.All().Length == number;
        }

        public bool Contains(int number, int other)
        {
            return this.Contains(number + other);
        }
    }

    private sealed class Loud
    {
        private readonly string text = "loud";

        public string ToUpper()
        {
            return this.text;
        }
    }

    /// <summary>
    /// Has the enum as a number, and another one as text.
    /// </summary>
    private sealed class WithNumber
    {
        public int ID { get; set; }

        public Level Level { get; set; }

        [Attributes.EnumAsText]
        public UserFlags Other { get; set; }
    }

    private sealed class WithList
    {
        public int ID { get; set; }

        [Attributes.Ignore]
        public List<string> Names { get; } = [];
    }

    private sealed class Arguments
    {
        private string text = string.Empty;

        public int Number { get; set; }

        public string WriteOnly
        {
            set => this.text = value;
        }

        public string Text
        {
            get => this.text;
            set => this.text = value;
        }

        public string Hidden
        {
            private get => this.text;
            set => this.text = value;
        }

        public int this[int index] => index;

        public override string ToString()
        {
            return this.Hidden;
        }
    }

    /// <summary>
    /// The type of a parameter without a value.
    /// </summary>
    private sealed class ParameterTypes : FakeDialect
    {
        public (Type Unknown, Type Number) Read()
        {
            return (GetParameterType(new SqlParameterValue("a", null, typeof(Version))), GetParameterType(new SqlParameterValue("a", null, typeof(int?))));
        }
    }
}
