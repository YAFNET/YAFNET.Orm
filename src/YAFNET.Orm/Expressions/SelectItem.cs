// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

namespace YAF.Orm.Expressions;

/// <summary>
/// A column of a result.
/// </summary>
/// <param name="Sql">The SQL of the value.</param>
/// <param name="Name">The name from the projection, or null.</param>
internal sealed record SelectItem(SqlFragment Sql, string? Name);
