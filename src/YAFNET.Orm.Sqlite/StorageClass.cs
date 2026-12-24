// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

namespace YAF.Orm.Sqlite;

/// <summary>
/// The type of a value in the file. It belongs to the value and not to the column, each row can have another one.
/// </summary>
internal enum StorageClass
{
    Integer = 1,

    Real = 2,

    Text = 3,

    Blob = 4,

    Null = 5
}
