// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Linq;
using System.Threading.Tasks;

using NUnit.Framework;

using YAF.Orm.Attributes;
using YAF.Orm.Models;

namespace YAF.Orm.Tests;

[TestFixture]
public class ModelTests
{
    [Test]
    public void Columns_Are_The_Properties_With_Getter_And_Setter()
    {
        var model = EntityModel.For<User>();

        Assert.That(
            model.Columns.Select(column => column.Name),
            Is.EqualTo(new[]
            {
                "UserID", "BoardID", "Name", "Email", "Flags", "IsActive", "IsDirty", "Joined", "LastVisit", "ProviderKey", "RankID", "Points", "Rights", "Level"
            }));
    }

    [Test]
    public void The_Required_Attribute_Of_Net_Is_Not_Null()
    {
        var name = EntityModel.For<ValidatedItem>().FindColumn("Name")!;

        Assert.That((name.IsRequired, name.IsNullable), Is.EqualTo((true, false)));
    }

    [Test]
    public void Attributes_Are_In_The_Model()
    {
        var model = EntityModel.For<User>();
        var name = model.FindColumn("Name")!;

        Assert.Multiple(() =>
        {
            Assert.That(model.FindColumn("ID")!.IsAutoIncrement, Is.True);
            Assert.That(model.FindColumn("ID")!.IsNullable, Is.False);
            Assert.That(model.AutoIncrement!.Name, Is.EqualTo("UserID"));
            Assert.That(model.PrimaryKey.Single().Name, Is.EqualTo("UserID"));
            Assert.That(name.MaxLength, Is.EqualTo(255));
            Assert.That(name.IsNullable, Is.False);
            Assert.That(model.FindColumn("Email")!.IsNullable, Is.True);
            Assert.That(model.FindColumn("RankID")!.IsNullable, Is.True);
            Assert.That(model.FindColumn("RankID")!.ValueType, Is.EqualTo(typeof(int)));
            Assert.That(model.FindColumn("Joined")!.IsNullable, Is.False);
            Assert.That(model.FindColumn("Flags")!.DefaultValue, Is.EqualTo(0));
            Assert.That(model.FindColumn("IsActive")!.DefaultValue, Is.True);
            Assert.That(name.HasDefault, Is.False);
            Assert.That(model.FindColumn("Display"), Is.Null);
            Assert.That(EntityModel.For<Message>().FindColumn("Text")!.IsMaxText, Is.True);
            Assert.That(EntityModel.For<Topic>().FindColumn("ForumID")!.ReferencedType, Is.EqualTo(typeof(Forum)));
            Assert.That(EntityModel.For<Topic>().References.Single().Name, Is.EqualTo("Forum"));
        });
    }

    [Test]
    public void Composite_Key_Keeps_The_Index_Of_Its_First_Property()
    {
        var model = EntityModel.For<UserForum>();

        Assert.Multiple(() =>
        {
            Assert.That(model.PrimaryKey.Select(column => column.Name), Is.EqualTo(new[] { "UserID", "ForumID" }));
            Assert.That(model.FindColumn("UserID")!.Index!.IsUnique, Is.False);
            Assert.That(model.FindColumn("ForumID")!.Index!.IsUnique, Is.True);
            Assert.That(model.UniqueConstraints.Single().Select(column => column.Name), Is.EqualTo(new[] { "ForumID", "AccessMaskID" }));
        });
    }

    [Test]
    public void Base_Columns_Come_First_And_An_Override_Is_One_Column()
    {
        var model = EntityModel.For<DerivedModel>();

        Assert.Multiple(() =>
        {
            Assert.That(model.Columns.Select(column => column.Name), Is.EqualTo(new[] { "Id", "UserName", "Other", "Extra" }));
            Assert.That(model.FindColumn("UserName")!.MaxLength, Is.EqualTo(50));
            Assert.That(model.PrimaryKey.Single().Name, Is.EqualTo("Id"));
            Assert.That(model.Name, Is.EqualTo("DerivedModel"));
            Assert.That(model.ToString(), Is.EqualTo("DerivedModel"));
            Assert.That(model.TableName, Is.EqualTo("Derived"));
            Assert.That(EntityModel.For<BaseModel<string>>().Name, Is.EqualTo("BaseModel"));
            Assert.That(model.FindColumn("Other")!.GetValue(new DerivedModel()), Is.EqualTo(5));
        });
    }

    [Test]
    [SetCulture("tr-TR")]
    public void Property_Named_Id_Is_The_Key_In_Every_Culture()
    {
        Assert.That(EntityModel.For<LowerCaseKey>().PrimaryKey.Single().Name, Is.EqualTo("id"));
    }

