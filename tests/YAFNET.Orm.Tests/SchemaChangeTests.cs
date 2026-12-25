// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Linq;
using System.Threading.Tasks;

using NUnit.Framework;

using YAF.Orm.Attributes;
using YAF.Orm.Schemas;

namespace YAF.Orm.Tests;

/// <summary>
/// The changes of tables, columns, constraints, indexes and views.
/// </summary>
[TestFixtureSource(typeof(Drivers), nameof(Drivers.Fixtures))]
public class SchemaChangeTests(TestDriver driver) : SchemaTest(driver)
{
    [Test]
    public void Tables_Are_Created_And_Deleted()
    {
        Assert.That(this.Db.TableExists<Owner>(), Is.False);
        Assert.That(this.Db.DropTable<Owner>(), Is.False);
        Assert.That(this.Db.DropTable("yaf_Owner"), Is.False);

        this.Db.CreateTable<Owner>();
        Assert.That(this.Db.CreateTableIfNotExists<Owner>(), Is.False);
        Assert.That(this.Db.CreateTableIfNotExists<Item>(), Is.True);
        Assert.That(this.Db.TableExists<Owner>(), Is.True);
        this.Db.CreateView<ItemView>("SELECT 1 AS " + this.QuoteBrackets("[ItemID]"));
        Assert.That(this.Db.TableExists<ItemView>(), Is.False);
        Assert.That(this.Db.GetTableNames(), Is.EquivalentTo(new[] { "yaf_Item", "yaf_Owner" }).IgnoreCase);

        Assert.That(this.Db.DropTable("yaf_Item"), Is.True);
        Assert.That(this.Db.DropTable<Owner>(), Is.True);
        Assert.That(this.Db.GetTableNames(), Is.Empty);
    }

    [Test]
    public void Rows_Fit_Into_A_New_Table()
    {
        this.CreateItems();
        var item = new Item
        {
            OwnerID = 1, Name = "ä😀", Text = new string('x', 100000), Created = SampleData.Start, Key = Guid.NewGuid(), Data = [1, 2], Price = 1.25m,
            Rate = 1.5, Size = long.MaxValue, Small = 3, Code = "b"
        };
        var id = (int)this.Db.Insert(item, true);
        item.ID = id;

        Assert.That(this.Db.SingleById<Item>(id), Is.EqualTo(item).UsingPropertiesComparer());
    }

    [Test]
    public async Task A_Default_Is_For_Columns_That_Are_Missing_In_The_Statement()
    {
        this.Db.CreateTable<WithDefault>();
        this.Db.Insert(new WithDefault());
        await this.Db.InsertAsync(new WithDefault());
        this.Db.InsertAll([new WithDefault(), new WithDefault { Number = 1 }]);
        this.Db.BulkInsert([new WithDefault(), new WithDefault { Text = "b" }]);
        this.Run("INSERT INTO [yaf_WithDefault] ([Text]) VALUES (NULL)");
        this.Run("INSERT INTO [yaf_WithDefault] ([Number]) VALUES (NULL)");

        Assert.That(
            this.Db.Select<(int?, string?)>(this.Db.From<WithDefault>().OrderBy(x => x.ID).Select(x => new { x.Number, x.Text })),
            Is.EqualTo(new (int?, string?)[] { (null, null), (null, null), (null, null), (1, null), (null, null), (null, "b"), (5, null), (null, "a") }));
    }

    [Test]
    public void A_Table_Is_Created_Completely_Or_Not_At_All()
    {
        if (this.Kind == DatabaseKind.SqlServer)
        {
            // the statement of the index fails
            Assert.That(() => this.Db.CreateTable<WithLongIndex>(), Throws.InstanceOf<Exception>());
            Assert.That(this.Db.GetTableNames(), Is.Empty);

            return;
        }

        if (this.Kind == DatabaseKind.MySql)
        {
            // the referenced table is missing
            Assert.That(() => this.Db.CreateTable<Item>(), Throws.InstanceOf<Exception>());
            Assert.That(this.Db.GetTableNames(), Is.Empty);

            return;
        }

        this.Db.CreateTable<Owner>();
        this.Run("CREATE INDEX [uidx_item_code] ON [yaf_Owner] ([Name])");
        Assert.That(() => this.Db.CreateTable<Item>(), Throws.InstanceOf<Exception>());

        Assert.That(this.Db.GetTableNames(), Has.Count.EqualTo(1));
    }

