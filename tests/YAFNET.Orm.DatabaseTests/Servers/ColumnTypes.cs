// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

namespace YAF.Orm.Tests;

/// <summary>
/// The types of the columns, see the files in Schemas. The names of the texts end with the bracket for the length.
/// </summary>
internal sealed record ColumnTypes(string Identity, string Boolean, string Date, string Guid, string Text, string LongText, string Bytes, string Double);
