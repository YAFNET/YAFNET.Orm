// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;

using NUnit.Framework;

using YAF.Orm.SqlServer;

namespace YAF.Orm.Tests;

/// <summary>
/// The SQL of conditions.
/// </summary>
[TestFixture]
public class ConditionTests
{
    private sealed class ValueHolder
    {
        public int Number;

        public int Broken => throw new NotSupportedException("broken");
    }

    private sealed class Title(string text)
    {
        private readonly string text = text;

        public static implicit operator string(Title title)
        {
            return title.text;
        }
    }

    private static readonly int StaticId = 7;

    private static int StaticProperty => 8;

    [Test]
    public void Comparisons()
    {
        Check.Where(q => q.Where(x => x.ID == 5), "[UserID] = @p0");
        Check.Where(q => q.Where(x => x.ID != 5), "[UserID] <> @p0");
        Check.Where(q => q.Where(x => x.ID > 5 && x.ID <= 9), "[UserID] > @p0 AND [UserID] <= @p1");
        Check.Where(q => q.Where(x => 5 < x.ID), "@p0 < [UserID]");
        Check.Where(q => q.Where(x => x.ID == x.BoardID), "[UserID] = [BoardID]");
        Check.Where(q => q.Where(x => x.ID.Equals(5)), "[UserID] = @p0");
        Check.Where(q => q.Where(x => x.Name.Equals("a")), "[Name] = @p0");
        Check.Where(q => q.Where(x => string.Equals(x.Name, "a")), "[Name] = @p0");
        Check.Where(q => q.Where(x => x.RankID == 5), "[RankID] = @p0");
        Check.Where(q => q.Where(x => x.Joined > new DateTime(2026, 1, 1)), "[Joined] > @p0", sqlite: "RTRIM([Joined], 'Z') > RTRIM(@p0, 'Z') AND [Joined] >= SUBSTR(@p0, 1, 19)");
    }

    /// <summary>
    /// The errors are those of the same code without the library.
    /// </summary>
    [Test]
    public void A_Value_Of_Null_Or_With_An_Error_Throws_Like_In_Code()
    {
        Tuple<int>? nothing = null;
        ValueHolder? holder = null;

        Assert.Multiple(() =>
        {
            Assert.That(() => Check.Sqlite.From<User>().Where(x => x.ID == nothing!.Item1), Throws.TypeOf<NullReferenceException>());
            Assert.That(() => Check.Sqlite.From<User>().Where(x => x.ID == holder!.Number), Throws.TypeOf<NullReferenceException>());
            Assert.That(() => Check.Sqlite.From<User>().Where(x => x.ID == new ValueHolder().Broken), Throws.TypeOf<NotSupportedException>().With.Message.EqualTo("broken"));
        });

        holder = new ValueHolder { Number = 4 };
        Assert.That(Check.Values(Check.Sqlite.From<User>().Where(x => x.ID == holder.Number).ToSql()), Is.EqualTo(new object[] { 4 }));
    }

    /// <summary>
    /// The value of a null is an error like in C#, the null itself is a condition.
    /// </summary>
    [Test]
    public void The_Value_Of_A_Nullable_Without_A_Value()
    {
        int? id = null;
        var query = Check.Sqlite.From<User>();
        var expected = Assert.Throws<InvalidOperationException>(() => _ = id!.Value);

        Assert.That(
            () => query.Where(x => x.ID == id!.Value),
            Throws.TypeOf<InvalidOperationException>().With.Message.EqualTo(expected!.Message));
        Check.Where(q => q.Where(x => x.ID == id), "[UserID] IS NULL");
        Check.Where(q => q.Where(x => x.RankID == id), "[RankID] IS NULL");
    }

    /// <summary>
    /// The nodes of small and large lambdas are searched in another way.
    /// </summary>
    [TestCase(2)]
    [TestCase(12)]
    [TestCase(200)]
    public void Many_Conditions_In_One_Lambda(int count)
    {
        Expression<Func<User, bool>> first = x => x.ID == StaticId;
        var body = first.Body;

        for (var i = 1; i < count; i++)
        {
            body = Expression.OrElse(body, Expression.Equal(Expression.Property(first.Parameters[0], nameof(User.ID)), Expression.Constant(i)));
        }

        var statement = Check.Sqlite.From<User>().Where(Expression.Lambda<Func<User, bool>>(body, first.Parameters)).ToSql();

        Assert.That(statement.Text, Does.EndWith(" WHERE " + string.Join(" OR ", Enumerable.Range(0, count).Select(i => $"\"yaf_User\".\"UserID\" = @p{i}"))));
        Assert.That(Check.Values(statement), Is.EqualTo(Enumerable.Range(1, count - 1).Prepend(StaticId)));
    }