    [Test]
    public void Columns_Are_Described()
    {
        this.Db.CreateTable<Owner>();
        this.Db.CreateTable<Item>();

        Assert.Multiple(() =>
        {
            Assert.That(this.Db.ColumnExists<Item>(x => x.ID), Is.True);
            Assert.That(this.Db.ColumnExists<Item>("ItemID"), Is.True);
            Assert.That(this.Db.ColumnExists<Item>("ID"), Is.False);
            Assert.That(this.Db.ColumnExists<ItemLink>(x => x.ItemID), Is.False);
            Assert.That(this.Db.GetColumns<Item>().Select(column => column.Name), Is.EqualTo(this.Database.Dialect.Schema.DefineTable(typeof(Item)).Columns.Select(column => column.Name)));

            Assert.That(this.Db.ColumnMaxLength<Item>(x => x.Note), Is.EqualTo(100));
            Assert.That(this.Db.ColumnMaxLength<Item>("Note"), Is.EqualTo(100));
            Assert.That(this.Db.ColumnMaxLength<Item>(x => x.Text), Is.Null);
            Assert.That(this.Db.ColumnMaxLength<Item>(x => x.Points), Is.Null);
            Assert.That(this.Db.ColumnMaxLength<Item>(x => x.Data), Is.Null);
            Assert.That(this.Db.ColumnMaxLength<Item>(x => x.Other), Is.EqualTo(this.Select<int?>(4000, 255, null, 8000)));

            Assert.That(this.Db.ColumnIsNullable<Item>(x => x.Note), Is.True);
            Assert.That(this.Db.ColumnIsNullable<Item>(x => x.Name), Is.False);
            Assert.That(this.Db.ColumnIsNullable<Item>(x => x.ID), Is.False);

            Assert.That(this.Db.ColumnDataType<Item>(x => x.Note), Is.EqualTo(this.Select("nvarchar", "varchar", "character varying", "NVARCHAR(100)")));
            Assert.That(this.Db.ColumnDataType<Item>("Created"), Is.EqualTo(this.Select("datetime", "datetime", "timestamp without time zone", "VARCHAR(8000)")));
            Assert.That(this.Db.ColumnDataType<Item>(x => x.Price), Is.EqualTo(this.Select("decimal", "decimal", "numeric", "DECIMAL(38,10)")));

            Assert.That(() => this.Db.ColumnDataType<Item>("Nothing"), Throws.InvalidOperationException.With.Message.Contains("yaf_Item with the column Nothing"));
            Assert.That(() => this.Db.ColumnMaxLength<ItemLink>(x => x.ItemID), Throws.InvalidOperationException);
            Assert.That(() => this.Db.ColumnIsNullable<ItemLink>("ItemID"), Throws.InvalidOperationException);
        });
    }

    [Test]
    public void A_New_Column_Fills_The_Rows()
    {
        this.CreateItems();
        this.Db.DropColumn<Item>(x => x.Points);
        this.Db.DropColumn<Item>("Title");
        this.Db.DropColumn<Item>(x => x.Note);
        Assert.That(this.Db.ColumnExists<Item>(x => x.Points), Is.False);

        this.Db.AddColumn<Item>(x => x.Points);
        this.Db.AddColumn<Item>(x => x.Title);
        this.Db.AddColumn<Item>(x => x.Note);

        var item = this.Db.Single<Item>();
        Assert.That((item!.Points, item.Title, item.Note), Is.EqualTo((5, string.Empty, (string?)null)));
        Assert.That(this.Diff(typeof(Item)), Is.Empty);
        Assert.That(() => this.Db.DropColumn<Item>("Nothing"), Throws.InvalidOperationException);
    }

    [Test]
    public void A_New_Column_Gets_Its_Foreign_Key_And_Index()
    {
        this.Db.CreateTable<Owner>();
        this.Db.CreateTable<Plain>();

        this.Db.AddColumn<PlainWithOwner>(x => x.OwnerID);

        if (this.CanAlterTables)
        {
            this.Db.AddForeignKey<PlainWithOwner>(x => x.OwnerID);
        }

        Assert.That(this.Db.CreateMissingIndexes<PlainWithOwner>(), Is.EqualTo(new[] { "idx_plainwithowner_ownerid" }));

        var key = this.Db.GetForeignKeys<Plain>().Single();
        Assert.That((key.Columns.Single(), key.ReferencedColumns.Single(), key.OnDelete), Is.EqualTo(("OwnerID", "OwnerID", "SET NULL")));
        Assert.That(this.Diff(typeof(PlainWithOwner)), Is.Empty);
    }

    [Test]
    public void A_Column_Is_Changed_And_Keeps_Its_Default()
    {
        if (!this.CanAlterTables)
        {
            this.Db.CreateTable<Owner>();
            this.Db.CreateTable<Item>();
            Assert.That(() => this.Db.AlterColumn<Item>(x => x.Code), Throws.TypeOf<NotSupportedException>().With.Message.Contains("RebuildTable"));
            Assert.That(() => this.Db.AlterColumn<Item>(x => x.Code, "Name"), Throws.TypeOf<NotSupportedException>());

            return;
        }

        this.Db.CreateTable<Owner>();
        this.CreateChanged<Item>((@"(<Code> \w[\w ]*)\(20\)", "$1(10)"), ("(<Note>[^\n]*?) NULL", "$1 NOT NULL"));
        this.Db.Insert(new Owner { Name = "a" });
        this.Run("INSERT INTO [yaf_Item] ([OwnerID], [Name], [Note], [Created], [Small], [Title]) VALUES (1, 'a', 'note', '2001-02-03', 1, '')");

        this.Db.AlterColumn<Item>(x => x.Code);
        this.Db.AlterColumn<Item>(x => x.Note);

        Assert.That(this.Diff(typeof(Item)), Is.Empty);
        Assert.That(this.Db.Single<Item>()!.Code, Is.EqualTo("it's"));
        Assert.That(this.Db.Single<Item>()!.Note, Is.EqualTo("note"));
    }

