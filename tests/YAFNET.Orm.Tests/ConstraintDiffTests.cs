// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

using NUnit.Framework;

using YAF.Orm.Attributes;
using YAF.Orm.Schemas;

namespace YAF.Orm.Tests;

/// <summary>
/// The comparison finds constraints by what they do. Databases of old versions have the same ones with other names.
/// </summary>
[TestFixtureSource(typeof(Drivers), nameof(Drivers.Fixtures))]
public class ConstraintDiffTests(TestDriver driver) : SchemaTest(driver)
{
    private static readonly SchemaChangeType[] IndexTypes =
        [SchemaChangeType.CreateIndex, SchemaChangeType.AlterIndex, SchemaChangeType.DropIndex, SchemaChangeType.IndexNotInModel];

    private TableDefinition Table => this.Database.Dialect.Schema.DefineTable(typeof(Entry));

    private ObjectName OwnerTable => this.Database.Dialect.Schema.DefineTable(typeof(Owner)).Name;

    [Test]
    public async Task Equal_Constraints_With_Other_Names()
    {
        this.CreateTables(
            [this.Reference("FK_yaf_Entry_yaf_Owner", "OwnerID"), this.Reference("FK_editor", "EditorID", "SET NULL"), this.Parent("FK_parent")],
            [Unique("IX_yaf_Entry", "Name", "Number"), Unique("IX_code", "Code")]);

        Assert.That(this.Diff(typeof(Entry)), Is.Empty);
        Assert.That(await this.Db.GetSchemaDiffAsync<Entry>(), Is.Empty);
    }

    [Test]
    public void Names_That_Are_Swapped()
    {
        var keys = this.Table.ForeignKeys;
        this.CreateTables(
            [this.Reference(keys[1].Name, "OwnerID"), this.Reference(keys[0].Name, "EditorID", "SET NULL"), this.Parent("FK_parent")],
            [Unique(this.Table.UniqueConstraints[1].Name, "Name", "Number"), Unique(this.Table.UniqueConstraints[0].Name, "Code")]);

        Assert.That(this.Diff(typeof(Entry)), Is.Empty);
    }

    [Test]
    public void Another_Rule_And_Another_Name()
    {
        this.CreateTables([this.Reference("FK_old", "EditorID", "CASCADE"), this.Table.ForeignKeys[0], this.Table.ForeignKeys[2]]);

        var change = this.Check(
            $"AlterForeignKey: Foreign key {this.Name("FK_old", "FK_yaf_Entry_yaf_Owner_EditorID")} of yaf_Entry is (EditorID) REFERENCES yaf_Owner (OwnerID) ON DELETE CASCADE "
            + "in the database, (EditorID) REFERENCES yaf_Owner (OwnerID) ON DELETE SET NULL in Entry").Single();
        Assert.That(change.Name, Is.EqualTo(this.Name("FK_old", "FK_yaf_Entry_yaf_Owner_EditorID")));
        this.CheckForeignKey("FK_yaf_Entry_yaf_Owner_EditorID", "SET NULL");
    }

    /// <summary>
    /// A model has no rule for changed keys.
    /// </summary>
    [Test]
    public void Another_Rule_For_Updates()
    {
        this.CreateTables([this.Reference("FK_old", "OwnerID", "NO ACTION ON UPDATE CASCADE"), .. this.Table.ForeignKeys.Skip(1)]);
        Assert.That(this.Db.GetForeignKeys<Entry>().Select(key => (key.Columns.Single(), key.OnUpdate)), Is.EquivalentTo(new[] { ("OwnerID", "CASCADE"), ("EditorID", null), ("ParentID", null) }));

        this.Check(
            $"AlterForeignKey: Foreign key {this.Name("FK_old", "FK_yaf_Entry_yaf_Owner_OwnerID")} of yaf_Entry is (OwnerID) REFERENCES yaf_Owner (OwnerID) ON UPDATE CASCADE "
            + "in the database, (OwnerID) REFERENCES yaf_Owner (OwnerID) in Entry");
    }

