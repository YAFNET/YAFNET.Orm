// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

namespace SlimRow.Text;

/// <summary>
/// The columns of an entity in a SELECT.
/// </summary>
/// <param name="Qualifier">The name of the table, not quoted.</param>
/// <param name="Sql">The SQL of all columns.</param>
/// <param name="Names">The names of the columns in the result.</param>
internal sealed record ColumnList(string Qualifier, string Sql, string[] Names);
