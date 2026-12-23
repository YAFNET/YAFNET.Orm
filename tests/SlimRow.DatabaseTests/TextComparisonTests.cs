// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Linq;
using System.Linq.Expressions;

using NUnit.Framework;

namespace SlimRow.Tests;

/// <summary>
/// The databases do not compare texts in the same way. These tests show the differences, the library does not hide them.
/// </summary>
[TestFixtureSource(typeof(Drivers), nameof(Drivers.Fixtures))]
public class TextComparisonTests(TestDriver driver) : DatabaseTest(driver)
{
    private bool IsPostgreSql => this.Db.Dialect.Kind == DatabaseKind.PostgreSql;

    private bool IsMySql => this.Db.Dialect.Kind == DatabaseKind.MySql;

    /// <summary>
    /// SQL Server and MySQL compare with the collation of the column, which ignores the case. PostgreSQL does so with LIKE only.
    /// </summary>
    [Test]
    public void Upper_And_Lower_Case()
    {
        this.Add("Anna", "ANNA", "Ärger", "ÄRGER");

        Assert.Multiple(() =>
        {
            Assert.That(this.Find(x => x.Name == "anna"), Is.EqualTo(this.IsPostgreSql ? [] : new[] { "Anna", "ANNA" }));
            Assert.That(this.Find(x => new[] { "anna", "ärger" }.Contains(x.Name)), Has.Length.EqualTo(this.IsPostgreSql ? 0 : 4));
            Assert.That(this.Find(x => x.Name.ToLower() == "Anna".ToLower()), Is.EqualTo(new[] { "Anna", "ANNA" }));
            Assert.That(this.Find(x => x.Name.Contains("NN")), Is.EqualTo(new[] { "Anna", "ANNA" }));
            Assert.That(this.Find(x => x.Name.StartsWith("ä")), Is.EqualTo(this.IsMySql ? new[] { "Anna", "ANNA", "Ärger", "ÄRGER" } : ["Ärger", "ÄRGER"]));
            Assert.That(this.Find(x => x.Name.EndsWith("GER")), Is.EqualTo(new[] { "Ärger", "ÄRGER" }));
        });
    }

    /// <summary>
    /// The collation utf8mb4_unicode_ci of MySQL ignores accents, the default ones of the others do not.
    /// </summary>
    [Test]
    public void Accents()
    {
        this.Add("Cafe", "Café");

        Assert.That(this.Find(x => x.Name == "Cafe"), Is.EqualTo(this.IsMySql ? new[] { "Cafe", "Café" } : ["Cafe"]));
        Assert.That(this.Find(x => x.Name.Contains("fe")), Is.EqualTo(this.IsMySql ? new[] { "Cafe", "Café" } : ["Cafe"]));
    }

    /// <summary>
    /// SQL Server and utf8mb4_unicode_ci do not compare spaces at the end, LIKE does.
    /// </summary>
    [Test]
    public void Spaces_At_The_End()
    {
        this.Add("a", "a  ");

        Assert.That(this.Find(x => x.Name == "a"), Is.EqualTo(this.IsPostgreSql ? ["a"] : new[] { "a", "a  " }));
        Assert.That(this.Find(x => x.Name.EndsWith("a")), Is.EqualTo(new[] { "a" }));
        Assert.That(this.Find(x => x.Name.Length == 1), Is.EqualTo(new[] { "a" }));
    }

    /// <summary>
    /// The default collation of SQL Server has no order for characters outside of the basic plane: they are found in every text, and it counts
    /// them twice like C#. The collation utf8mb4_unicode_ci finds one for another.
    /// </summary>
    [Test]
    public void Emojis()
    {
        this.Add("😀", "🎉", "a");
        var isSqlServer = this.Db.Dialect.Kind == DatabaseKind.SqlServer;

        Assert.Multiple(() =>
        {
            Assert.That(this.Find(x => x.Name == "a"), Is.EqualTo(new[] { "a" }));
            Assert.That(this.Find(x => x.Name.Contains("😀")), Has.Member("😀"));
            Assert.That(this.Find(x => x.Name.Contains("😀")), isSqlServer ? Has.Length.EqualTo(3) : Has.No.Member("a"));
            Assert.That(this.Find(x => x.Name.Length == 2), Has.Length.EqualTo(isSqlServer ? 2 : 0));
        });
    }

    /// <summary>
    /// NULL is the smallest value on SQL Server and MySQL, and the largest one on PostgreSQL.
    /// </summary>
    [Test]
    public void Order_Of_Null()
    {
        this.Db.InsertAll([NewUser("a", 1), NewUser("b"), NewUser("c", 2)]);
        var query = this.Db.From<User>().OrderBy(x => x.RankID).Select(x => x.Name);

        Assert.That(this.Db.Column<string>(query), Is.EqualTo(this.IsPostgreSql ? new[] { "a", "c", "b" } : ["b", "a", "c"]));
    }

    private void Add(params string[] names)
    {
        this.Db.InsertAll(names.Select(name => NewUser(name)));
    }

    private string[] Find(Expression<Func<User, bool>> condition)
    {
        return [.. this.Db.Column<string>(this.Db.From<User>().Where(condition).OrderBy(x => x.ID).Select(x => x.Name))];
    }
}
