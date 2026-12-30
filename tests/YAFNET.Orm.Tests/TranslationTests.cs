// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;

using NUnit.Framework;

namespace YAF.Orm.Tests;

/// <summary>
/// Lambdas that can't be SQL, and rare ones that can.
/// </summary>
[TestFixture]
public class TranslationTests
{
    [Test]
    public void What_Has_No_Sql_Is_An_Error()
    {
        var alias = "a";

        Assert.Multiple(() =>
        {
            Rejects(x => x.Level.GetValueOrNull() == 1);
            Rejects(x => Math.Abs(x.ID) == 1);
            Rejects(x => x.Name.IndexOf("a", StringComparison.Ordinal) == 1);
            Rejects(x => x.Joined.Year == 2026);
            Rejects(x => Sql.Alias(x.ID, x.Name) == 1);
            Rejects(x => new List<int> { x.ID }.Contains(5));
            Rejects(x => new[] { TimeSpan.Zero }.Contains(x.Joined.TimeOfDay));
            Rejects(x => (object)x == null);
            Rejects(x => new { x.ID }.Equals(alias));
            Assert.That(() => Check.Sqlite.From<User>().Select(x => new User { }), Throws.TypeOf<NotSupportedException>().With.Message.Contains("selects nothing"));
            Assert.That(
                () => Check.Sqlite.From<User>().Select(x => new Holder { Names = { x.Name } }),
                Throws.TypeOf<NotSupportedException>().With.Message.Contains("Names is not a simple assignment"));
        });
    }

    [Test]
    public void An_Enum_As_Text_Is_Only_Equal_Or_Not()
    {
        Assert.Multiple(() =>
        {
            Rejects(x => new[] { x.Level, Level.New }.Contains(x.Level), "stored as text");
            Rejects(x => new[] { x.Level, Level.New }.Contains(Level.New), "stored as text");
            Rejects(x => Sql.Min(x.Level) == Level.New, "stored as text");
            Rejects(x => Sql.Max(x.Level) == Level.New, "stored as text");
            Rejects(x => Sql.Avg((int)x.Level) > 1, "stored as text");
            Rejects(x => x.Level > Level.New, "stored as text");
        });
    }

    [Test]
    public void The_Functions_Of_Sql_Are_Only_For_Lambdas()
    {
        var query = Check.Sqlite.From<User>();
        Action[] calls =
        [
            () => Sql.Count(1),
            () => Sql.CountDistinct(1),
            () => Sql.Max(1),
            () => Sql.Min(1),
            () => Sql.Sum(1),
            () => Sql.Avg(1),
            () => Sql.Avg(1L),
            () => Sql.Avg(1d),
            () => Sql.Avg(1m),
            () => Sql.Join("a", ","),
            () => Sql.In(1, 1, 2),
            () => Sql.In(1, new List<int>()),
            () => Sql.In((int?)1, new List<int>()),
            () => Sql.In(1, query),
            () => Sql.Query<int>(query),
            () => Sql.Outer(1),
            () => Sql.Alias(1, "a"),
            () => Sql.Raw<int>("1")
        ];

        Assert.Multiple(() =>
        {
            foreach (var call in calls)
            {
                Assert.That(call, Throws.InvalidOperationException.With.Message.Contains("lambda of a query"));
            }
        });
    }

    [Test]
    public void Values_Without_A_Row_Are_Calculated()
    {
        var one = 1;
        var isOn = true;
        string? nothing = null;
        int? number = null;

        Values(x => x.IsActive == (isOn && one == 2), false);
        Values(x => x.IsActive == (isOn && one == 1), true);
        Values(x => x.IsActive == (!isOn || one == 1), true);
        Values(x => x.IsActive == (isOn || one == 2), true);
        Values(x => x.Name == (nothing ?? "b"), "b");
        Values(x => x.ID == (number ?? one), 1);
        Values(x => x.Name == (isOn ? "a" : "b"), "a");
        Values(x => x.Name == (!isOn ? "a" : "b"), "b");
    }

    [Test]
    public void A_Known_Value_On_One_Side()
    {
        var isKnown = false;
        int? none = null;

        Check.Where(q => q.Where(x => x.RankID.GetValueOrDefault(3) == 2), "COALESCE([RankID], @p0) = @p1");
        Check.Where(q => q.Where(x => (x.RankID ?? none) == 2), "[RankID] = @p0");
        Check.Where(q => q.Where(x => ((isKnown ? x.RankID : 4) ?? x.ID) == 2), "@p0 = @p1");
        Check.Where(q => q.Where(x => ((isKnown ? x.RankID : null) ?? x.ID) == 2), "[UserID] = @p0");
        Check.Where(q => q.Where(x => (isKnown ? x.Name : null) == null), "1 = 1");
        Check.Where(q => q.Where(x => (isKnown ? x.Name : null) != null), "1 = 0");
        Check.Where(q => q.Where(x => (isKnown ? x.Name : "a") == null), "1 = 0");
    }