    [Test]
    public void Null_Is_Compared_With_Is_Null()
    {
        string? nothing = null;
        int? number = null;

        Check.Where(q => q.Where(x => x.Email == null), "[Email] IS NULL");
        Check.Where(q => q.Where(x => x.Email != null), "[Email] IS NOT NULL");
        Check.Where(q => q.Where(x => null == x.Email), "[Email] IS NULL");
        Check.Where(q => q.Where(x => x.Email == nothing), "[Email] IS NULL");
        Check.Where(q => q.Where(x => x.Email != nothing), "[Email] IS NOT NULL");
        Check.Where(q => q.Where(x => x.RankID == number), "[RankID] IS NULL");
        Check.Where(q => q.Where(x => !(x.RankID == number)), "[RankID] IS NOT NULL");
        Check.Where(q => q.Where(x => x.RankID.HasValue), "[RankID] IS NOT NULL");
        Check.Where(q => q.Where(x => !x.RankID.HasValue), "[RankID] IS NULL");
        Check.Where(q => q.Where(x => x.RankID!.Value == 3), "[RankID] = @p0");
        Check.Where(q => q.Where(x => (x.RankID ?? x.BoardID) == number), "COALESCE([RankID], [BoardID]) IS NULL");
    }

    [Test]
    public void Text_Null_Is_A_Text()
    {
        var query = Check.PostgreSql.From<User>().Where(x => x.Name == "null");

        Assert.Multiple(() =>
        {
            Assert.That(query.ToSql().Text, Does.EndWith("\"Name\" = @p0"));
            Assert.That(Check.Values(query.ToSql()), Is.EqualTo(new object[] { "null" }));
            Assert.That(query.ToInlineSql(), Does.EndWith("\"Name\" = 'null'"));
        });
    }

    [Test]
    public void Bool_Property_Is_A_Condition()
    {
        Check.Where(q => q.Where(x => x.IsActive), "[IsActive] = 1", postgreSql: "[IsActive]");
        Check.Where(q => q.Where(x => !x.IsActive), "[IsActive] = 0", postgreSql: "NOT [IsActive]");
        Check.Where(q => q.Where(x => !!x.IsActive), "[IsActive] = 1", postgreSql: "NOT (NOT [IsActive])");
        Check.Where(q => q.Where(x => x.IsActive == true), "[IsActive] = 1", postgreSql: "[IsActive]");
        Check.Where(q => q.Where(x => x.IsActive == false), "[IsActive] = 0", postgreSql: "NOT [IsActive]");
        Check.Where(q => q.Where(x => x.IsActive != true), "[IsActive] = 0", postgreSql: "NOT [IsActive]");
        Check.Where(q => q.Where(x => x.IsDirty == true), "[IsDirty] = 1", postgreSql: "[IsDirty]");
        Check.Where(q => q.Where(x => x.IsDirty!.Value && x.ID == 1), "[IsDirty] = 1 AND [UserID] = @p0", postgreSql: "[IsDirty] AND [UserID] = @p0");
        Check.Where(
            q => q.Where(x => x.IsDirty ?? false),
            "COALESCE([IsDirty], @p0) = 1",
            postgreSql: "COALESCE([IsDirty], @p0)");
        Check.Where(q => q.Where(x => x.IsActive == x.IsDirty), "[IsActive] = [IsDirty]");
    }

    [Test]
    public void Conditions_Can_Be_Compared()
    {
        Check.Where(
            q => q.Where(x => (x.ID > 3) == x.IsActive),
            "CASE WHEN [UserID] > @p0 THEN 1 ELSE 0 END = [IsActive]",
            postgreSql: "CASE WHEN [UserID] > @p0 THEN TRUE ELSE FALSE END = [IsActive]");
        Check.Where(q => q.Where(x => (x.ID > 3) == true), "[UserID] > @p0");
        Check.Where(q => q.Where(x => (x.ID > 3) == false), "NOT ([UserID] > @p0)");
    }

