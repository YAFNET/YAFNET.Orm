// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Linq;

using NUnit.Framework;

using YAF.Orm.Attributes;
using YAF.Orm.Schemas;

namespace YAF.Orm.Tests;

/// <summary>
/// The comparison finds each type of change, and its SQL makes the table the same as the model.
/// </summary>
[TestFixtureSource(typeof(Drivers), nameof(Drivers.Fixtures))]
public class SchemaDiffTests(TestDriver driver) : SchemaTest(driver)
{
    private const string UniqueConstraint = @",\s+CONSTRAINT .UC_yaf_Item_OwnerID_Name. UNIQUE \([^)]*\)";

    private const string ForeignKey = @",\s+CONSTRAINT .FK_yaf_Item_yaf_Owner_OwnerID. FOREIGN KEY \([^)]*\) REFERENCES [^(]*\([^)]*\)";

    private static readonly Type[] Types = [typeof(Owner), typeof(Item), typeof(ItemLink)];

    private string Text100 => this.Select("NVARCHAR(100)", "VARCHAR(100)", "CHARACTER VARYING(100)", "NVARCHAR(100)");

    private string Integer => this.Select("INT", "INT(11)", "INTEGER", "INTEGER");

    [Test]
    public void New_Tables_Have_No_Differences()
    {
        this.CreateTables();

        Assert.That(this.Diff(Types), Is.Empty);
        Assert.That(this.Db.GetSchemaDiff<Item>(), Is.Empty);
    }

    [Test]
    public void A_Missing_Table()
    {
        this.Db.CreateTable<Owner>();
        this.Db.CreateTable<Item>();

        var change = this.Check("CreateTable: Table yaf_ItemLink isn't in the database");
        Assert.That((change.Table, change.Name, change.Columns.Count), Is.EqualTo(("yaf_ItemLink", "yaf_ItemLink", 3)));
    }

    [Test]
    public void A_Missing_Column()
    {
        this.CreateTables();
        this.Db.DropColumn<Item>(x => x.Note);

        var change = this.Check($"AddColumn: Column yaf_Item.Note isn't in the database: {this.Text100} NULL");
        Assert.That((change.Table, change.Name, change.Columns.Single()), Is.EqualTo(("yaf_Item", "Note", "Note")));
        Assert.That(change.Sql, Is.Not.Null);
    }

    [Test]
    public void A_Missing_Column_That_Is_Required()
    {
        this.CreateTables();
        this.Db.DropColumn<Item>(x => x.Small);

        var change = this.Check($"AddColumn: Column yaf_Item.Small isn't in the database: {this.Integer} NOT NULL");
        Assert.That(change.Sql == null, Is.EqualTo(this.Kind == DatabaseKind.Sqlite));
    }

    [Test]
    public void A_Column_That_Is_Not_In_The_Model()
    {
        this.CreateTables();
        this.Run($"ALTER TABLE {this.ItemTable} ADD [Extra] INT DEFAULT 1 NOT NULL");

        this.Check($"DropColumn: Column yaf_Item.Extra isn't in Item: {this.Select("INT", "INT(11)", "INTEGER", "INT")} NOT NULL");
    }

    [Test]
    public void Another_Length()
    {
        this.CreateTables((@"(<Note> \w[\w ]*)\(100\)", "$1(80)"));

        this.Check($"AlterColumn: Column yaf_Item.Note is {this.Text100.Replace("100", "80")} NULL in the database, {this.Text100} NULL in Item");
    }

    [Test]
    public void Another_Length_With_Default_And_Index()
    {
        this.CreateTables((@"(<Code> \w[\w ]*)\(20\)", "$1(10)"));
        var type = this.Text100.Replace("100", "20");

        this.Check($"AlterColumn: Column yaf_Item.Code is {type.Replace("20", "10")} NOT NULL in the database, {type} NOT NULL in Item");
    }