    [Test]
    public void A_Text_That_Is_Too_Long_Is_Not_Cut_Off()
    {
        if (!this.CanAlterTables)
        {
            this.Db.CreateTable<Owner>();
            Assert.That(() => this.Db.AlterColumn<Owner>(x => x.Name), Throws.TypeOf<NotSupportedException>());

            return;
        }

        this.Db.CreateTable<Owner>();
        this.CreateChanged<Item>((@"(<Note> \w[\w ]*)\(100\)", "$1(200)"));
        this.Db.Insert(new Owner { Name = "a" });
        this.Db.Insert(new Item { OwnerID = 1, Name = "a", Note = new string('x', 150), Created = SampleData.Start, Code = "a" });

        Assert.That(() => this.Db.AlterColumn<Item>(x => x.Note), Throws.InstanceOf<Exception>());
        Assert.That(this.Db.Single<Item>()!.Note, Has.Length.EqualTo(150));
    }

    [Test]
    public void A_Column_Gets_Another_Name()
    {
        if (!this.CanAlterTables)
        {
            this.Db.CreateTable<Owner>();
            Assert.That(() => this.Db.AlterColumn<Owner>(x => x.Name), Throws.TypeOf<NotSupportedException>());

            return;
        }

        this.Db.CreateTable<Owner>();
        this.CreateChanged<Item>((@"<Points> INT", "<Old Points> INT".Replace(" P", "_P")), (@"<Note> (\w[\w ]*)\(100\)", "<OldNote> $1(80)"));
        this.Db.Insert(new Owner { Name = "a" });
        this.Run("INSERT INTO [yaf_Item] ([OwnerID], [Name], [OldNote], [Created], [Small], [Title], [Old_Points]) VALUES (1, 'a', 'note', '2001-02-03', 1, '', 9)");

        this.Db.AlterColumn<Item>(x => x.Points, "Old_Points");
        this.Db.AlterColumn<Item>(x => x.Note, "OldNote");

        Assert.That(this.Diff(typeof(Item)), Is.Empty);
        Assert.That((this.Db.Single<Item>()!.Points, this.Db.Single<Item>()!.Note), Is.EqualTo((9, "note")));
        Assert.That(() => this.Db.AlterColumn<Item>(x => x.Note, "OldNote"), Throws.InvalidOperationException);
    }

    [Test]
    public void Foreign_Keys()
    {
        this.Db.CreateTable<Owner>();
        this.Db.CreateTable<Item>();

        if (!this.CanAlterTables)
        {
            Assert.Multiple(() =>
            {
                Assert.That(() => this.Db.AddForeignKey<Item>(x => x.OwnerID), Throws.TypeOf<NotSupportedException>().With.Message.Contains("RebuildTable"));
                Assert.That(() => this.Db.DropForeignKey<Item>("FK_yaf_Item_yaf_Owner_OwnerID"), Throws.TypeOf<NotSupportedException>());
                Assert.That(() => this.Db.DropConstraint<Item>("UC_yaf_Item_OwnerID_Name"), Throws.TypeOf<NotSupportedException>());
                Assert.That(this.Db.GetConstraint<Item>("OwnerID", ConstraintKind.ForeignKey), Is.Not.Null);
            });

            return;
        }

        Assert.That(this.Db.GetConstraint<Item>(x => x.OwnerID, ConstraintKind.ForeignKey)!.Name, Is.EqualTo("FK_yaf_Item_yaf_Owner_OwnerID"));
        Assert.That(this.Db.DropForeignKey<Item>("UC_yaf_Item_OwnerID_Name"), Is.False);
        Assert.That(this.Db.DropForeignKey<Item>("FK_yaf_Item_yaf_Owner_OwnerID"), Is.True);
        Assert.That(this.Db.DropForeignKey<Item>("FK_yaf_Item_yaf_Owner_OwnerID"), Is.False);
        this.Db.AddForeignKey<Item>(x => x.OwnerID);
        Assert.That(this.Diff(typeof(Item)), Is.Empty);

        this.Db.AddForeignKey<Item, Owner>(x => x.Points, x => x.ID, "cascade");
        this.Db.AddForeignKey<Item, Owner>(x => x.Small, x => x.ID, name: "FK_other");
        Assert.That(
            this.Db.GetForeignKeys<Item>().Select(key => (key.Name, key.OnDelete)),
            Is.EquivalentTo(new[] { ("FK_yaf_Item_yaf_Owner_OwnerID", null), ("FK_yaf_Item_yaf_Owner_Points", "CASCADE"), ("FK_other", null) }));
        Assert.That(() => this.Db.AddForeignKey<Item>(x => x.Points), Throws.InvalidOperationException);
    }