    [Test]
    public void An_Index_Knows_Its_Column()
    {
        var model = EntityModel.For<WithIndexes>();
        var plain = model.FindColumn("Plain")!;
        var special = model.FindColumn("Special")!;

        Assert.Multiple(() =>
        {
            Assert.That(plain.Index!.Column, Is.SameAs(plain));
            Assert.That((plain.Index.IsUnique, plain.Index.IsNonClustered), Is.EqualTo((false, false)));
            Assert.That(special.Index!.Column, Is.SameAs(special));
            Assert.That((special.Index.IsUnique, special.Index.IsNonClustered), Is.EqualTo((true, true)));
        });
    }

    [Test]
    public void Indexes_On_Several_Columns()
    {
        var indexes = EntityModel.For<WithCompositeIndexes>().CompositeIndexes;

        Assert.Multiple(() =>
        {
            Assert.That(
                indexes.Select(index => (string.Join(",", index.Columns.Select(column => column.Name)), index.IsUnique)),
                Is.EquivalentTo(new[] { ("Second,First", false), ("First,Third", true) }));
            Assert.That(EntityModel.For<WithIndexes>().CompositeIndexes, Is.Empty);
            Assert.That(() => EntityModel.For<IndexOnMissing>(), Throws.InvalidOperationException.With.Message.Contains("CompositeIndexAttribute").And.Message.Contains("Missing"));
            Assert.That(() => EntityModel.For<IndexOnOne>(), Throws.InvalidOperationException.With.Message.Contains("two different properties"));
            Assert.That(() => EntityModel.For<IndexOnTheSame>(), Throws.InvalidOperationException.With.Message.Contains("two different properties"));
        });
    }

    [Test]
    public void Defaults_Have_The_Type_Of_The_Column()
    {
        var model = EntityModel.For<Defaults>();

        Assert.Multiple(() =>
        {
            Assert.That(model.FindColumn("On")!.DefaultValue, Is.True);
            Assert.That(model.FindColumn("Rights")!.DefaultValue, Is.EqualTo(UserFlags.Approved));
            Assert.That(model.FindColumn("Off")!.DefaultValue, Is.False);
            Assert.That(model.FindColumn("Empty")!.DefaultValue, Is.EqualTo(string.Empty));
            Assert.That(model.FindColumn("Nothing")!.HasDefault, Is.True);
            Assert.That(model.FindColumn("Nothing")!.DefaultValue, Is.Null);
            Assert.That(model.FindColumn("Small")!.DefaultValue, Is.EqualTo((short)3));
        });
    }

    [Test]
    public void Wrong_Models_Say_What_Is_Wrong()
    {
        Assert.Multiple(() =>
        {
            Assert.That(() => EntityModel.For<WithoutColumns>(), Throws.InvalidOperationException.With.Message.Contains("no property that can be a column"));
            Assert.That(() => EntityModel.For<WrongKey>(), Throws.InvalidOperationException.With.Message.Contains("Missing"));
            Assert.That(() => EntityModel.For<WrongType>(), Throws.InvalidOperationException.With.Message.Contains("WrongType.Value"));
            Assert.That(() => EntityModel.For<WrongDefault>(), Throws.InvalidOperationException.With.Message.Contains("abc"));
        });
    }

    [Test]
    public void Model_Is_Built_Once_For_All_Threads()
    {
        var models = new EntityModel[200];
        Parallel.For(0, models.Length, i => models[i] = EntityModel.For<UsedByThreads>());

        Assert.That(models.Distinct().Count(), Is.EqualTo(1));
    }

    [Test]
    public void Index_Names_Are_Lower_Case_In_Every_Culture()
    {
        var naming = new NamingStrategy();
        Assert.That(naming.GetIndexName("Topic", "Flags", false), Is.EqualTo("idx_topic_flags"));

        using (new CultureScope("tr-TR"))
        {
            Assert.That(naming.GetIndexName("UserIP", "ID", true), Is.EqualTo("uidx_userip_id"));
        }
    }

    [Test]
    public void Names_Are_Asked_For_Each_Time()
    {
        var naming = new TestNaming(null);
        var dialect = new Sqlite.SqliteDialect(new DialectOptions { Naming = naming });
        var query = dialect.From<Forum>().Where(x => x.ID == 1).Select(x => x.Name);
        naming.Prefix = "other_";

        Assert.Multiple(() =>
        {
            Assert.That(query.ToSql().Text, Is.EqualTo("SELECT \"other_Forum\".\"Name\" FROM \"other_Forum\" WHERE \"other_Forum\".\"ForumID\" = @p0"));
            Assert.That(dialect.QuoteTable<UserRole>(), Is.EqualTo("\"UserRole\""));
        });
    }

