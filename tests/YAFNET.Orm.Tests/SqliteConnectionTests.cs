// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;

using NUnit.Framework;

namespace YAF.Orm.Tests;

/// <summary>
/// What is special about connections to SQLite.
/// </summary>
[TestFixtureSource(typeof(Drivers), nameof(Drivers.Fixtures))]
public class SqliteConnectionTests(TestDriver driver) : DatabaseTest(driver)
{
    /// <summary>
    /// The drivers turn foreign keys on, only the connection string changes this.
    /// </summary>
    [TestCase("")]
    [TestCase(";Foreign Keys=False")]
    [TestCase(";Foreign Keys=True")]
    public void The_Foreign_Key_Setting_Is_Not_Changed(string setting)
    {
        var text = "Data Source=:memory:" + setting;
        using var raw = this.Driver.CreateConnection(text);
        raw.Open();
        using var command = raw.CreateCommand();
        command.CommandText = "PRAGMA foreign_keys";
        var expected = Convert.ToInt32(command.ExecuteScalar());

        using var db = new Database(this.Database.Dialect, text).Open();
        using var wrapped = this.Database.Wrap(raw);

        Assert.Multiple(() =>
        {
            Assert.That(db.Scalar<int>("PRAGMA foreign_keys"), Is.EqualTo(expected));
            Assert.That(wrapped.Scalar<int>("PRAGMA foreign_keys"), Is.EqualTo(expected));
        });
    }
}