    [Test]
    public void Constraints_Are_Found_And_Deleted()
    {
        this.Db.CreateTable<Owner>();
        this.Db.CreateTable<Item>();

        Assert.That(this.Db.GetConstraints<Item>().Select(constraint => constraint.Kind).Distinct(), Is.SupersetOf(new[] { ConstraintKind.PrimaryKey, ConstraintKind.Unique, ConstraintKind.ForeignKey }));
        Assert.That(this.Db.GetConstraint<Item>(x => x.Note), Is.Null);
        Assert.That(() => this.Db.GetConstraint<Item>(x => x.OwnerID), Throws.InvalidOperationException.With.Message.Contains("several constraints"));

        if (!this.CanAlterTables)
        {
            return;
        }

        // the name in PostgreSQL is lower case, the migrations use the other one
        Assert.That(this.Db.DropConstraint<Item>("UC_yaf_Item_OwnerID_Name"), Is.True);
        Assert.That(this.Db.DropConstraint<Item>("UC_yaf_Item_OwnerID_Name"), Is.False);
        Assert.That(this.Db.GetConstraint<Item>(x => x.Name), Is.Null);
        Assert.That(this.Db.DropConstraint<ItemLink>("X"), Is.False);
    }

    [Test]
    public void Primary_Keys()
    {
        this.Db.CreateTable<Owner>();
        this.Db.CreateTable<Item>();
        this.Db.CreateTable<ItemLink>();
        var key = this.Db.GetPrimaryKey<ItemLink>()!;
        Assert.That(key.Columns, Is.EqualTo(new[] { "ItemID", "OwnerID" }));
        Assert.That(key.Name, Is.EqualTo(this.Select("PK_yaf_ItemLink", "PRIMARY", "yaf_itemlink_pkey", null)));

        if (!this.CanAlterTables)
        {
            Assert.That(() => this.Db.DropPrimaryKey<ItemLink>(), Throws.TypeOf<NotSupportedException>());
            Assert.That(() => this.Db.AddCompositePrimaryKey<ItemLink>(x => new { x.ItemID, x.OwnerID }), Throws.TypeOf<NotSupportedException>());

            return;
        }

        this.Run("INSERT INTO [yaf_Owner] ([Name]) VALUES ('a')");

        if (this.Kind == DatabaseKind.MySql)
        {
            // the foreign key of ItemID uses the index of the key
            this.Db.CreateIndex<ItemLink>(x => x.ItemID);
        }

        Assert.That(this.Db.DropPrimaryKey<ItemLink>(), Is.True);
        Assert.That(this.Db.DropPrimaryKey<ItemLink>(), Is.False);
        Assert.That(this.Db.GetPrimaryKey<ItemLink>(), Is.Null);
        this.Db.AddCompositePrimaryKey<ItemLink>(x => new { x.ItemID, x.OwnerID });
        Assert.That(this.Db.GetPrimaryKey<ItemLink>(), Is.EqualTo(key).UsingPropertiesComparer());

        this.Db.DropPrimaryKey<ItemLink>();
        this.Db.AddCompositePrimaryKey<ItemLink>(x => x.Position);
        Assert.That(this.Db.GetPrimaryKey<ItemLink>()!.Columns, Is.EqualTo(new[] { "Position" }));
    }

    [Test]
    public void Indexes()
    {
        this.Db.CreateTable<Owner>();
        this.Db.CreateTable<Item>();
        this.Db.CreateIndex<Item>(x => new { x.Name, x.Points });
        this.Db.CreateIndex<Item>(x => x.Small, true, "own");

        var indexes = this.Db.GetIndexes<Item>();
        Assert.That(indexes.Single(index => index.Name == "idx_item_name_points").Columns, Is.EqualTo(new[] { "Name", "Points" }));
        Assert.That(indexes.Single(index => index.Name == "own"), Is.EqualTo(new { IsUnique = true, IsPlain = true, IsPrimaryKey = false, IsConstraint = false }).UsingPropertiesComparer(options => options.CompareOnlyCommonProperties().AllowDifferentTypes()));

        Assert.Multiple(() =>
        {
            Assert.That(this.Db.DropIndex<Item>("OWN"), Is.True);
            Assert.That(this.Db.DropIndex<Item>("own"), Is.False);
            Assert.That(this.Db.DropIndex<Item>(x => new { x.Points, x.Name }), Is.False);
            Assert.That(this.Db.DropIndex<Item>(x => new { x.Name, x.Points }), Is.True);
            Assert.That(this.Db.DropIndex<Item>(x => x.ID), Is.False);
            Assert.That(this.Db.DropIndex<ItemLink>("x"), Is.False);
            Assert.That(this.Diff(typeof(Item)), Is.Empty);
        });
    }

