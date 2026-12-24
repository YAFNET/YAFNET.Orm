// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Linq;

namespace YAF.Orm.Schemas;

/// <summary>
/// Finds the foreign keys and unique constraints of a model in the database by what they do. Older databases have the same ones with other names.
/// Each constraint of the database belongs to one of the model at most.
/// </summary>
internal sealed class ConstraintMatch
{
    private readonly SchemaDialect dialect;

    private readonly TableDefinition table;

    private readonly TableInfo current;

    public ConstraintMatch(SchemaDialect dialect, TableDefinition table, TableInfo current)
    {
        this.dialect = dialect;
        this.table = table;
        this.current = current;

        this.ForeignKeys = Find(
            table.ForeignKeys,
            current.ForeignKeys,
            (key, known) => this.IsSame(key, known) && this.HasName(known.Name, key.Name),
            (key, known) => this.IsSame(key, known) && HasSameRules(key, known),
            this.IsSame,
            this.IsChanged);

        // a primary key that stays does the same as a unique constraint; PostgreSQL makes one constraint of both if they are created together
        this.UniqueConstraints = Find(
            table.UniqueConstraints,
            [.. current.Constraints.Where(this.IsOnlyConstraint), .. current.Constraints.Where(this.IsAlsoIndex), .. current.Constraints.Where(this.IsPrimaryKeyOfModel)],
            (constraint, known) => this.IsSame(constraint, known) && known.Kind == ConstraintKind.Unique && this.HasName(known.Name, constraint.Name),
            (constraint, known) => this.IsSame(constraint, known) && known.Kind == ConstraintKind.Unique,
            this.IsSame);
    }

    /// <summary>
    /// Gets the foreign key of the database for each one of the model, or null. It can have other rules, or other columns if only the name is the
    /// same.
    /// </summary>
    public IReadOnlyList<ForeignKeyInfo?> ForeignKeys { get; }

    /// <summary>
    /// Gets the unique constraint of the database for each one of the model, or null.
    /// </summary>
    public IReadOnlyList<ConstraintInfo?> UniqueConstraints { get; }

    /// <summary>
    /// Gets the foreign keys that are only in the database.
    /// </summary>
    public IEnumerable<ForeignKeyInfo> OtherForeignKeys => this.current.ForeignKeys.Where(known => !this.ForeignKeys.Contains(known));

    /// <summary>
    /// Gets the unique constraints that are only in the database.
    /// </summary>
    public IEnumerable<ConstraintInfo> OtherUniqueConstraints =>
        this.current.Constraints.Where(known => this.IsOnlyConstraint(known) && !this.UniqueConstraints.Contains(known));

    public static bool HasSameRules(ForeignKeyDefinition key, ForeignKeyInfo known)
    {
        return key.OnDelete == known.OnDelete && known.OnUpdate == null;
    }

    /// <summary>
    /// Checks if a foreign key has the same columns and references the same ones. The order of the pairs has no meaning.
    /// </summary>
    public bool IsSame(ForeignKeyDefinition key, ForeignKeyInfo known)
    {
        return key.Columns.Count == known.Columns.Count
               && Enumerable.Range(0, key.Columns.Count).All(i => Enumerable.Range(0, known.Columns.Count).Any(j =>
                   this.dialect.NameComparer.Equals(key.Columns[i], known.Columns[j])
                   && this.dialect.NameComparer.Equals(key.ReferencedColumns[i], known.ReferencedColumns[j])))
               && this.dialect.NameComparer.Equals(key.ReferencedTable.Name, known.ReferencedTable.Name)
               && (string.IsNullOrEmpty(key.ReferencedTable.Schema)
                   || known.ReferencedTable.Schema == null
                   || this.dialect.NameComparer.Equals(key.ReferencedTable.Schema, known.ReferencedTable.Schema));
    }

    /// <summary>
    /// Checks if an index of MySQL is a unique constraint of the model. It is the same there, only the name tells the difference.
    /// </summary>
    public bool IsUniqueConstraint(IndexInfo index)
    {
        return index.IsUnique && this.UniqueConstraints.Any(known => known?.Name != null && this.dialect.NameComparer.Equals(known.Name, index.Name));
    }

    /// <summary>
    /// Finds the partner of each constraint. The first rule comes first for all of them, then the next one for those that are left.
    /// </summary>
    private static TKnown?[] Find<TWanted, TKnown>(IReadOnlyList<TWanted> wanted, IEnumerable<TKnown> known, params Func<TWanted, TKnown, bool>[] rules)
        where TKnown : class
    {
        var pairs = new TKnown?[wanted.Count];
        var rest = known.ToList();

        foreach (var rule in rules)
        {
            for (var i = 0; i < pairs.Length; i++)
            {
                if (pairs[i] == null && rest.Find(other => rule(wanted[i], other)) is { } found)
                {
                    pairs[i] = found;
                    rest.Remove(found);
                }
            }
        }

        return pairs;
    }

    private bool IsPrimaryKeyOfModel(ConstraintInfo constraint)
    {
        return constraint.Kind == ConstraintKind.PrimaryKey && this.IsSame(this.table.PrimaryKey, constraint);
    }

    private bool IsSame(KeyDefinition constraint, ConstraintInfo known)
    {
        return constraint.Columns.SequenceEqual(known.Columns, this.dialect.NameComparer);
    }

    /// <summary>
    /// Checks if a foreign key has only the name of the one in the model; SQLite does not report it, there it is the column. One with a column that is
    /// not in the model is not changed, it has to be deleted before the column.
    /// </summary>
    private bool IsChanged(ForeignKeyDefinition key, ForeignKeyInfo known)
    {
        return known.Name == null
            ? key.Columns.SequenceEqual(known.Columns, this.dialect.NameComparer)
            : this.HasName(known.Name, key.Name)
              && known.Columns.All(column => this.table.Columns.Any(other => this.dialect.NameComparer.Equals(other.Name, column)));
    }

    private bool HasName(string? known, string name)
    {
        return this.dialect.NameComparer.Equals(known, name);
    }

    private IndexInfo? FindIndex(ConstraintInfo constraint)
    {
        return constraint.Kind != ConstraintKind.Unique
            ? null
            : this.current.Indexes.FirstOrDefault(index => !index.IsConstraint && this.dialect.NameComparer.Equals(index.Name, constraint.Name));
    }

    private bool IsOnlyConstraint(ConstraintInfo constraint)
    {
        return constraint.Kind == ConstraintKind.Unique && this.FindIndex(constraint) == null;
    }

    /// <summary>
    /// Checks if a unique constraint is reported as an index, too. MySQL does this for each unique index. One that the model has as an index is none.
    /// </summary>
    private bool IsAlsoIndex(ConstraintInfo constraint)
    {
        return this.FindIndex(constraint) is { IsPlain: true } index
               && !this.table.Indexes.Any(other => this.dialect.NameComparer.Equals(other.Name, index.Name));
    }
}
