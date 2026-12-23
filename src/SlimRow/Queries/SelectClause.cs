// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System.Collections.Generic;

using SlimRow.Expressions;

namespace SlimRow.Queries;

/// <summary>
/// The selected columns.
/// </summary>
/// <param name="Items">The columns, or a single item with the whole text.</param>
/// <param name="IsText">True if the columns were written as text. Their number is not known.</param>
/// <param name="HasAggregate">True if there is an aggregate, or a text that could contain one.</param>
internal sealed record SelectClause(IReadOnlyList<SelectItem> Items, bool IsText, bool HasAggregate);