    [Test]
    public void Missing_Indexes_Are_Created_And_Old_Names_Replaced()
    {
        this.Db.CreateTable<Owner>();
        this.Db.CreateTable<Item>();
        Assert.That(this.Db.CreateMissingIndexes<Item>(), Is.Empty);

        this.Db.CreateIndex<Item>(x => x.OwnerID, name: "IX_old");
        this.Db.CreateIndex<Item>(x => x.OwnerID, true, "IX_unique");
        this.Db.CreateIndex<Item>(x => new { x.OwnerID, x.Points }, name: "IX_two");
        this.Db.DropIndex<Item>("idx_item_ownerid");
        this.Db.DropIndex<Item>("uidx_item_code");

        // an index with the right name, but the wrong columns
        this.Db.CreateIndex<Item>(x => x.Note, name: "uidx_item_code");

        if (this.Kind != DatabaseKind.MySql)
        {
            this.Run($"CREATE INDEX [IX_filter] ON {(this.Kind == DatabaseKind.SqlServer ? "[dbo]." : string.Empty)}[yaf_Item] ([OwnerID]) WHERE [Points] > 3");
        }

        Assert.That(this.Db.CreateMissingIndexes<Item>(), Is.EqualTo(new[] { "idx_item_ownerid", "uidx_item_code" }));

        var names = this.Db.GetIndexes<Item>().Select(index => index.Name).ToList();
        Assert.That(names, Is.SupersetOf(new[] { "idx_item_ownerid", "uidx_item_code", "IX_unique", "IX_two" }));
        Assert.That(names, Does.Not.Contain("IX_old"));
        Assert.That(names.Contains("IX_filter"), Is.EqualTo(this.Kind != DatabaseKind.MySql));
        Assert.That(this.Db.GetIndexes<Item>().Single(index => index.Name == "uidx_item_code").Columns, Is.EqualTo(new[] { "Code" }));
        Assert.That(this.Db.CreateMissingIndexes<Item>(), Is.Empty);
    }

    [Test]
    public void Views()
    {
        this.CreateItems();
        Assert.That(this.Db.DropView<ItemView>(), Is.False);

        this.Db.CreateView<ItemView>(this.Db.From<Item>().Where(x => x.Name == "it's" || x.Points == 5).Select(x => new { x.ID, x.Name }));
        Assert.That(this.Db.ViewExists<ItemView>(), Is.True);
        Assert.That(this.Db.ViewExists<Item>(), Is.False);
        Assert.That(this.Db.Select<ItemView>().Single().Name, Is.EqualTo("item"));
        Assert.That(this.Db.GetColumns<ItemView>().Select(column => column.Name), Is.EqualTo(new[] { "ID", "Name" }));
        Assert.That(this.Db.DropViewIndex<ItemView>("Item_PK"), Is.False);
        Assert.That(this.Db.DropView<ItemView>(), Is.True);

        if (this.Kind != DatabaseKind.SqlServer)
        {
            Assert.That(() => this.Db.CreateViewIndex<ItemView>("Item_PK", x => x.ID), Throws.TypeOf<NotSupportedException>().With.Message.Contains("can't have an index"));

            return;
        }

        this.Db.CreateView<ItemView>(this.Db.From<Item>().Select(x => new { x.ID, x.Name }), true);
        this.Db.CreateViewIndex<ItemView>("Item_PK", x => new { x.ID, x.Name });
        var index = this.Db.GetIndexes<ItemView>().Single();
        Assert.That((index.Name, index.IsUnique, index.Columns.Count), Is.EqualTo(("yaf_ItemView_Item_PK", true, 2)));
        Assert.That(this.Db.DropViewIndex<ItemView>("Item_PK"), Is.True);
        Assert.That(this.Db.DropViewIndex<ItemView>("Item_PK"), Is.False);
    }

    [Test]
    public void Functions_Are_Deleted()
    {
        Assert.That(this.Db.DropFunction("yaf_test"), Is.False);

        switch (this.Kind)
        {
            case DatabaseKind.Sqlite:
                return;
            case DatabaseKind.SqlServer:
                this.Db.Execute("CREATE FUNCTION [dbo].[yaf_test] (@a INT) RETURNS INT AS BEGIN RETURN @a END");
                break;
            case DatabaseKind.MySql:
                this.Db.Execute("SET GLOBAL log_bin_trust_function_creators = 1");
                this.Db.Execute("CREATE FUNCTION yaf_test (a INT) RETURNS INT DETERMINISTIC RETURN a");
                break;
            case DatabaseKind.PostgreSql:
                this.Db.Execute("CREATE FUNCTION yaf_test (a INT) RETURNS INT AS 'SELECT a' LANGUAGE sql");
                this.Db.Execute("CREATE FUNCTION yaf_test (a TEXT, b INT) RETURNS INT AS 'SELECT b' LANGUAGE sql");
                break;
        }

        Assert.That(this.Db.DropFunction("yaf_test"), Is.True);
        Assert.That(this.Db.DropFunction("yaf_test"), Is.False);
    }

