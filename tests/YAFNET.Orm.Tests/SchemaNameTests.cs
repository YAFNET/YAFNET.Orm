// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Linq;

using NUnit.Framework;

using YAF.Orm.Attributes;

namespace YAF.Orm.Tests;

/// <summary>
/// The names of the application are quoted everywhere, also with characters that have a meaning in SQL.
/// </summary>
[TestFixtureSource(typeof(Drivers), nameof(Drivers.Fixtures))]
public class SchemaNameTests(TestDriver driver) : SchemaTest(driver)
{
    private static readonly Type[] Types = [typeof(Owner), typeof(Item), typeof(ItemLink), typeof(Strange)];

    [TestCase("")]
    [TestCase("a]b\"c`d'e%f_{0} ; --")]
    public void Names_With_Special_Characters(string prefix)
    {
        using var db = this.Open(new TestNaming(this.CreateSchema("dbo")) { Prefix = prefix });

        this.CheckAll(db, prefix);
    }

    [Test]
    public void Another_Schema()
    {
        if (this.Kind == DatabaseKind.Sqlite)
        {
            using var other = this.Open(new TestNaming("x"));
            Assert.That(() => other.TableExists<Owner>(), Throws.TypeOf<NotSupportedException>());
            Assert.That(() => other.GetTableNames(), Throws.TypeOf<NotSupportedException>());

            return;
        }

        this.Db.CreateTable<Owner>();
        using var db = this.Open(new TestNaming(this.CreateSchema("my ]\"'schema")));

        if (this.Kind != DatabaseKind.MySql)
        {
            Assert.That(db.TableExists<Owner>(), Is.False);
        }

        db.DropTable<Owner>();
        this.CheckAll(db, "yaf_");
    }

    /// <summary>
    /// The application uses the whole name, the database has a shorter one.
    /// </summary>
    [Test]
    public void Long_Names()
    {
        var prefix = new string('p', 50);
        using var db = this.Open(new TestNaming(this.CreateSchema("dbo")) { Prefix = prefix });
        db.CreateTable<Owner>();
        db.CreateTable<Item>();
        db.CreateTable<ItemLink>();
        Assert.That(db.GetSchemaDiff([typeof(Owner), typeof(Item), typeof(ItemLink)]), Is.Empty);

        if (this.CanAlterTables)
        {
            Assert.That(db.DropForeignKey<ItemLink>($"FK_{prefix}ItemLink_{prefix}Item_ItemID"), Is.True);
            Assert.That(db.DropConstraint<Item>($"UC_{prefix}Item_OwnerID_Name"), Is.True);
        }

        var name = new string('i', 200);
        db.CreateIndex<Item>(x => x.Points, name: name);
        Assert.That(db.DropIndex<Item>(name), Is.True);
    }

    private DatabaseConnection Open(NamingStrategy naming)
    {
        return new Database(this.Driver.CreateDialect(new DialectOptions { Naming = naming }), this.ConnectionString).Open();
    }

    /// <summary>
    /// Gets the schema for the tables. In MySQL it is a database.
    /// </summary>
    private string? CreateSchema(string name)
    {
        switch (this.Kind)
        {
            case DatabaseKind.SqlServer when name != "dbo":
            case DatabaseKind.PostgreSql when name != "dbo":
                this.Db.Execute("CREATE SCHEMA " + this.Database.Dialect.QuoteName(name));

                return name;
            case DatabaseKind.MySql when name != "dbo":
                return this.Db.Scalar<string>("SELECT DATABASE()");
            default:
                return this.Kind == DatabaseKind.SqlServer ? name : null;
        }
    }

    /// <summary>
    /// Uses each method that writes a name.
    /// </summary>
    private void CheckAll(DatabaseConnection db, string prefix)
    {
        foreach (var type in Types)
        {
            CreateTable(db, type);
        }

        Assert.That(db.GetTableNames(), Is.EquivalentTo(Types.Select(type => prefix + (type == typeof(Strange) ? "St]r\"a`n'ge" : type.Name))).IgnoreCase);
        Assert.That(db.GetSchemaDiff(Types), Is.Empty);

        var id = (int)db.Insert(new Strange { Name = "a" }, true);
        db.DropColumn<Strange>(x => x.Name);
        Assert.That(db.ColumnExists<Strange>(x => x.Name), Is.False);
        db.AddColumn<Strange>(x => x.Name);
        Assert.That(db.SingleById<Strange>(id)!.Name, Is.EqualTo("it's a \\ \"default\" ]`"));
        Assert.That(db.ColumnMaxLength<Strange>(x => x.Name), Is.EqualTo(40));
        db.CreateIndex<Strange>(x => x.Name, name: "I]x\"y`z'");
        Assert.That(db.DropIndex<Strange>("I]x\"y`z'"), Is.True);
        Assert.That(db.CreateMissingIndexes<Strange>(), Is.Empty);

        if (this.CanAlterTables)
        {
            db.AlterColumn<Strange>(x => x.Name);
            Assert.That(db.DropConstraint<Item>($"UC_{prefix}Item_OwnerID_Name"), Is.True);
            Assert.That(db.DropForeignKey<ItemLink>($"FK_{prefix}ItemLink_{prefix}Item_ItemID"), Is.True);
            db.AddForeignKey<ItemLink>(x => x.ItemID);
            Assert.That(db.DropPrimaryKey<Item>, Throws.InstanceOf<Exception>(), "ItemLink references it");

            foreach (var change in db.GetSchemaDiff(Types))
            {
                db.Execute(change.Sql!);
            }
        }
        else
        {
            db.RebuildTable<Strange>();
        }

        Assert.That(db.GetSchemaDiff(Types), Is.Empty);

        foreach (var type in Enumerable.Reverse(Types))
        {
            Assert.That(db.DropTable(prefix + (type == typeof(Strange) ? "St]r\"a`n'ge" : type.Name)), Is.True);
        }

        Assert.That(db.GetTableNames(), Is.Empty);
    }

    [Alias("St]r\"a`n'ge")]
    private class Strange
    {
        [AutoIncrement]
        [Alias("I]D\"`'")]
        public int ID { get; set; }

        [Alias("N]a\"m`e' ,(")]
        [Default("it's a \\ \"default\" ]`")]
        [StringLength(40)]
        [Required]
        public string Name { get; set; } = string.Empty;
    }
}