    [Test]
    public void A_Second_Equal_Foreign_Key()
    {
        this.CreateTables([this.Reference("FK_a", "OwnerID"), .. this.Table.ForeignKeys]);

        this.Check($"DropForeignKey: Foreign key {this.Name("FK_a ")}of yaf_Entry isn't in Entry: (OwnerID) REFERENCES yaf_Owner (OwnerID)");
        this.CheckForeignKey("FK_yaf_Entry_yaf_Owner_OwnerID", null);
    }

    /// <summary>
    /// Without the name of the model the one with the same rules stays.
    /// </summary>
    [Test]
    public void Two_Equal_Foreign_Keys_With_Other_Names_And_Rules()
    {
        this.CreateTables([this.Reference("FK_a", "EditorID"), this.Reference("FK_b", "EditorID", "SET NULL"), this.Table.ForeignKeys[0], this.Table.ForeignKeys[2]]);

        this.Check($"DropForeignKey: Foreign key {this.Name("FK_a ")}of yaf_Entry isn't in Entry: (EditorID) REFERENCES yaf_Owner (OwnerID)");
        this.CheckForeignKey("FK_b", "SET NULL");
    }

    /// <summary>
    /// The name comes before the rules. SQLite has no names, there the rules decide.
    /// </summary>
    [Test]
    public void Two_Equal_Foreign_Keys_And_The_Name_Has_Another_Rule()
    {
        this.CreateTables([this.Reference("FK_b", "EditorID", "SET NULL"), this.Reference("FK_yaf_Entry_yaf_Owner_EditorID", "EditorID"), this.Table.ForeignKeys[0], this.Table.ForeignKeys[2]]);

        this.Check(this.CanAlterTables
            ?
            [
                "DropForeignKey: Foreign key FK_b of yaf_Entry isn't in Entry: (EditorID) REFERENCES yaf_Owner (OwnerID) ON DELETE SET NULL",
                "AlterForeignKey: Foreign key FK_yaf_Entry_yaf_Owner_EditorID of yaf_Entry is (EditorID) REFERENCES yaf_Owner (OwnerID) in the database, "
                + "(EditorID) REFERENCES yaf_Owner (OwnerID) ON DELETE SET NULL in Entry"
            ]
            : ["DropForeignKey: Foreign key of yaf_Entry isn't in Entry: (EditorID) REFERENCES yaf_Owner (OwnerID)"]);
        this.CheckForeignKey("FK_yaf_Entry_yaf_Owner_EditorID", "SET NULL");
    }

    [Test]
    public void The_Name_Of_The_Model_On_Another_Column()
    {
        this.CreateTables([this.Reference("FK_yaf_Entry_yaf_Owner_OwnerID", "Number"), .. this.Table.ForeignKeys.Skip(1)]);

        this.Check(this.CanAlterTables
            ?
            [
                "AlterForeignKey: Foreign key FK_yaf_Entry_yaf_Owner_OwnerID of yaf_Entry is (Number) REFERENCES yaf_Owner (OwnerID) in the database, "
                + "(OwnerID) REFERENCES yaf_Owner (OwnerID) in Entry"
            ]
            :
            [
                "DropForeignKey: Foreign key of yaf_Entry isn't in Entry: (Number) REFERENCES yaf_Owner (OwnerID)",
                "AddForeignKey: Foreign key FK_yaf_Entry_yaf_Owner_OwnerID of yaf_Entry isn't in the database: (OwnerID) REFERENCES yaf_Owner (OwnerID)"
            ]);
    }