    [Test]
    public async Task The_Asynchronous_Methods()
    {
        await this.Db.CreateTableAsync<Owner>();
        Assert.That(await this.Db.CreateTableIfNotExistsAsync<Item>(), Is.True);
        Assert.That(await this.Db.TableExistsAsync<Item>(), Is.True);
        Assert.That(await this.Db.GetTableNamesAsync(), Has.Count.EqualTo(2));
        await this.Db.DropColumnAsync<Item>(x => x.Points);
        Assert.That(await this.Db.ColumnExistsAsync<Item>(x => x.Points), Is.False);
        Assert.That(await this.Db.GetSchemaDiffAsync<Item>(), Has.Count.EqualTo(1));
        await this.Db.AddColumnAsync<Item>(x => x.Points);
        Assert.That(await this.Db.GetSchemaDiffAsync([typeof(Item), typeof(Owner)]), Is.Empty);
        Assert.That(await this.Db.ColumnMaxLengthAsync<Item>(x => x.Note), Is.EqualTo(100));
        Assert.That(await this.Db.ColumnIsNullableAsync<Item>("Note"), Is.True);
        Assert.That(await this.Db.GetPrimaryKeyAsync<Item>(), Is.Not.Null);
        Assert.That(await this.Db.DropIndexAsync<Item>("idx_item_ownerid"), Is.EqualTo(true));
        Assert.That(await this.Db.CreateMissingIndexesAsync<Item>(), Has.Count.EqualTo(1));
        await this.Db.CreateViewAsync<ItemView>(this.Db.From<Item>().Select(x => new { x.ID, x.Name }));
        Assert.That(await this.Db.DropViewAsync<ItemView>(), Is.True);

        if (this.CanAlterTables)
        {
            await this.Db.AlterColumnAsync<Item>(x => x.Note);
            Assert.That(await this.Db.DropConstraintAsync<Item>("FK_yaf_Item_yaf_Owner_OwnerID"), Is.True);
        }

        Assert.That(await this.Db.DropTableAsync<Item>(), Is.True);
    }

    [Test]
    public async Task Columns_Are_Described_Asynchronously()
    {
        this.Db.CreateTable<Owner>();
        this.Db.CreateTable<Item>();

        Assert.That(await this.Db.GetColumnsAsync<Item>(), Is.EqualTo(this.Db.GetColumns<Item>()).UsingPropertiesComparer());
        Assert.That(await this.Db.ColumnDataTypeAsync<Item>(x => x.Note), Is.EqualTo(this.Db.ColumnDataType<Item>(x => x.Note)));
        Assert.That(await this.Db.ColumnDataTypeAsync<Item>("Note"), Is.EqualTo(this.Db.ColumnDataType<Item>("Note")));
        Assert.That(await this.Db.ColumnMaxLengthAsync<Item>("Note"), Is.EqualTo(100));
        Assert.That(await this.Db.ColumnIsNullableAsync<Item>(x => x.Name), Is.False);
        Assert.That(this.Db.ColumnIsNullable<Item>("Note"), Is.True);
        Assert.That(this.Db.ColumnIsNullable<Item>("Name"), Is.False);
        Assert.That(async () => await this.Db.ColumnIsNullableAsync<Item>("Nothing"), Throws.InvalidOperationException);

        Assert.That(await this.Db.ColumnExistsAsync<Item>("Note"), Is.True);
        await this.Db.DropColumnAsync<Item>("Note");
        Assert.That(await this.Db.ColumnExistsAsync<Item>("Note"), Is.False);
    }

