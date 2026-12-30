// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Linq;

using NUnit.Framework;

using YAF.Orm.Attributes;

namespace YAF.Orm.Tests;

/// <summary>
/// The attribute for an index on several columns.
/// </summary>
[TestFixtureSource(typeof(Drivers), nameof(Drivers.Fixtures))]
public class CompositeIndexTests(TestDriver driver) : SchemaTest(driver)
{
    private const string PlainName = "idx_post_ownerid_postdate";

    private const string UniqueName = "uidx_post_title_ownerid";

    [Test]
    public void A_New_Table_Has_The_Indexes()
    {
        this.CreateTables();

        var indexes = this.Db.GetIndexes<Post>();

        Assert.Multiple(() =>
        {
            // the names in the database, in the order of the attribute
            var plain = indexes.Single(index => index.Name == PlainName);
            Assert.That(plain.Columns, Is.EqualTo(new[] { "OwnerID", "PostDate" }));
            Assert.That(plain.IsUnique, Is.False);

            var unique = indexes.Single(index => index.Name == UniqueName);
            Assert.That(unique.Columns, Is.EqualTo(new[] { "Title", "OwnerID" }));
            Assert.That(unique.IsUnique, Is.True);

            Assert.That(this.Diff(typeof(Owner), typeof(Post)), Is.Empty);
            Assert.That(this.Db.CreateMissingIndexes<Post>(), Is.Empty);
        });

        this.Db.Insert(new Owner { Name = "a" });
        this.Db.Insert(new Post { OwnerID = 1, Title = "a", Posted = SampleData.Start });
        this.Db.Insert(new Post { OwnerID = 1, Title = "b", Posted = SampleData.Start });
        Assert.That(() => this.Db.Insert(new Post { OwnerID = 1, Title = "a", Posted = SampleData.Start }), Throws.InstanceOf<System.Data.Common.DbException>());
    }

    /// <summary>
    /// CreateIndex gives the same name, so an index of a migration is the one of the attribute.
    /// </summary>
    [Test]
    public void An_Index_Of_A_Migration_Is_Recognised()
    {
        this.Db.CreateTable<Owner>();
        this.Db.CreateTable<PostWithoutIndexes>();
        this.Db.CreateIndex<Post>(x => new { x.OwnerID, x.Posted });
        this.Db.CreateIndex<Post>(x => new { x.Title, x.OwnerID }, true);

        Assert.That(this.Diff(typeof(Post)), Is.Empty);
        Assert.That(this.Db.CreateMissingIndexes<Post>(), Is.Empty);
    }

    [Test]
    public void Missing_Indexes_Are_Found_And_Created()
    {
        this.Db.CreateTable<Owner>();
        this.Db.CreateTable<PostWithoutIndexes>();

        Assert.That(this.Diff(typeof(Post)), Is.EqualTo(new[]
        {
            $"CreateIndex: Index {PlainName} of yaf_Post isn't in the database",
            $"CreateIndex: Index {UniqueName} of yaf_Post isn't in the database"
        }));

        // the same columns with another name are replaced, another order of the columns is another index
        this.Db.CreateIndex<Post>(x => new { x.OwnerID, x.Posted }, name: "IX_old");
        this.Db.CreateIndex<Post>(x => new { x.Posted, x.OwnerID }, name: "IX_other");
        Assert.That(this.Db.CreateMissingIndexes<Post>(), Is.EqualTo(new[] { PlainName, UniqueName }));

        var names = this.Db.GetIndexes<Post>().Select(index => index.Name).ToList();
        Assert.That(names, Does.Not.Contain("IX_old"));
        Assert.That(names, Does.Contain("IX_other"));
        Assert.That(this.Diff(typeof(Post)), Has.Length.EqualTo(1).And.All.StartsWith("IndexNotInModel: Index IX_other"));
    }

    [Test]
    public void The_Sql_Of_The_Differences_Creates_And_Changes_The_Indexes()
    {
        this.Db.CreateTable<Owner>();
        this.Db.CreateTable<PostWithoutIndexes>();
        this.Db.CreateIndex<Post>(x => new { x.Posted, x.OwnerID }, name: PlainName);

        var changes = this.Db.GetSchemaDiff<Post>();
        Assert.That(changes.Select(change => change.ToString()), Is.EqualTo(new[]
        {
            $"AlterIndex: Index {PlainName} of yaf_Post is (PostDate, OwnerID) in the database, (OwnerID, PostDate) in Post",
            $"CreateIndex: Index {UniqueName} of yaf_Post isn't in the database"
        }));

        foreach (var change in changes)
        {
            this.Db.Execute(change.Sql!);
        }

        Assert.That(this.Diff(typeof(Post)), Is.Empty);
    }

    [Test]
    public void A_Table_That_Is_Built_Again_Keeps_The_Indexes()
    {
        if (this.Kind != DatabaseKind.Sqlite)
        {
            return;
        }

        this.CreateTables();
        this.Db.RebuildTable<Post>();

        Assert.That(this.Diff(typeof(Post)), Is.Empty);
    }

    private void CreateTables()
    {
        this.Db.CreateTable<Owner>();
        this.Db.CreateTable<Post>();
    }

    [CompositeIndex(nameof(OwnerID), nameof(Posted))]
    [CompositeIndex(nameof(Title), nameof(OwnerID), Unique = true)]
    private class Post
    {
        [AutoIncrement]
        [Alias("PostID")]
        public int ID { get; set; }

        // MySQL needs an index for the foreign key, the one with both columns is enough
        [References(typeof(Owner))]
        public int OwnerID { get; set; }

        [Required]
        [StringLength(50)]
        public string Title { get; set; } = string.Empty;

        [Alias("PostDate")]
        public DateTime Posted { get; set; }
    }

    [Alias("Post")]
    private class PostWithoutIndexes
    {
        [AutoIncrement]
        [Alias("PostID")]
        public int ID { get; set; }

        [References(typeof(Owner))]
        public int OwnerID { get; set; }

        [Required]
        [StringLength(50)]
        public string Title { get; set; } = string.Empty;

        [Alias("PostDate")]
        public DateTime Posted { get; set; }
    }
}