    /// <summary>
    /// The compiler for C# leaves out the plus, others do not.
    /// </summary>
    [Test]
    public void A_Plus_Changes_Nothing()
    {
        Expression<Func<User, int>> id = x => x.ID;
        var condition = Expression.Lambda<Func<User, bool>>(Expression.Equal(Expression.UnaryPlus(id.Body), Expression.Constant(1)), id.Parameters);
        var other = Expression.Lambda<Func<User, bool>>(Expression.Equal(Expression.Increment(id.Body), Expression.Constant(1)), id.Parameters);

        Check.Where(q => q.Where(condition), "[UserID] = @p0");
        Rejects(other);
    }

    [Test]
    public void Conversions()
    {
        var isKnown = false;
        var ids = new List<int> { 1 };
        var strange = new List<object> { new Version(1, 0) };

        Values(x => x.Points == (decimal)(isKnown ? x.ID : 4), 4m);
        Values(x => x.Rights == (UserFlags)(isKnown ? x.ID : 2), 2);
        Check.Where(q => q.Where(x => (isKnown ? x.Name : null) == (isKnown ? x.Email : null)), "1 = 1");

        Assert.Multiple(() =>
        {
            Rejects(x => (DateTimeOffset)x.Joined == DateTimeOffset.MinValue);
            Rejects(x => x.Joined - TimeSpan.Zero == DateTime.MinValue);
            Rejects(x => ids.Contains(x.ID, EqualityComparer<int>.Default));
            Rejects(x => strange.Contains(x.Name), "has no type in the database");
        });
    }

    [Test]
    public void The_Alias_Of_Another_Table()
    {
        Assert.That(
            () => Check.Sqlite.From<Topic>().Join<User>((t, u) => t.UserID == u.ID, "u").Where(t => Sql.Alias(t.ID, "u") == 1).ToSql(),
            Throws.InvalidOperationException.With.Message.Contains("'u' belongs to User"));
    }

    [Test]
    public void Wrong_Parameters_Of_A_Text()
    {
        var query = Check.Sqlite.From<User>();

        Assert.Multiple(() =>
        {
            Assert.That(() => query.Where("1 = @p", new { p = new Version(1, 0) }), Throws.TypeOf<NotSupportedException>().With.Message.Contains("parameter p"));
            Assert.That(() => query.Where("1 = @p", new System.Collections.Hashtable { [1] = 1 }), Throws.ArgumentException.With.Message.Contains("strings"));
            Assert.That(
                Check.Values(Check.Sqlite.From<User>().Where("1 = @p", new System.Collections.Hashtable { ["p"] = null }).ToSql()),
                Is.EqualTo(new object?[] { null }));
        });
    }

    /// <summary>
    /// The text between dollars is no parameter. A single dollar is not the start of such a text.
    /// </summary>
    [Test]
    public void Dollars_In_A_Text_For_PostgreSql()
    {
        var parameters = new { a = 1 };

        Assert.Multiple(() =>
        {
            Assert.That(Text("x = $$@a$$ AND y = @a"), Does.EndWith("x = $$@a$$ AND y = @p0"));
            Assert.That(Text("x = $t$@a $$ @a$t$ AND y = @a"), Does.EndWith("x = $t$@a $$ @a$t$ AND y = @p0"));
            Assert.That(Text("x = $1 AND y = @a"), Does.EndWith("x = $1 AND y = @p0"));
        });

        string Text(string sql) => Check.PostgreSql.From<User>().Where(sql, parameters).ToSql().Text;
    }

    private static void Rejects(Expression<Func<User, bool>> condition, string message = "")
    {
        Assert.That(
            () => Check.Sqlite.From<User>().Where(condition).ToSql(),
            Throws.TypeOf<NotSupportedException>().With.Message.Contains(message),
            condition.ToString());
    }

    private static void Values(Expression<Func<User, bool>> condition, object expected)
    {
        Assert.That(Check.SqlServer.From<User>().Where(condition).ToInlineSql(), Does.EndWith(" = " + Check.SqlServer.QuoteValue(expected)), condition.ToString());
    }

    private class Holder
    {
        public List<string> Names { get; } = [];
    }
}

internal static class TranslationTestsExtensions
{
    public static int? GetValueOrNull(this Level level)
    {
        return (int)level;
    }
}