    [Test]
    public async Task Keys_And_Indexes_Asynchronously()
    {
        this.Db.CreateTable<Owner>();
        this.Db.CreateTable<Item>();

        Assert.That(await this.Db.GetConstraintsAsync<Item>(), Is.Not.Empty.And.EqualTo(this.Db.GetConstraints<Item>()).UsingPropertiesComparer());
        Assert.That(await this.Db.GetForeignKeysAsync<Item>(), Has.Count.EqualTo(1).And.EqualTo(this.Db.GetForeignKeys<Item>()).UsingPropertiesComparer());
        Assert.That((await this.Db.GetConstraintAsync<Item>(x => x.OwnerID, ConstraintKind.ForeignKey))!.Columns, Is.EqualTo(new[] { "OwnerID" }));
        Assert.That((await this.Db.GetConstraintAsync<Item>("OwnerID", ConstraintKind.Unique))!.Columns, Is.EqualTo(new[] { "OwnerID", "Name" }));
        Assert.That(await this.Db.GetConstraintAsync<Item>("Note"), Is.Null);

        await this.Db.CreateIndexAsync<Item>(x => new { x.Name, x.Points }, true, "own");
        Assert.That(await this.Db.GetIndexesAsync<Item>(), Is.EqualTo(this.Db.GetIndexes<Item>()).UsingPropertiesComparer());
        Assert.That(this.Db.GetIndexes<Item>().Single(index => index.Name == "own").IsUnique, Is.True);
        await this.Db.CreateIndexAsync<Item>(x => x.Small);
        Assert.That(await this.Db.DropIndexAsync<Item>(x => x.Small), Is.True);
        Assert.That(await this.Db.DropIndexAsync<Item>(x => x.Small), Is.False);
    }

    [Test]
    public async Task Keys_Are_Changed_Asynchronously()
    {
        const string Key = "FK_yaf_Item_yaf_Owner_OwnerID";
        this.Db.CreateTable<Owner>();
        this.CreateChanged<Item>((@"<Note> (\w[\w ]*)\(100\)", "<OldNote> $1(80)"));
        this.Db.CreateTable<ItemLink>();

        if (!this.CanAlterTables)
        {
            Assert.Multiple(() =>
            {
                Assert.That(async () => await this.Db.AddForeignKeyAsync<Item>(x => x.OwnerID), Throws.TypeOf<NotSupportedException>());
                Assert.That(async () => await this.Db.AddForeignKeyAsync<Item, Owner>(x => x.OwnerID, x => x.ID), Throws.TypeOf<NotSupportedException>());
                Assert.That(async () => await this.Db.DropForeignKeyAsync<Item>(Key), Throws.TypeOf<NotSupportedException>());
                Assert.That(async () => await this.Db.DropPrimaryKeyAsync<ItemLink>(), Throws.TypeOf<NotSupportedException>());
                Assert.That(async () => await this.Db.AddCompositePrimaryKeyAsync<ItemLink>(x => x.Position), Throws.TypeOf<NotSupportedException>());
                Assert.That(async () => await this.Db.AlterColumnAsync<Item>(x => x.Note, "OldNote"), Throws.TypeOf<NotSupportedException>());
            });

            return;
        }

        await this.Db.AlterColumnAsync<Item>(x => x.Note, "OldNote");
        Assert.That(this.Diff(typeof(Item)), Is.Empty);

        Assert.That(await this.Db.DropForeignKeyAsync<Item>(Key), Is.True);
        Assert.That(await this.Db.DropForeignKeyAsync<Item>(Key), Is.False);
        await this.Db.AddForeignKeyAsync<Item>(x => x.OwnerID);
        Assert.That(this.Db.DropForeignKey<Item>(Key), Is.True);
        await this.Db.AddForeignKeyAsync<Item, Owner>(x => x.OwnerID, x => x.ID, "CASCADE", "FK_own");
        Assert.That(this.Db.GetForeignKeys<Item>().Single().OnDelete, Is.EqualTo("CASCADE"));

        if (this.Kind == DatabaseKind.MySql)
        {
            // the foreign key of ItemID uses the index of the key
            this.Db.CreateIndex<ItemLink>(x => x.ItemID);
        }

        Assert.That(await this.Db.DropPrimaryKeyAsync<ItemLink>(), Is.True);
        await this.Db.AddCompositePrimaryKeyAsync<ItemLink>(x => new { x.Position, x.OwnerID });
        Assert.That(this.Db.GetPrimaryKey<ItemLink>()!.Columns, Is.EqualTo(new[] { "Position", "OwnerID" }));
    }

    [Test]
    public async Task Views_And_Names_Asynchronously()
    {
        await this.Db.CreateViewAsync<ItemView>("SELECT 1 AS " + this.QuoteBrackets("[ID]"));
        Assert.That(await this.Db.ViewExistsAsync<ItemView>(), Is.True);
        Assert.That(await this.Db.DropViewIndexAsync<ItemView>("Item_PK"), Is.False);
        Assert.That(await this.Db.DropViewAsync<ItemView>(), Is.True);
        Assert.That(await this.Db.ViewExistsAsync<ItemView>(), Is.False);
        Assert.That(await this.Db.DropFunctionAsync("yaf_test"), Is.False);

        this.Db.CreateTable<Owner>();
        this.Db.CreateTable<Item>();

        if (this.Kind == DatabaseKind.SqlServer)
        {
            this.Db.CreateView<ItemView>(this.Db.From<Item>().Select(x => new { x.ID, x.Name }), true);
            await this.Db.CreateViewIndexAsync<ItemView>("Item_PK", x => x.ID);
            Assert.That(await this.Db.DropViewIndexAsync<ItemView>("Item_PK"), Is.True);
            this.Db.DropView<ItemView>();
        }
        else
        {
            Assert.That(async () => await this.Db.CreateViewIndexAsync<ItemView>("Item_PK", x => x.ID), Throws.TypeOf<NotSupportedException>());
        }

        Assert.That(await this.Db.DropTableAsync("yaf_Item"), Is.True);
        Assert.That(await this.Db.DropTableAsync("yaf_Item"), Is.False);
    }

