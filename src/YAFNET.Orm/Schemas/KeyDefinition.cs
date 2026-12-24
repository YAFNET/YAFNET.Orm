// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System.Collections.Generic;

namespace YAF.Orm.Schemas;

/// <summary>
/// A primary key or a unique constraint as the model wants it.
/// </summary>
/// <param name="Name">The name. The database gives another one to a primary key with one column.</param>
/// <param name="Columns">The names of the columns.</param>
public sealed record KeyDefinition(string Name, IReadOnlyList<string> Columns);
