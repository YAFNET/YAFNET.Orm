// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

namespace SlimRow.Schemas;

/// <summary>
/// The types of differences between a model and the database.
/// </summary>
public enum SchemaChangeType
{
    /// <summary>
    /// The table is not in the database.
    /// </summary>
    CreateTable,

    /// <summary>
    /// The column is not in the database.
    /// </summary>
    AddColumn,

    /// <summary>
    /// The type, the collation, NULL or the generated value of the column is different.
    /// </summary>
    AlterColumn,

    /// <summary>
    /// The column is not in the model.
    /// </summary>
    DropColumn,

    /// <summary>
    /// The default is different.
    /// </summary>
    AlterDefault,

    /// <summary>
    /// The table has no primary key.
    /// </summary>
    AddPrimaryKey,

    /// <summary>
    /// The primary key has other columns.
    /// </summary>
    AlterPrimaryKey,

    /// <summary>
    /// The unique constraint is not in the database.
    /// </summary>
    AddConstraint,

    /// <summary>
    /// The unique constraint is not in the model.
    /// </summary>
    DropConstraint,

    /// <summary>
    /// The foreign key is not in the database.
    /// </summary>
    AddForeignKey,

    /// <summary>
    /// The foreign key has other columns or another rule.
    /// </summary>
    AlterForeignKey,

    /// <summary>
    /// The foreign key is not in the model.
    /// </summary>
    DropForeignKey,

    /// <summary>
    /// The index is not in the database.
    /// </summary>
    CreateIndex,

    /// <summary>
    /// The index has other columns, or only one of both is unique.
    /// </summary>
    AlterIndex,

    /// <summary>
    /// The index is not in the model, and it has a column that is not in the model.
    /// </summary>
    DropIndex,

    /// <summary>
    /// The index is not in the model. It can belong to the owner of the database, so there is nothing to change.
    /// </summary>
    IndexNotInModel
}