    /// <summary>
    /// The key has to be deleted before its column.
    /// </summary>
    [Test]
    public void The_Name_Of_The_Model_On_A_Column_That_Is_Not_In_The_Model()
    {
        var column = this.Table.Columns.Single(other => other.Name == "EditorID") with { Name = "Old" };
        this.CreateTables([this.Reference("FK_yaf_Entry_yaf_Owner_OwnerID", "Old"), .. this.Table.ForeignKeys.Skip(1)], columns: [column]);

        this.Check(
            $"DropForeignKey: Foreign key {this.Name("FK_yaf_Entry_yaf_Owner_OwnerID ")}of yaf_Entry isn't in Entry: (Old) REFERENCES yaf_Owner (OwnerID)",
            $"DropColumn: Column yaf_Entry.Old isn't in Entry: {column.Type} NULL",
            "AddForeignKey: Foreign key FK_yaf_Entry_yaf_Owner_OwnerID of yaf_Entry isn't in the database: (OwnerID) REFERENCES yaf_Owner (OwnerID)");
    }

    /// <summary>
    /// The key on the other column is the one of the model and stays, so its name is not free.
    /// </summary>
    [Test]
    public void The_Name_Of_The_Model_Belongs_To_Another_Equal_Constraint()
    {
        this.CreateTables(
            [this.Reference("FK_yaf_Entry_yaf_Owner_OwnerID", "EditorID", "SET NULL"), this.Table.ForeignKeys[2]],
            [Unique(this.Table.UniqueConstraints[0].Name, "Code")]);
        var suffix = this.Name("_2");

        this.Check(
            $"AddConstraint: Unique constraint {this.Table.UniqueConstraints[0].Name}{suffix} of yaf_Entry isn't in the database: (Name, Number)",
            $"AddForeignKey: Foreign key FK_yaf_Entry_yaf_Owner_OwnerID{suffix} of yaf_Entry isn't in the database: (OwnerID) REFERENCES yaf_Owner (OwnerID)");
    }

    [Test]
    public void Another_Referenced_Table()
    {
        this.CreateTables([new ForeignKeyDefinition("FK_old", ["OwnerID"], this.Table.Name, ["ID"], null), .. this.Table.ForeignKeys.Skip(1)]);

        this.Check(this.CanAlterTables
            ?
            [
                "DropForeignKey: Foreign key FK_old of yaf_Entry isn't in Entry: (OwnerID) REFERENCES yaf_Entry (ID)",
                "AddForeignKey: Foreign key FK_yaf_Entry_yaf_Owner_OwnerID of yaf_Entry isn't in the database: (OwnerID) REFERENCES yaf_Owner (OwnerID)"
            ]
            :
            [
                "AlterForeignKey: Foreign key FK_yaf_Entry_yaf_Owner_OwnerID of yaf_Entry is (OwnerID) REFERENCES yaf_Entry (ID) in the database, "
                + "(OwnerID) REFERENCES yaf_Owner (OwnerID) in Entry"
            ]);
    }

    /// <summary>
    /// A key with several columns can't be the one of a model, also if it has one of its columns.
    /// </summary>
    [Test]
    public void A_Foreign_Key_With_Several_Columns()
    {
        this.CreateTables([.. this.Table.ForeignKeys, new ForeignKeyDefinition("FK_pair", ["Number", "OwnerID"], this.PairTable, ["Second", "First"], null)]);

        this.Check($"DropForeignKey: Foreign key {this.Name("FK_pair ")}of yaf_Entry isn't in Entry: (Number, OwnerID) REFERENCES yaf_Pair (Second, First)");
    }

    [Test]
    public void Unique_Constraints_With_Another_Order_Of_The_Columns()
    {
        this.CreateTables(constraints: [Unique("UC_old", "Number", "Name"), Unique("UC_code", "Code")]);

        this.Check(
            $"DropConstraint: Unique constraint {this.Name("UC_old ")}of yaf_Entry isn't in Entry: (Number, Name)",
            $"AddConstraint: Unique constraint {this.Table.UniqueConstraints[0].Name} of yaf_Entry isn't in the database: (Name, Number)");
    }