    [Test]
    public void And_Or_Not_Have_Parentheses_Where_They_Are_Needed()
    {
        Check.Where(q => q.Where(x => (x.ID == 1 || x.ID == 2) && x.BoardID == 3), "([UserID] = @p0 OR [UserID] = @p1) AND [BoardID] = @p2");
        Check.Where(q => q.Where(x => x.ID == 1 || x.ID == 2 && x.BoardID == 3), "[UserID] = @p0 OR [UserID] = @p1 AND [BoardID] = @p2");
        Check.Where(q => q.Where(x => !(x.ID == 1 || x.ID == 2)), "NOT ([UserID] = @p0 OR [UserID] = @p1)");
        Check.Where(q => q.Where(x => x.ID == 1).Where(x => x.ID == 2 || x.ID == 3), "[UserID] = @p0 AND ([UserID] = @p1 OR [UserID] = @p2)");
        Check.Where(q => q.Where(x => x.ID == 1).And(x => x.ID == 2).Or(x => x.ID == 3), "[UserID] = @p0 AND [UserID] = @p1 OR [UserID] = @p2");
        Check.Where(q => q.Where(x => x.ID == 1).Or(x => x.ID == 2).And(x => x.ID == 3), "([UserID] = @p0 OR [UserID] = @p1) AND [UserID] = @p2");
    }

    [Test]
    public void Flags_Are_Compared()
    {
        Check.Where(q => q.Where(x => (x.Flags & 4) == 4), "([Flags] & @p0) = @p1", mySql: "(CAST([Flags] & @p0 AS SIGNED)) = @p1");
        Check.Where(q => q.Where(x => (x.Flags & 4) != 4), "([Flags] & @p0) <> @p1", mySql: "(CAST([Flags] & @p0 AS SIGNED)) <> @p1");
        Check.Where(q => q.Where(x => (x.Flags | 1) == 5), "([Flags] | @p0) = @p1", mySql: "(CAST([Flags] | @p0 AS SIGNED)) = @p1");
        Check.Where(
            q => q.Where(x => (x.Flags ^ 1) == 5),
            "([Flags] ^ @p0) = @p1",
            mySql: "(CAST([Flags] ^ @p0 AS SIGNED)) = @p1",
            postgreSql: "([Flags] # @p0) = @p1",
            sqlite: "(([Flags] | @p0) - ([Flags] & @p1)) = @p2");
        Check.Where(
            q => q.Where(x => (x.Flags & ~x.BoardID) == 0),
            "([Flags] & (~[BoardID])) = @p0",
            mySql: "(CAST([Flags] & (CAST(~[BoardID] AS SIGNED)) AS SIGNED)) = @p0");
        Check.Where(
            q => q.Where(x => ((x.RankID ?? 0) & 8) == 8),
            "(COALESCE([RankID], @p0) & @p1) = @p2",
            mySql: "(CAST(COALESCE([RankID], @p0) & @p1 AS SIGNED)) = @p2");
    }

    [Test]
    public void Arithmetic()
    {
        Check.Where(q => q.Where(x => x.ID + 1 == 2), "[UserID] + @p0 = @p1");
        Check.Where(q => q.Where(x => (x.ID + 1) * 2 == 4), "([UserID] + @p0) * @p1 = @p2");
        Check.Where(q => q.Where(x => x.ID - (x.BoardID - 1) == 4), "[UserID] - ([BoardID] - @p0) = @p1");
        Check.Where(q => q.Where(x => x.ID * (x.BoardID / 2) == 4), "[UserID] * ([BoardID] / @p0) = @p1", mySql: "[UserID] * ([BoardID] DIV @p0) = @p1");
        Check.Where(q => q.Where(x => x.ID % 2 == 0), "[UserID] % @p0 = @p1");
        Check.Where(q => q.Where(x => -x.ID == -5), "(-[UserID]) = @p0");
        Check.Where(q => q.Where(x => x.ID - -x.BoardID == 0), "[UserID] - (-[BoardID]) = @p0");
        Check.Where(
            q => q.Where(x => (double)x.ID / x.BoardID > 0.5),
            string.Empty,
            sqlServer: "CAST([UserID] AS FLOAT) / CAST([BoardID] AS FLOAT) > @p0",
            mySql: "([UserID] + 0E0) / ([BoardID] + 0E0) > @p0",
            postgreSql: "CAST([UserID] AS DOUBLE PRECISION) / CAST([BoardID] AS DOUBLE PRECISION) > @p0",
            sqlite: "CAST([UserID] AS REAL) / CAST([BoardID] AS REAL) > @p0");
    }

