// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;

using NUnit.Framework;

namespace YAF.Orm.Tests;

/// <summary>
/// The methods of a query for several tables: each parameter of the lambda has to be the right table.
/// </summary>
[TestFixture]
public class QueryOverloadTests
{
    [Test]
    public void Where_And_Or_With_One_To_Five_Tables()
    {
        Condition(q => q.Where<Topic, User, Forum>((t, u, f) => t.ID == 1 && u.ID == 2 && f.ID == 3), "t.TopicID = 1 AND u.UserID = 2 AND f.ForumID = 3");
        Condition(
            q => q.Where<Topic, User, Forum, Message>((t, u, f, m) => t.ID == 1 && u.ID == 2 && f.ID == 3 && m.ID == 4),
            "t.TopicID = 1 AND u.UserID = 2 AND f.ForumID = 3 AND m.MessageID = 4");
        Condition(
            q => q.Where<Topic, User, Forum, Message, Role>((t, u, f, m, r) => t.ID == 1 && u.ID == 2 && f.ID == 3 && m.ID == 4 && r.Name == "r"),
            "t.TopicID = 1 AND u.UserID = 2 AND f.ForumID = 3 AND m.MessageID = 4 AND r.Name = 'r'");

        Condition(q => q.Where("x").And<User>(u => u.ID == 2), "(x) AND u.UserID = 2");
        Condition(q => q.Where("x").And<User, Forum>((u, f) => u.ID == f.ID), "(x) AND u.UserID = f.ForumID");
        Condition(q => q.Where("x").And<User, Forum, Message>((u, f, m) => u.ID == f.ID || m.ID == 4), "(x) AND (u.UserID = f.ForumID OR m.MessageID = 4)");
        Condition(
            q => q.Where("x").And<Topic, User, Forum, Message>((t, u, f, m) => t.ID == u.ID && f.ID == m.ID),
            "(x) AND t.TopicID = u.UserID AND f.ForumID = m.MessageID");
        Condition(
            q => q.Where("x").And<Topic, User, Forum, Message, Role>((t, u, f, m, r) => t.ID == u.ID && f.ID == m.ID && r.Name == "r"),
            "(x) AND t.TopicID = u.UserID AND f.ForumID = m.MessageID AND r.Name = 'r'");

        Condition(q => q.Where("x").Or<User>(u => u.ID == 2), "(x) OR u.UserID = 2");
        Condition(q => q.Where("x").Or<User, Forum>((u, f) => u.ID == f.ID), "(x) OR u.UserID = f.ForumID");
        Condition(q => q.Where("x").Or<User, Forum, Message>((u, f, m) => u.ID == f.ID && m.ID == 4), "(x) OR u.UserID = f.ForumID AND m.MessageID = 4");
        Condition(
            q => q.Where("x").Or<Topic, User, Forum, Message>((t, u, f, m) => t.ID == u.ID && f.ID == m.ID),
            "(x) OR t.TopicID = u.UserID AND f.ForumID = m.MessageID");
        Condition(
            q => q.Where("x").Or<Topic, User, Forum, Message, Role>((t, u, f, m, r) => t.ID == u.ID && f.ID == m.ID && r.Name == "r"),
            "(x) OR t.TopicID = u.UserID AND f.ForumID = m.MessageID AND r.Name = 'r'");
        Condition(q => q.Where("x").Or("y = @y", new { y = 5 }), "(x) OR (y = 5)");
    }

    [Test]
    public void Select_With_One_To_Six_Tables()
    {
        Columns(q => q.Select<User>(u => u.Name), "u.Name");
        Columns(
            q => q.Select<Topic, User, Forum, Message, Role>((t, u, f, m, r) => new { t.Views, u.Flags, f.ParentID, m.Text, r.Name }),
            "t.Views, u.Flags, f.ParentID, m.Text, r.Name");
        Columns(
            q => q.Select<Topic, User, Forum, Message, Role, UserForum>((t, u, f, m, r, a) => new { t.Views, u.Flags, f.ParentID, m.Text, r.Name, a.AccessMaskID }),
            "t.Views, u.Flags, f.ParentID, m.Text, r.Name, a.AccessMaskID");

        Columns(q => q.SelectDistinct<User>(u => u.Name), "DISTINCT u.Name");
        Columns(q => q.SelectDistinct<Topic, User>((t, u) => new { t.Views, u.Flags }), "DISTINCT t.Views, u.Flags");
        Columns(q => q.SelectDistinct<Topic, User, Forum>((t, u, f) => new { t.Views, u.Flags, f.ParentID }), "DISTINCT t.Views, u.Flags, f.ParentID");
        Columns(
            q => q.SelectDistinct<Topic, User, Forum, Message>((t, u, f, m) => new { t.Views, u.Flags, f.ParentID, m.Text }),
            "DISTINCT t.Views, u.Flags, f.ParentID, m.Text");
        Columns(
            q => q.SelectDistinct<Topic, User, Forum, Message, Role>((t, u, f, m, r) => new { t.Views, u.Flags, f.ParentID, m.Text, r.Name }),
            "DISTINCT t.Views, u.Flags, f.ParentID, m.Text, r.Name");
        Columns(
            q => q.SelectDistinct<Topic, User, Forum, Message, Role, UserForum>((t, u, f, m, r, a) => new { t.Views, u.Flags, f.ParentID, m.Text, r.Name, a.AccessMaskID }),
            "DISTINCT t.Views, u.Flags, f.ParentID, m.Text, r.Name, a.AccessMaskID");
    }