    [Test]
    public void The_Name_Of_A_Unique_Constraint_On_Other_Columns()
    {
        var name = this.Table.UniqueConstraints[0].Name;
        this.CreateTables(constraints: [Unique(name, "Name", "OwnerID"), Unique("UC_code", "Code")]);

        this.Check(
            $"DropConstraint: Unique constraint {this.Name(name + " ")}of yaf_Entry isn't in Entry: (Name, OwnerID)",
            $"AddConstraint: Unique constraint {name} of yaf_Entry isn't in the database: (Name, Number)");
    }

    /// <summary>
    /// SQLite makes one constraint of both.
    /// </summary>
    [Test]
    public void A_Second_Equal_Unique_Constraint()
    {
        if (!this.CanAlterTables)
        {
            this.CreateTables(constraints: [Unique("UC_a", "Name", "Number"), .. this.Table.UniqueConstraints]);
            Assert.That(this.Diff(typeof(Entry)), Is.Empty);

            return;
        }

        this.CreateTables();
        this.Db.Execute(this.Database.Dialect.Schema.AddUniqueConstraint(this.Table.Name, Unique("UC_a", "Name", "Number")));

        this.Check("DropConstraint: Unique constraint UC_a of yaf_Entry isn't in Entry: (Name, Number)");
        Assert.That(this.Db.GetConstraints<Entry>().Select(constraint => constraint.Name), Does.Contain(this.Table.UniqueConstraints[0].Name));
    }

    /// <summary>
    /// In MySQL a unique index is a unique constraint. In the other databases both are different things.
    /// </summary>
    [Test]
    public void A_Unique_Index_Instead_Of_The_Constraint()
    {
        this.CreateTables(constraints: [Unique("UC_code", "Code")]);
        this.Db.CreateIndex<Entry>(x => new { x.Name, x.Number }, true, "IX_yaf_Entry");

        if (this.Kind == DatabaseKind.MySql)
        {
            Assert.That(this.Diff(typeof(Entry)), Is.Empty);
            this.Db.CreateIndex<Entry>(x => new { x.Name, x.Number }, true, this.Table.UniqueConstraints[0].Name);
        }

        const string Kept = "IndexNotInModel: Index IX_yaf_Entry of yaf_Entry isn't in Entry: UNIQUE (Name, Number). It's kept, it can be an index of the owner of the database";
        Assert.That(this.Diff(typeof(Entry)), Is.EqualTo(this.Kind == DatabaseKind.MySql
            ? [Kept]
            : new[] { $"AddConstraint: Unique constraint {this.Table.UniqueConstraints[0].Name} of yaf_Entry isn't in the database: (Name, Number)", Kept }));
        this.Apply(this.Db.GetSchemaDiff<Entry>());
    }

    /// <summary>
    /// The primary key has the same columns, it already does what the constraint does. PostgreSQL has only one of both.
    /// </summary>
    [Test]
    public void A_Unique_Constraint_With_The_Columns_Of_The_Primary_Key()
    {
        this.Db.CreateTable<Named>();
        Assert.That(this.Diff(typeof(Named)), Is.Empty);
        this.Db.DropTable<Named>();

        var table = this.Database.Dialect.Schema.DefineTable(typeof(Named));
        this.Create(table with { UniqueConstraints = [Unique("IX_old", "NamedID")] });
        Assert.That(this.Diff(typeof(Named)), Is.Empty);
        this.Db.DropTable<Named>();

        this.Create(table with { UniqueConstraints = [] });
        Assert.That(this.Diff(typeof(Named)), Is.Empty);
    }

    private ObjectName PairTable => this.Database.Dialect.Schema.DefineTable(typeof(Pair)).Name;

    private static KeyDefinition Unique(string name, params string[] columns)
    {
        return new KeyDefinition(name, columns);
    }