    [Test]
    public void Another_Type()
    {
        this.CreateTables((@"(<Price> \w+)\(38,10\)", "$1(10,2)"));
        var type = this.Select("DECIMAL", "DECIMAL", "NUMERIC", "DECIMAL");

        this.Check($"AlterColumn: Column yaf_Item.Price is {type}(10,2) NULL in the database, {type}(38,10) NULL in Item");
    }

    [Test]
    public void Another_Null()
    {
        this.CreateTables(("(<Note>[^\n]*?) NULL", "$1 NOT NULL"));

        this.Check($"AlterColumn: Column yaf_Item.Note is {this.Text100} NOT NULL in the database, {this.Text100} NULL in Item");
    }

    [Test]
    public void No_Generated_Values()
    {
        var text = this.Database.Dialect.Schema.GetCreateTableSql<Owner>();
        this.Db.Execute(text.Replace("IDENTITY(1,1) ", string.Empty).Replace("AUTO_INCREMENT ", string.Empty).Replace("SERIAL", "INTEGER").Replace(" AUTOINCREMENT", string.Empty));

        var change = this.Db.GetSchemaDiff<Owner>().Single();
        Assert.That(change.ToString(), Is.EqualTo($"AlterColumn: Column yaf_Owner.OwnerID is {this.Integer} NOT NULL in the database, {this.Integer} AUTOINCREMENT NOT NULL in Owner"));
        Assert.That(change.Sql == null, Is.EqualTo(this.Kind != DatabaseKind.MySql));

        if (this.Kind == DatabaseKind.MySql)
        {
            this.Db.Execute(change.Sql!);
            Assert.That(this.Diff(typeof(Owner)), Is.Empty);
        }
        else if (this.CanAlterTables)
        {
            Assert.That(() => this.Db.AlterColumn<Owner>(x => x.ID), Throws.TypeOf<NotSupportedException>().With.Message.Contains("generated"));
        }
    }

    [Test]
    public void Another_Default()
    {
        this.CreateTables((@"DEFAULT (\(\()?5", "DEFAULT ${1}7"));

        this.Check($"AlterDefault: Default of yaf_Item.Points is DEFAULT {this.Number(7)} in the database, DEFAULT {this.Number(5)} in Item");
    }

    [Test]
    public void A_Missing_Default()
    {
        this.CreateTables((@"(<Points>[^\n]*) DEFAULT [^\n]*,", "$1,"));

        this.Check($"AlterDefault: Default of yaf_Item.Points is no default in the database, DEFAULT {this.Number(5)} in Item");
    }

    [Test]
    public void A_Default_That_Is_Not_In_The_Model()
    {
        this.CreateTables(("(<Small>[^\n]*),", "$1 DEFAULT 3,"));

        this.Check($"AlterDefault: Default of yaf_Item.Small is DEFAULT {this.Number(3)} in the database, no default in Item");
    }

    [Test]
    public void Defaults_With_The_Same_Value_Are_Equal()
    {
        this.CreateTables(
            ("DEFAULT [^,]*'it''s'\\)?", this.Select("DEFAULT 'it''s'", "DEFAULT \"it's\"", "DEFAULT ('it''s')", "DEFAULT ('it''s')")),
            (@"(<Title>[^\n]*NOT NULL)", "$1 DEFAULT ''"),
            (@"(<Note>[^\n]*NULL)", "$1 DEFAULT NULL"));

        Assert.That(this.Diff(Types), Is.Empty);
    }

    [Test]
    public void A_Missing_Primary_Key()
    {
        this.Db.CreateTable<Owner>();
        this.Db.CreateTable<Item>();
        this.CreateChanged<ItemLink>((@",\s+CONSTRAINT .\w+. PRIMARY KEY \([^)]*\)", string.Empty));

        this.Check("AddPrimaryKey: Table yaf_ItemLink has no primary key in the database, (ItemID, OwnerID) in ItemLink");
    }

    [Test]
    public void Another_Primary_Key()
    {
        this.Db.CreateTable<Owner>();
        this.Db.CreateTable<Item>();
        this.CreateChanged<ItemLink>((@"PRIMARY KEY \([^)]*\)", "PRIMARY KEY (<ItemID>, <Position>)"));

        var change = this.Check("AlterPrimaryKey: Primary key of yaf_ItemLink is (ItemID, Position) in the database, (ItemID, OwnerID) in ItemLink");
        Assert.That(change.Columns, Is.EqualTo(new[] { "ItemID", "Position" }));
    }

