// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

namespace YAF.Orm.Queries;

/// <summary>
/// An expression of ORDER BY.
/// </summary>
/// <param name="Sql">The expression.</param>
/// <param name="IsDescending">True for DESC.</param>
/// <param name="IsText">True if it was written as text.</param>
/// <param name="IsDate">True for a date.</param>
internal sealed record OrderItem(SqlFragment Sql, bool IsDescending, bool IsText = false, bool IsDate = false);
