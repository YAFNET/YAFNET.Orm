// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using YAF.Orm.Text;

namespace YAF.Orm.Queries;

/// <summary>
/// A join. A join that was written as text has no table.
/// </summary>
/// <param name="Keyword">The kind of the join, empty for a text.</param>
/// <param name="Source">The joined table, or null for a text.</param>
/// <param name="Sql">The condition, or the whole join if it is a text. A CROSS JOIN has none.</param>
internal sealed record JoinClause(string Keyword, TableSource? Source, SqlFragment? Sql);