    [Test]
    public void A_Missing_Unique_Constraint()
    {
        this.CreateTables(("(?i)" + UniqueConstraint, string.Empty));

        this.Check($"AddConstraint: Unique constraint {this.LowerInPostgreSql("UC_yaf_Item_OwnerID_Name")} of yaf_Item isn't in the database: (OwnerID, Name)");
    }

    [Test]
    public void A_Unique_Constraint_That_Is_Not_In_The_Model()
    {
        this.CreateTables((ForeignKey, ", CONSTRAINT <UC_x> UNIQUE (<Name>)$0"));

        this.Check($"DropConstraint: Unique constraint {(this.CanAlterTables ? "UC_x " : string.Empty)}of yaf_Item isn't in Item: (Name)");
    }

    [Test]
    public void A_Missing_Foreign_Key()
    {
        this.CreateTables((ForeignKey, string.Empty));

        this.Check("AddForeignKey: Foreign key FK_yaf_Item_yaf_Owner_OwnerID of yaf_Item isn't in the database: (OwnerID) REFERENCES yaf_Owner (OwnerID)");
    }

    [Test]
    public void Another_Rule_Of_A_Foreign_Key()
    {
        this.CreateTables((ForeignKey, "$0 ON DELETE CASCADE"));

        this.Check(
            "AlterForeignKey: Foreign key FK_yaf_Item_yaf_Owner_OwnerID of yaf_Item is (OwnerID) REFERENCES yaf_Owner (OwnerID) ON DELETE CASCADE in the database, "
            + "(OwnerID) REFERENCES yaf_Owner (OwnerID) in Item");
    }

    [Test]
    public void A_Foreign_Key_That_Is_Not_In_The_Model()
    {
        this.CreateTables((ForeignKey, $"$0, CONSTRAINT <FK_x> FOREIGN KEY (<Small>) REFERENCES {this.Database.Dialect.Schema.Quote(this.Database.Dialect.Schema.DefineTable(typeof(Owner)).Name)} (<OwnerID>) ON DELETE CASCADE"));

        this.Check($"DropForeignKey: Foreign key {(this.CanAlterTables ? "FK_x " : string.Empty)}of yaf_Item isn't in Item: (Small) REFERENCES yaf_Owner (OwnerID) ON DELETE CASCADE");
    }

    [Test]
    public void A_Missing_Index()
    {
        this.CreateTables();
        this.Db.DropIndex<Item>("uidx_item_code");

        this.Check("CreateIndex: Index uidx_item_code of yaf_Item isn't in the database");
    }

    [Test]
    public void Another_Index_With_The_Name()
    {
        this.CreateTables();
        this.Db.DropIndex<Item>("uidx_item_code");
        this.Db.CreateIndex<Item>(x => new { x.Code, x.Note }, name: "uidx_item_code");

        var change = this.Check("AlterIndex: Index uidx_item_code of yaf_Item is (Code, Note) in the database, UNIQUE (Code) in Item");
        Assert.That(change.Columns, Is.EqualTo(new[] { "Code", "Note" }));
    }

    [Test]
    public void An_Index_With_A_Column_That_Is_Not_In_The_Model()
    {
        this.CreateTables();
        this.Run($"ALTER TABLE {this.ItemTable} ADD [Extra] INT NULL");
        this.Run($"CREATE INDEX [IX_Extra] ON {this.ItemTable} ([Extra])");

        var changes = this.Db.GetSchemaDiff(Types);
        Assert.That(changes.Select(change => change.ToString()), Is.EqualTo(new[]
        {
            "DropIndex: Index IX_Extra of yaf_Item isn't in Item: (Extra)",
            $"DropColumn: Column yaf_Item.Extra isn't in Item: {this.Select("INT", "INT(11)", "INTEGER", "INT")} NULL"
        }));

        this.Apply(changes);
    }