    [Test]
    public void Conditional_Operator()
    {
        var isKnown = true;

        Check.Where(q => q.Where(x => (isKnown ? x.ID : x.BoardID) == 1), "[UserID] = @p0");
        Check.Where(q => q.Where(x => isKnown ? x.ID == 1 : x.Name == "a"), "[UserID] = @p0");
        Check.Where(q => q.Where(x => (x.ID > 1 ? x.ID : x.BoardID) == 1), "CASE WHEN [UserID] > @p0 THEN [UserID] ELSE [BoardID] END = @p1");
        Check.Where(
            q => q.Where(x => x.BoardID == 1 && (x.ID > 1 ? x.IsActive : x.ID == 1)),
            "[BoardID] = @p0 AND CASE WHEN [UserID] > @p1 THEN [IsActive] ELSE CASE WHEN [UserID] = @p2 THEN 1 ELSE 0 END END = 1",
            postgreSql: "[BoardID] = @p0 AND CASE WHEN [UserID] > @p1 THEN [IsActive] ELSE CASE WHEN [UserID] = @p2 THEN TRUE ELSE FALSE END END");
    }

    [Test]
    public void Known_Conditions_Disappear()
    {
        string? filter = null;
        var isAdmin = true;

        Check.Where(q => q.Where(x => x.ID == 1 && (filter == null || x.Name.Contains(filter))), "[UserID] = @p0");
        Check.Where(q => q.Where(x => isAdmin && x.ID == 1), "[UserID] = @p0");
        Check.Where(q => q.Where(x => !isAdmin && x.ID == 1), "1 = 0");
        Check.Where(q => q.Where(x => isAdmin || x.ID == 1), "1 = 1");
        Check.Where(q => q.Where(x => x.ID == 1 || !isAdmin), "[UserID] = @p0");
        Check.Where(q => q.Where(x => !isAdmin || x.ID == 1), "[UserID] = @p0");
    }

    /// <summary>
    /// The side with the row is null, because the condition in front of it is known.
    /// </summary>
    [Test]
    public void A_Known_Null_Is_Compared_With_A_Value()
    {
        string? nothing = null;
        var isHidden = true;

        Check.Where(q => q.Where(x => (isHidden ? nothing : x.Name) == "a"), "1 = 0");
        Check.Where(q => q.Where(x => (isHidden ? nothing : x.Name) != "a"), "1 = 1");
    }

    [Test]
    public void The_Other_Side_Of_A_Known_Condition_Is_Not_Read()
    {
        List<int>? ids = null;

        Check.Where(q => q.Where(x => ids == null || ids.Contains(x.ID)), "1 = 1");
        Check.Where(q => q.Where(x => ids != null && ids.Contains(x.ID)), "1 = 0");
        Check.Where(q => q.Where(x => x.ID == 1 && (ids != null ? ids.Contains(x.ID) : x.BoardID == 2)), "[UserID] = @p0 AND [BoardID] = @p1");
    }

    [Test]
    public void Enums_Are_The_Same_On_Both_Sides()
    {
        var level = Level.Member;

        Check.Where(q => q.Where(x => x.Rights == UserFlags.Guest), "[Rights] = @p0");
        Check.Where(q => q.Where(x => UserFlags.Guest == x.Rights), "@p0 = [Rights]");
        Check.Where(q => q.Where(x => (x.Rights & UserFlags.Guest) == UserFlags.Guest), "([Rights] & @p0) = @p1", mySql: "(CAST([Rights] & @p0 AS SIGNED)) = @p1");
        Check.Where(q => q.Where(x => x.Flags == (int)UserFlags.Guest), "[Flags] = @p0");
        Check.Where(q => q.Where(x => (UserFlags)x.Flags == UserFlags.Guest), "[Flags] = @p0");

        Assert.Multiple(() =>
        {
            foreach (var dialect in Check.All)
            {
                Assert.That(Check.Values(dialect.From<User>().Where(x => UserFlags.Guest == x.Rights).ToSql()), Is.EqualTo(new object[] { 4 }));
                Assert.That(Check.Values(dialect.From<User>().Where(x => x.Level == level).ToSql()), Is.EqualTo(new object[] { "Member" }));
                Assert.That(Check.Values(dialect.From<User>().Where(x => Level.New != x.Level).ToSql()), Is.EqualTo(new object[] { "New" }));
                Assert.That(
                    Check.Values(dialect.From<User>().Where(x => Sql.In(x.Level, Level.New, level)).ToSql()),
                    Is.EqualTo(new object[] { "New", "Member" }));
                Assert.That(() => dialect.From<User>().Where(x => x.Level > level), Throws.TypeOf<NotSupportedException>());
                Assert.That(() => dialect.From<User>().Where(x => (int)x.Level == x.ID), Throws.TypeOf<NotSupportedException>());
            }
        });
    }

