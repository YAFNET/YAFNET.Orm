// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

namespace YAF.Orm.Queries;

/// <summary>
/// A query whose rows are added to those of another one.
/// </summary>
/// <param name="Query">The query.</param>
/// <param name="IsDistinct">True for UNION, false for UNION ALL.</param>
internal sealed record UnionClause(QueryState Query, bool IsDistinct);