    /// <summary>
    /// An index can belong to the owner of the database, so it is only reported.
    /// </summary>
    [Test]
    public void An_Index_That_Is_Not_In_The_Model_Is_Kept()
    {
        this.CreateTables();
        this.Db.CreateIndex<Item>(x => new { x.Note, x.Points }, name: "IX_own");
        this.Db.CreateIndex<Item>(x => x.OwnerID, name: "IX_old");

        var changes = this.Db.GetSchemaDiff<Item>();
        Assert.That(changes.Select(change => change.ToString()), Is.EquivalentTo(new[]
        {
            "IndexNotInModel: Index IX_own of yaf_Item isn't in Item: (Note, Points). It's kept, it can be an index of the owner of the database",
            "IndexNotInModel: Index IX_old of yaf_Item isn't in Item: (OwnerID). It has the columns of idx_item_ownerid, CreateMissingIndexes replaces it"
        }));
        Assert.That(changes, Has.All.Property(nameof(SchemaChange.Sql)).Null);
    }

    /// <summary>
    /// The texts have everything the index has. The condition is the text of the database.
    /// </summary>
    [Test]
    public void The_Included_Columns_And_The_Condition_Of_An_Index()
    {
        this.CreateTables();
        this.Run($"ALTER TABLE {this.ItemTable} ADD [Extra] INT NULL");
        this.Db.DropIndex<Item>("idx_item_ownerid");
        this.CreateSpecialIndex("idx_item_ownerid", "[Code]", "[Size], [Note]", "[Points] > 1");
        this.CreateSpecialIndex("IX_own", "[Note]", "[Size], [Name]", "[Points] > 1");
        this.CreateSpecialIndex("IX_extra", "[Extra], [Note]", "[Size]", null);
        this.CreateSpecialIndex("IX_included", "[Points], [Note]", "[Extra]", null);

        var condition = this.Select(" WHERE ([Points]>(1))", string.Empty, " WHERE (\"Points\" > 1)", " WHERE \"Points\" > 1");
        var hasIncluded = this.Kind is DatabaseKind.SqlServer or DatabaseKind.PostgreSql;
        var kept = "isn't in Item: (Points, Note). It's kept, it can be an index of the owner of the database";
        var changes = this.Db.GetSchemaDiff(Types);

        Assert.That(changes.Where(change => change.Type != SchemaChangeType.DropColumn).Select(change => change.ToString()), Is.EquivalentTo(new[]
        {
            $"DropIndex: Index IX_extra of yaf_Item isn't in Item: (Extra, Note){(hasIncluded ? " INCLUDE (Size)" : string.Empty)}",
            hasIncluded ? "DropIndex: Index IX_included of yaf_Item isn't in Item: (Points, Note) INCLUDE (Extra)" : "IndexNotInModel: Index IX_included of yaf_Item " + kept,
            $"AlterIndex: Index idx_item_ownerid of yaf_Item is (Code){(hasIncluded ? " INCLUDE (Size, Note)" : string.Empty)}{condition} in the database, (OwnerID) in Item",
            $"IndexNotInModel: Index IX_own of yaf_Item isn't in Item: (Note){(hasIncluded ? " INCLUDE (Size, Name)" : string.Empty)}{condition}. "
            + "It's kept, it can be an index of the owner of the database"
        }));

        foreach (var change in changes.Where(change => change.Sql != null))
        {
            this.Db.Execute(change.Sql!);
        }

        Assert.That(this.Db.GetSchemaDiff(Types).Select(change => change.Type), Has.All.EqualTo(SchemaChangeType.IndexNotInModel));
    }