    [Test]
    public void Text_Functions()
    {
        Check.Where(q => q.Where(x => x.Name.ToLower() == "a"), "LOWER([Name]) = @p0");
        Check.Where(q => q.Where(x => x.Name.ToUpperInvariant() == "A"), "UPPER([Name]) = @p0");
        Check.Where(q => q.Where(x => x.Name.Trim() == "A"), "TRIM([Name]) = @p0", sqlServer: "LTRIM(RTRIM([Name])) = @p0");
        Assert.That(Check.NewSqlServer(SqlServerVersion.Sql2016).From<User>().Select(x => x.Name.Trim()).ToSql().Text, Does.Contain("LTRIM(RTRIM("));
        Assert.That(Check.NewSqlServer(SqlServerVersion.Sql2017).From<User>().Select(x => x.Name.Trim()).ToSql().Text, Does.Contain("SELECT TRIM("));
        Check.Where(
            q => q.Where(x => x.Name.Length > 3),
            "LENGTH([Name]) > @p0",
            sqlServer: "(LEN(CAST([Name] AS NVARCHAR(MAX)) + N'.') - 1) > @p0",
            mySql: "CHAR_LENGTH([Name]) > @p0");
        Check.Where(
            q => q.Where(x => x.Name.Substring(1, 2) == "bc"),
            "SUBSTRING([Name], @p0, @p1) = @p2",
            sqlite: "SUBSTR([Name], @p0, @p1) = @p2");
        Check.Where(
            q => q.Where(x => x.Name.Substring(x.ID) == "bc"),
            "SUBSTRING([Name], [UserID] + 1) = @p0",
            sqlServer: "SUBSTRING([Name], [UserID] + 1, 2147483647) = @p0",
            sqlite: "SUBSTR([Name], [UserID] + 1) = @p0");
        Check.Where(
            q => q.Where(x => x.Name + "-" + x.Email == "a-b"),
            "((COALESCE([Name], '') || @p0) || COALESCE([Email], '')) = @p1",
            sqlServer: "((COALESCE([Name], '') + @p0) + COALESCE([Email], '')) = @p1",
            mySql: "(CONCAT((CONCAT(COALESCE([Name], ''), @p0)), COALESCE([Email], ''))) = @p1");
        Check.Where(q => q.Where(x => string.IsNullOrEmpty(x.Email)), "[Email] IS NULL OR [Email] = ''");
        Check.Where(q => q.Where(x => !string.IsNullOrEmpty(x.Email)), "NOT ([Email] IS NULL OR [Email] = '')");
    }

    [Test]
    public void Values_Are_Read_From_Everything_Without_A_Row()
    {
        var user = new User { ID = 3, Name = "abc" };
        int[] numbers = [4, 5, 6];
        var list = new List<User> { user };
        int? nullable = 9;
        Title? title = new("title");
        Title? noTitle = null;

        Assert.Multiple(() =>
        {
            Assert.That(Read(x => x.ID == user.ID), Is.EqualTo(3));
            Assert.That(Read(x => x.ID == list[0].ID), Is.EqualTo(3));
            Assert.That(Read(x => x.ID == numbers.Length), Is.EqualTo(3));
            Assert.That(Read(x => x.ID == numbers[1]), Is.EqualTo(5));
            Assert.That(Read(x => x.ID == -numbers[1]), Is.EqualTo(-5));
            Assert.That(Read(x => x.ID == StaticId), Is.EqualTo(7));
            Assert.That(Read(x => x.ID == StaticProperty + 1), Is.EqualTo(9));
            Assert.That(Read(x => x.ID == nullable!.Value), Is.EqualTo(9));
            Assert.That(Read(x => x.RankID == nullable), Is.EqualTo(9));
            Assert.That(Read(x => x.ID == (nullable ?? 5L)), Is.EqualTo(9));
            Assert.That(Read(x => x.Name == (title ?? "none")), Is.EqualTo("title"), "with the operator of the class");
            Assert.That(Read(x => x.Name == (noTitle ?? "none")), Is.EqualTo("none"));
            Assert.That(Read(x => x.ID == Math.Max(user.ID, 10)), Is.EqualTo(10));
            Assert.That(Read(x => x.ID == (user.ID > 1 ? 1 : 2)), Is.EqualTo(1));
            Assert.That(Read(x => x.ID == numbers.Where(n => n > 4).Sum()), Is.EqualTo(11));
            Assert.That(Read(x => x.Name == user.Name.Substring(1)), Is.EqualTo("bc"));
            Assert.That(Read(x => x.Name == (user.Email ?? "none")), Is.EqualTo("none"));
            Assert.That(Read(x => x.Name == $"{user.ID}-{user.Name}"), Is.EqualTo("3-abc"));
            Assert.That(Read(x => x.Name == new string('a', 3)), Is.EqualTo("aaa"));
            Assert.That(Read(x => x.Points == user.ID), Is.EqualTo(3m));
            Assert.That(Read(x => x.IsActive == numbers.Contains(4) && x.ID == 2), Is.EqualTo(2));
        });

        static object? Read(System.Linq.Expressions.Expression<Func<User, bool>> condition)
        {
            return Check.Values(Check.SqlServer.From<User>().Where(condition).ToSql()).Single();
        }
    }

