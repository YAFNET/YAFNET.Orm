// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

namespace SlimRow;

/// <summary>
/// The parts of a SELECT that limit the rows.
/// </summary>
/// <param name="AfterSelect">The part behind SELECT or SELECT DISTINCT, or null.</param>
/// <param name="AtEnd">The part behind ORDER BY, or null.</param>
/// <param name="NeedsOrder">True if the part at the end is only valid with an ORDER BY.</param>
public sealed record PagingClauses(SqlFragment? AfterSelect, SqlFragment? AtEnd, bool NeedsOrder = false);
