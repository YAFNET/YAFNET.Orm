// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System.Collections.Generic;

namespace YAF.Orm.Schemas;

/// <summary>
/// An index as the model wants it.
/// </summary>
/// <param name="Name">The name.</param>
/// <param name="Columns">The names of the columns.</param>
/// <param name="IsUnique">True for a unique index.</param>
public sealed record IndexDefinition(string Name, IReadOnlyList<string> Columns, bool IsUnique);