    private ForeignKeyDefinition Reference(string name, string column, string? rule = null)
    {
        return new ForeignKeyDefinition(name, [column], this.OwnerTable, ["OwnerID"], rule);
    }

    private ForeignKeyDefinition Parent(string name)
    {
        return this.Table.ForeignKeys[2] with { Name = name };
    }

    /// <summary>
    /// Gets a name for the databases that report the names of constraints.
    /// </summary>
    private string Name(string name, string sqlite = "")
    {
        return this.CanAlterTables ? name : sqlite;
    }

    /// <summary>
    /// Creates the table with other constraints than those of the model.
    /// </summary>
    private void CreateTables(ForeignKeyDefinition[]? keys = null, KeyDefinition[]? constraints = null, ColumnDefinition[]? columns = null)
    {
        this.Db.CreateTable<Owner>();
        this.Db.CreateTable<Pair>();
        this.Create(this.Table with
        {
            Columns = [.. this.Table.Columns, .. columns ?? []],
            ForeignKeys = keys ?? this.Table.ForeignKeys,
            UniqueConstraints = constraints ?? this.Table.UniqueConstraints
        });
    }

    private void Create(TableDefinition table)
    {
        foreach (var statement in this.Database.Dialect.Schema.CreateTableStatements(table))
        {
            this.Db.Execute(statement);
        }
    }

    private List<SchemaChange> Check(params string[] expected)
    {
        var changes = this.Db.GetSchemaDiff<Entry>();
        Assert.That(changes.Select(change => change.ToString()), Is.EqualTo(expected));
        this.Apply(changes);

        return changes;
    }

    /// <summary>
    /// Runs the SQL of the changes. SQLite has none for constraints, there the table is built again. Then all constraints are those of the model.
    /// </summary>
    private void Apply(List<SchemaChange> changes)
    {
        foreach (var change in changes.Where(change => change.Type != SchemaChangeType.IndexNotInModel))
        {
            Assert.That(change.Sql == null, Is.EqualTo(!this.CanAlterTables), change.ToString());

            if (change.Sql != null)
            {
                this.Db.Execute(change.Sql);
            }
        }

        if (!this.CanAlterTables)
        {
            this.Db.RebuildTable<Entry>(true);
        }

        // MySQL keeps the index of a deleted foreign key if another one needs it
        Assert.That(this.Db.GetSchemaDiff<Entry>().Where(change => !IndexTypes.Contains(change.Type)), Is.Empty);
    }

    private void CheckForeignKey(string name, string? rule)
    {
        if (this.CanAlterTables)
        {
            Assert.That(this.Db.GetForeignKeys<Entry>().Select(key => (key.Name, key.OnDelete)), Does.Contain((name, rule)));
        }
    }

    /// <summary>
    /// Two keys to the same table, one to its own table, and constraints with one and with two columns.
    /// </summary>
    [UniqueConstraint(nameof(Name), nameof(Number))]
    [UniqueConstraint(nameof(Code))]
    private class Entry
    {
        [AutoIncrement]
        public int ID { get; set; }

        [References(typeof(Owner))]
        public int OwnerID { get; set; }

        [ForeignKey(typeof(Owner), OnDelete = "SET NULL")]
        public int? EditorID { get; set; }

        [References(typeof(Entry))]
        public int? ParentID { get; set; }

        [Required]
        [StringLength(50)]
        public string Name { get; set; } = string.Empty;

        public int Number { get; set; }

        [Required]
        [StringLength(20)]
        public string Code { get; set; } = string.Empty;
    }

    [UniqueConstraint(nameof(Second), nameof(First))]
    private class Pair
    {
        [AutoIncrement]
        public int ID { get; set; }

        public int First { get; set; }

        public int Second { get; set; }
    }

    [UniqueConstraint(nameof(ID))]
    private class Named
    {
        [AutoIncrement]
        [Alias("NamedID")]
        public int ID { get; set; }

        [StringLength(20)]
        public string? Name { get; set; }
    }
}