    [Test]
    public void Order()
    {
        End(q => q.OrderBy<User>(u => u.Name).ThenBy(t => t.ID).ThenByDescending(t => t.Views), " ORDER BY u.Name, t.TopicID, t.Views DESC");
        End(q => q.OrderByDescending<User>(u => u.Name).ThenByDescending<Forum>(f => f.ID), " ORDER BY u.Name DESC, f.ForumID DESC");

        // a text replaces the order, and others can follow
        End(q => q.OrderBy(t => t.ID).OrderBy("LENGTH(x) DESC").ThenBy(t => t.Views), " ORDER BY LENGTH(x) DESC, t.Views");
        Assert.That(() => Joined().OrderBy((string)null!), Throws.ArgumentNullException);
    }

    [Test]
    public void Groups()
    {
        End(
            q => q.GroupBy<User>(u => u.Name).Having<User>(u => Sql.Max(u.ID) > 3).Having<Topic, Forum>((t, f) => Sql.Count(t.ID) > Sql.Count(f.ID)),
            " GROUP BY u.Name HAVING MAX(u.UserID) > 3 AND COUNT(t.TopicID) > COUNT(f.ForumID)");
    }

    [Test]
    public void Union_Of_Three_And_Its_Order()
    {
        Assert.That(
            Text(Ids(1).UnionAll(Ids(2)).UnionAll(Ids(3)).OrderBy(f => f.Name).ThenByDescending(f => f.ID)),
            Is.EqualTo(Part(1) + " UNION ALL " + Part(2) + " UNION ALL " + Part(3) + " ORDER BY 2, 1 DESC"));
        Assert.That(Text(Ids(1).UnionAll(Ids(2).UnionAll(Ids(3)))), Is.EqualTo(Part(1) + " UNION ALL " + Part(2) + " UNION ALL " + Part(3)));
        Assert.That(Text(Ids(1).UnionAll(Ids(2)).OrderBy("1 DESC")), Is.EqualTo(Part(1) + " UNION ALL " + Part(2) + " ORDER BY 1 DESC"));
        Assert.That(() => Ids(1).UnionAll(Check.MySql.From<Forum>()), Throws.ArgumentException.With.Message.Contains("MySQL"));

        // UNION before UNION ALL; a query with a UNION of its own is added as a whole
        Assert.That(Text(Ids(1).Union(Ids(2)).UnionAll(Ids(3))), Is.EqualTo(Part(1) + " UNION " + Part(2) + " UNION ALL " + Part(3)));
        Assert.That(Text(Ids(1).Union(Ids(2).UnionAll(Ids(3)))), Is.EqualTo(Part(1) + " UNION " + Part(2) + " UNION " + Part(3)));
        Assert.That(Text(Ids(1).UnionAll(Ids(2).Union(Ids(3)))), Is.EqualTo(Part(1) + " UNION ALL SELECT * FROM (" + Part(2) + " UNION " + Part(3) + ") AS q"));
        Assert.That(() => Ids(1).Union(Ids(2)).Where(f => f.ID == 1), Throws.InvalidOperationException.With.Message.Contains("Union or UnionAll"));
        Assert.That(() => Ids(1).Union(Ids(2)).CrossJoin<User>(), Throws.InvalidOperationException);
        Assert.That(() => Ids(1).Union(Check.MySql.From<Forum>()), Throws.ArgumentException.With.Message.Contains("MySQL"));
        Assert.That(() => Ids(1).Union(null!), Throws.ArgumentNullException);

        static Query<Forum> Ids(int id) => Check.Sqlite.From<Forum>().Where(f => f.ID == id).Select(f => new { f.ID, f.Name });

        static string Part(int id) => $"SELECT f.ForumID AS ID, f.Name FROM f WHERE f.ForumID = {id}";
    }

    [Test]
    public void The_Text_Of_A_Query_Is_Its_Sql()
    {
        var query = Check.Sqlite.From<User>().Where(x => x.ID == 1);

        Assert.That(query.ToString(), Is.EqualTo(query.ToSql().Text));
        Assert.That(query.ToSql().ToString(), Is.EqualTo(query.ToSql().Text));
    }

    private static Query<Topic> Joined()
    {
        return Check.Sqlite.From<Topic>()
            .Join<User>((t, u) => u.ID == t.UserID)
            .Join<Forum>((t, f) => f.ID == t.ForumID)
            .Join<Message>((t, m) => m.TopicID == t.ID)
            .Join<User, Role>((u, r) => r.Id == u.ProviderKey)
            .Join<User, UserForum>((u, a) => a.UserID == u.ID);
    }

    private static void Condition(Func<Query<Topic>, Query<Topic>> add, string expected)
    {
        End(add, " WHERE " + expected);
    }

    private static void Columns(Func<Query<Topic>, Query<Topic>> add, string expected)
    {
        Assert.That(Text(add(Joined())), Does.StartWith("SELECT " + expected + " FROM "));
    }

    /// <summary>
    /// Compares what is behind the joins.
    /// </summary>
    private static void End(Func<Query<Topic>, Query<Topic>> add, string expected)
    {
        var start = Text(Joined().Select("1"));
        var text = Text(add(Joined()).Select("1"));

        Assert.That(text, Does.StartWith(start));
        Assert.That(text.Substring(start.Length), Is.EqualTo(expected));
    }

    /// <summary>
    /// The SQL with the values and with short names for the tables.
    /// </summary>
    private static string Text(Query query)
    {
        return query.ToInlineSql()
            .Replace("\"", string.Empty)
            .Replace("yaf_UserForum", "a")
            .Replace("yaf_Topic", "t")
            .Replace("yaf_User", "u")
            .Replace("yaf_Forum", "f")
            .Replace("yaf_Message", "m")
            .Replace("yaf_Role", "r");
    }
}