    [Test]
    public void Values_Are_Read_At_Every_Call()
    {
        var id = 1;
        var query = Check.SqlServer.From<User>().Where(x => x.ID == id);
        id = 2;
        var second = Check.SqlServer.From<User>().Where(x => x.ID == id);

        Assert.Multiple(() =>
        {
            Assert.That(Check.Values(query.ToSql()), Is.EqualTo(new object[] { 1 }));
            Assert.That(Check.Values(second.ToSql()), Is.EqualTo(new object[] { 2 }));
        });
    }

    [Test]
    public void Properties_Of_An_Interface_Are_Columns()
    {
        Check.Where(q => ById(q, 5), "[UserID] = @p0");

        static Query<T> ById<T>(Query<T> query, int id)
            where T : IHaveId
        {
            return query.Where(x => x.ID == id);
        }
    }

    [TestCaseSource(typeof(Check), nameof(Check.Dialects))]
    public void Unknown_Expressions_Are_Not_Ignored(Dialect dialect)
    {
        var query = dialect.From<User>();

        Assert.Multiple(() =>
        {
            Assert.That(() => query.Where(x => x.IsHost), Throws.TypeOf<NotSupportedException>().With.Message.Contains("x.IsHost"));
            Assert.That(() => query.Where(x => x.Display == "a"), Throws.TypeOf<NotSupportedException>().With.Message.Contains("x.Display"));
            Assert.That(() => query.Where(x => x.Name.IndexOf("a") > 1), Throws.TypeOf<NotSupportedException>().With.Message.Contains("IndexOf"));
            Assert.That(() => query.Where(x => x.Joined.Year == 2026), Throws.TypeOf<NotSupportedException>().With.Message.Contains("Year"));
            Assert.That(() => query.Where(x => x.Name.StartsWith("a", StringComparison.Ordinal)), Throws.TypeOf<NotSupportedException>());
            Assert.That(() => query.Where(x => x == null), Throws.TypeOf<NotSupportedException>());
            Assert.That(() => query.Where(x => (int)x.Points == 3), Throws.TypeOf<NotSupportedException>());
            Assert.That(() => query.Where(x => (x.Joined - x.Joined).TotalDays > 1), Throws.TypeOf<NotSupportedException>());
            Assert.That(() => query.Where(x => x.ID << 1 == 2), Throws.TypeOf<NotSupportedException>());
            Assert.That(() => query.Where(x => x.Name + x.ID == "a1"), Throws.TypeOf<NotSupportedException>().With.Message.Contains("only texts can be joined"));
            Assert.That(() => query.Where(x => Sql.Raw<int>(x.Name) == 1), Throws.TypeOf<NotSupportedException>().With.Message.Contains("Raw"));
            Assert.That(() => query.OrderBy(x => 1), Throws.TypeOf<NotSupportedException>());
            Assert.That(query.State(), Does.Not.Contain("WHERE"));
        });
    }

    [Test]
    public void Sql_Functions_Can_Not_Be_Called()
    {
        Assert.That(() => Sql.Count("1"), Throws.InvalidOperationException);
    }
}

internal static class QueryExtensions
{
    public static string State(this Query query)
    {
        return query.ToSql().Text;
    }
}
