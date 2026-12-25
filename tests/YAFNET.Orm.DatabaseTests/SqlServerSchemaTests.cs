// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System.Collections.Generic;
using System.Data.Common;
using System.Linq;

using NUnit.Framework;

using YAF.Orm.Attributes;

using YAF.Orm.Schemas;

namespace YAF.Orm.Tests;

/// <summary>
/// SQL Server does not change a column that belongs to a constraint or an index.
/// </summary>
[TestFixtureSource(typeof(Drivers), nameof(Drivers.SqlServerFixtures))]
public class SqlServerSchemaTests(TestDriver driver) : SchemaTest(driver)
{
    /// <summary>
    /// The statement would fail, so there is none.
    /// </summary>
    [TestCaseSource(nameof(Dependencies))]
    public void A_Column_With_Dependencies(string before, string after, bool hasSql)
    {
        this.Db.CreateTable<Owner>();
        this.CreateChanged<Item>((before, after));

        var change = this.Db.GetSchemaDiff<Item>().Single();
        Assert.That(change.Type, Is.EqualTo(SchemaChangeType.AlterColumn));
        Assert.That(change.Sql != null, Is.EqualTo(hasSql));
        var error = this.TryRun(change.Sql ?? string.Join("\n", this.Database.Dialect.Schema.AlterColumn(
            this.Database.Dialect.Schema.DefineTable(typeof(Item)).Name,
            this.Database.Dialect.Schema.DefineTable(typeof(Item)).Columns.Single(column => column.Name == change.Name),
            this.Db.GetColumns<Item>().Single(column => column.Name == change.Name))));
        Assert.That(error == null, Is.EqualTo(hasSql), error);
    }

    private static IEnumerable<TestCaseData> Dependencies()
    {
        yield return new TestCaseData(@"<Code> NVARCHAR\(20\)", "<Code> NVARCHAR(10)", true).SetArgDisplayNames("longer text with index and default");
        yield return new TestCaseData(@"<Code> NVARCHAR\(20\)", "<Code> NVARCHAR(30)", false).SetArgDisplayNames("shorter text with index");
        yield return new TestCaseData(@"<Code> NVARCHAR\(20\)", "<Code> VARCHAR(20)", false).SetArgDisplayNames("other type with index");
        yield return new TestCaseData("<Points> INT", "<Points> BIGINT", false).SetArgDisplayNames("other type with default");
        yield return new TestCaseData("<OwnerID> INT NOT NULL", "<OwnerID> INT NULL", false).SetArgDisplayNames("NULL with foreign key");
        yield return new TestCaseData("<Points> INT NOT NULL", "<Points> INT NULL", true).SetArgDisplayNames("NULL with default");
    }

    private string? TryRun(string sql)
    {
        try
        {
            this.Db.Execute(sql);

            return null;
        }
        catch (DbException exception)
        {
            return exception.Message;
        }
    }

    /// <summary>
    /// A column that is only included in an index, or only in its condition, belongs to it as well.
    /// </summary>
    [Test]
    public void A_Column_That_Is_Only_Included(
        [Values("INCLUDE ([Name])", "WHERE [Name] <> 'x'")] string index,
        [Values("NVARCHAR(10) NULL", "NVARCHAR(20) NOT NULL", "NVARCHAR(30) NULL", "VARCHAR(20) NULL")] string type,
        [Values] bool isRequired)
    {
        this.Db.Execute($"CREATE TABLE [dbo].[yaf_Wide] ([ID] INT NOT NULL PRIMARY KEY, [Number] INT NOT NULL, [Name] {type})");
        this.Db.Execute($"CREATE INDEX [IX_k] ON [dbo].[yaf_Wide] ([Number]) {index}");
        var model = isRequired ? typeof(RequiredWide) : typeof(Wide);
        var diff = isRequired ? this.Db.GetSchemaDiff<RequiredWide>() : this.Db.GetSchemaDiff<Wide>();
        var change = diff.SingleOrDefault(other => other.Type == SchemaChangeType.AlterColumn);

        if (change == null)
        {
            Assert.That((type, isRequired), Is.EqualTo(("NVARCHAR(20) NOT NULL", true)));
            return;
        }

        var schema = this.Database.Dialect.Schema;
        var error = this.TryRun(change.Sql ?? string.Join("\n", schema.AlterColumn(
            schema.DefineTable(model).Name,
            schema.DefineTable(model).Columns.Single(column => column.Name == "Name"),
            this.Db.GetColumns<Wide>().Single(column => column.Name == "Name"))));
        Assert.That(error == null, Is.EqualTo(change.Sql != null), error);
    }

    private class Wide
    {
        [PrimaryKey]
        public int ID { get; set; }

        public int Number { get; set; }

        [StringLength(20)]
        public string? Name { get; set; }
    }

    [Alias("Wide")]
    private class RequiredWide
    {
        [PrimaryKey]
        public int ID { get; set; }

        public int Number { get; set; }

        [Required]
        [StringLength(20)]
        public string Name { get; set; } = string.Empty;
    }
}