    /// <summary>
    /// The changes can be made in their order.
    /// </summary>
    [Test]
    public void Several_Changes_Of_A_Table()
    {
        this.Db.CreateTable<Owner>();
        this.Db.CreateTable<Before>();
        this.Run($"INSERT INTO {this.ItemTable.Replace("Item", "Version")} ([ID], [Old]) VALUES (1, 2)");
        this.Run("CREATE INDEX [IX_old] ON " + this.ItemTable.Replace("Item", "Version") + " ([Old])");

        var changes = this.Db.GetSchemaDiff<After>();
        Assert.That(
            changes.Select(change => change.Type),
            Is.EqualTo(new[]
            {
                SchemaChangeType.DropIndex, SchemaChangeType.AddColumn, SchemaChangeType.AddColumn, SchemaChangeType.DropColumn, SchemaChangeType.AddForeignKey,
                SchemaChangeType.CreateIndex
            }.Where(type => this.CanAlterTables || type != SchemaChangeType.AddForeignKey)));
        this.Apply(changes);

        Assert.That(this.Diff(typeof(After)), Is.Empty);
        Assert.That(this.Db.Single<After>()!.Number, Is.EqualTo(4));
    }

    [Test]
    public void Tables_Can_Be_Ignored()
    {
        var options = new SchemaDiffOptions { IgnoreTables = ["YAF_ITEM", "ItemLink"] };
        this.Run("CREATE TABLE [other] ([a] INT)");

        Assert.That(this.Db.GetSchemaDiff(Types, options).Select(change => change.Table), Is.EqualTo(new[] { "yaf_Owner" }));
        Assert.That(this.Db.GetSchemaDiff<Item>(options), Is.Empty);
    }

    /// <summary>
    /// Creates an index with the parts the database has.
    /// </summary>
    private void CreateSpecialIndex(string name, string columns, string included, string? condition)
    {
        var hasIncluded = this.Kind is DatabaseKind.SqlServer or DatabaseKind.PostgreSql;
        this.Run(
            $"CREATE INDEX [{name}] ON {this.ItemTable} ({columns})"
            + (hasIncluded ? $" INCLUDE ({included})" : string.Empty)
            + (condition == null || this.Kind == DatabaseKind.MySql ? string.Empty : " WHERE " + condition));
    }

    private string ItemTable => this.Kind == DatabaseKind.SqlServer ? "[dbo].[yaf_Item]" : "[yaf_Item]";

    private string Number(int number)
    {
        return this.Kind == DatabaseKind.SqlServer ? $"(({number}))" : number.ToString();
    }

    private string LowerInPostgreSql(string name)
    {
        return this.Kind == DatabaseKind.PostgreSql ? name.ToLowerInvariant() : name;
    }

    private void CreateTables(params (string Before, string After)[] changes)
    {
        this.Db.CreateTable<Owner>();
        this.CreateChanged<Item>(changes);
        this.Db.CreateTable<ItemLink>();
    }

    /// <summary>
    /// Checks the text of the only difference and makes the change.
    /// </summary>
    private SchemaChange Check(string expected)
    {
        var changes = this.Db.GetSchemaDiff(Types);
        Assert.That(changes.Select(change => change.ToString()), Is.EqualTo(new[] { expected }));
        this.Apply(changes);

        return changes[0];
    }

    /// <summary>
    /// Runs the SQL of the changes. If one has none in SQLite, the table is built again.
    /// </summary>
    private void Apply(System.Collections.Generic.List<SchemaChange> changes)
    {
        foreach (var change in changes)
        {
            if (change.Sql != null)
            {
                this.Db.Execute(change.Sql);
            }
            else
            {
                Assert.That(this.Kind, Is.EqualTo(DatabaseKind.Sqlite), change.ToString());

                if (change.Table == "yaf_Item")
                {
                    this.Db.RebuildTable<Item>(true);
                }
                else
                {
                    this.Db.RebuildTable<ItemLink>(true);
                }
            }
        }

        Assert.That(this.Diff(Types.Where(type => changes.Exists(change => change.Table == "yaf_" + type.Name)).ToArray()), Is.Empty);
    }

    [Alias("Version")]
    private class Before
    {
        public int ID { get; set; }

        public int? Old { get; set; }
    }

    [Alias("Version")]
    private class After
    {
        public int ID { get; set; }

        [References(typeof(Owner))]
        [Index]
        public int? OwnerID { get; set; }

        [Default(4)]
        public int Number { get; set; }
    }
}