    /// <summary>
    /// Only SQLite needs it, there the asynchronous method does the same as the other one.
    /// </summary>
    [Test]
    public async Task Rebuild_Table_Asynchronously()
    {
        this.CreateItems();

        if (this.CanAlterTables)
        {
            Assert.That(() => this.Db.RebuildTable<Item>(), Throws.TypeOf<NotSupportedException>().With.Message.Contains("does not have to be built again"));

            return;
        }

        this.Run("ALTER TABLE [yaf_Item] ADD [Old] INTEGER NULL");
        await this.Db.RebuildTableAsync<Item>(true);
        Assert.That(this.Diff(typeof(Item)), Is.Empty);
        Assert.That(this.Db.Single<Item>()!.Name, Is.EqualTo("item"));
    }

    [Test]
    public void The_Changes_Of_An_Open_Transaction_Are_Seen()
    {
        this.CreateItems();

        using (this.Db.BeginTransaction())
        {
            this.Db.DropColumn<Item>(x => x.Points);
            this.Db.DropIndex<Item>("uidx_item_code");
            this.Db.CreateTable<ItemLink>();

            Assert.That(this.Db.ColumnExists<Item>(x => x.Points), Is.False);
            Assert.That(this.Db.GetTableNames(), Has.Count.EqualTo(3));
            Assert.That(
                this.Db.GetSchemaDiff([typeof(Owner), typeof(Item), typeof(ItemLink)]).Select(change => (change.Type, change.Name)),
                Is.EqualTo(new[] { (SchemaChangeType.AddColumn, "Points"), (SchemaChangeType.CreateIndex, "uidx_item_code") }));
        }

        if (this.Kind != DatabaseKind.MySql)
        {
            Assert.That(this.Diff(typeof(Owner), typeof(Item)), Is.Empty);
            Assert.That(this.Db.TableExists<ItemLink>(), Is.False);
        }
    }

    private void CreateItems()
    {
        this.Db.CreateTable<Owner>();
        this.Db.CreateTable<Item>();
        this.Db.Insert(new Owner { Name = "owner" });
        this.Db.Insert(new Item { OwnerID = 1, Name = "item", Points = 5, Created = SampleData.Start, Code = "a" });
    }

    private class ItemView
    {
        public int ID { get; set; }

        public string? Name { get; set; }
    }

    private class WithLongIndex
    {
        public int ID { get; set; }

        [Index]
        [MaxText]
        public string? Text { get; set; }
    }

    private class Plain
    {
        public int ID { get; set; }

        public string? Name { get; set; }
    }

    [Alias("Plain")]
    private class PlainWithOwner
    {
        public int ID { get; set; }

        public string? Name { get; set; }

        [ForeignKey(typeof(Owner), OnDelete = "SET NULL")]
        [Index]
        public int? OwnerID { get; set; }
    }

    [Test]
    public void A_Text_Default_Is_No_Number()
    {
        this.Run($"CREATE TABLE [yaf_Coded] ([ID] INT NOT NULL PRIMARY KEY, [Code] {this.Select("NVARCHAR", "VARCHAR", "VARCHAR", "NVARCHAR")}(20) DEFAULT '7')");

        Assert.That(this.Db.GetSchemaDiff<Coded>().Select(change => change.Type), Has.Member(YAF.Orm.Schemas.SchemaChangeType.AlterDefault));
    }

    private class Coded
    {
        [PrimaryKey]
        public int ID { get; set; }

        [Default("007")]
        [StringLength(20)]
        public string? Code { get; set; }
    }

    [Test]
    public void Defaults_Of_Guid_And_TimeSpan()
    {
        this.Db.CreateTable<Keyed>();
        this.Run("INSERT INTO [yaf_Keyed] ([ID]) VALUES (1)");
        var row = this.Db.Single<Keyed>()!;

        Assert.That((row.Key, row.Typed, row.Span), Is.EqualTo((new Guid(Keyed.Id), new Guid(Keyed.Id), new TimeSpan(1, 30, 0))));
        Assert.That(this.Diff(typeof(Keyed)), Is.Empty);
    }

    private class Keyed
    {
        public const string Id = "01234567-89ab-cdef-0123-456789abcdef";

        [PrimaryKey]
        public int ID { get; set; }

        [Default(Id)]
        public Guid Key { get; set; }

        [Default(typeof(Guid), Id)]
        public Guid? Typed { get; set; }

        [Default("01:30:00")]
        public TimeSpan Span { get; set; }
    }
}