    [Test]
    public void Accessors_Of_The_Properties()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Names(typeof(WithAccessors)), Is.EqualTo(new[] { "Id" }), "both accessors have to be public");
            Assert.That(Names(typeof(WithOverrides)), Is.EqualTo(new[] { "Id", "Both", "OnlySetter", "Hidden" }));
            Assert.That(EntityModel.For(typeof(WithOverrides)).FindColumn("OnlySetter")!.GetValue(new WithOverrides { OnlySetter = 5 }), Is.EqualTo(6));
            Assert.That(Names(typeof(IHaveId)), Is.EqualTo(new[] { "ID" }));
        });

        static string[] Names(Type type)
        {
            return [.. EntityModel.For(type).Columns.Select(column => column.Name)];
        }
    }

    public class WithAccessors
    {
        public int Id { get; set; }

        public int NoGetter { private get; set; }

        public int NoSetter { get; private set; }

        public int Sum()
        {
            return this.NoGetter + this.NoSetter;
        }
    }

    public abstract class BaseOfOverrides
    {
        public int Id { get; set; }

        public virtual int Both { get; set; }

        public virtual int OnlySetter { get; set; }

        public abstract int OnlyGetter { get; }

        public int Hidden { get; set; }
    }

    public class WithOverrides : BaseOfOverrides
    {
        public override int Both { get; set; }

        public override int OnlySetter
        {
            set => base.OnlySetter = value + 1;
        }

        public override int OnlyGetter => 5;

        public new long Hidden { get; set; }
    }

    public class BaseModel<TKey>
    {
        public virtual TKey? Id { get; set; }

        public virtual string? UserName { get; set; }

        public virtual int Other { get; set; }
    }

    [Alias("Derived")]
    public class DerivedModel : BaseModel<string>
    {
        public string? Extra { get; set; }

        [StringLength(50)]
        public override string? UserName { get; set; }

        public override int Other => 5;
    }

    public class LowerCaseKey
    {
        public string? Name { get; set; }

        public int id { get; set; }
    }

    public class Defaults
    {
        [Default(typeof(bool), "0")]
        public bool Off { get; set; }

        [Default(typeof(bool), "true")]
        public bool On { get; set; }

        [Default("Approved")]
        public UserFlags Rights { get; set; }

        [Default("")]
        public string? Empty { get; set; }

        [Default(null)]
        public string? Nothing { get; set; }

        [Default(3)]
        public short Small { get; set; }
    }

    public class ValidatedItem
    {
        public int Id { get; set; }

        [System.ComponentModel.DataAnnotations.Required]
        public string Name { get; set; } = string.Empty;
    }

    public class WithIndexes
    {
        public int Id { get; set; }

        [Index]
        public int Plain { get; set; }

        [Index(Unique = true, NonClustered = true)]
        public int Special { get; set; }
    }

    public class WithoutColumns
    {
        public int Number => 5;
    }

    [CompositePrimaryKey("Missing")]
    public class WrongKey
    {
        public int A { get; set; }
    }

    public class WrongType
    {
        public Version? Value { get; set; }
    }

    public class WrongDefault
    {
        [Default("abc")]
        public int Value { get; set; }
    }

    public class UsedByThreads
    {
        public int Id { get; set; }
    }

    /// <summary>
    /// The columns of a class are only written once, but a naming strategy can change its answer.
    /// </summary>
    [Test]
    public void The_Names_Of_The_Columns_Can_Change()
    {
        var naming = new ChangingNaming();
        var dialect = new YAF.Orm.Sqlite.SqliteDialect(new DialectOptions { Naming = naming });
        Assert.That(dialect.From<UsedByThreads>().ToSql().Text, Does.Contain("\"Id\""));

        naming.Suffix = "2";

        Assert.That(dialect.From<UsedByThreads>().ToSql().Text, Does.Contain("\"Id2\"").And.Not.Contain("\"Id\""));
    }

    private class ChangingNaming : NamingStrategy
    {
        public string Suffix { get; set; } = string.Empty;

        public override string GetColumnName(string name)
        {
            return name + this.Suffix;
        }
    }

    [CompositeIndex(nameof(Second), nameof(First))]
    [CompositeIndex(nameof(First), nameof(Third), Unique = true)]
    private class WithCompositeIndexes
    {
        public int First { get; set; }

        public int Second { get; set; }

        public int Third { get; set; }
    }

    [CompositeIndex(nameof(ID), "Missing")]
    private class IndexOnMissing
    {
        public int ID { get; set; }
    }

    [CompositeIndex(nameof(ID))]
    private class IndexOnOne
    {
        public int ID { get; set; }
    }

    [CompositeIndex(nameof(ID), nameof(ID))]
    private class IndexOnTheSame
    {
        public int ID { get; set; }
    }
}
