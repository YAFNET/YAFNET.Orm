// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;

namespace YAF.Orm;

/// <summary>
/// A parameter of a SQL text.
/// </summary>
/// <param name="Name">The name with the leading @.</param>
/// <param name="Value">The value as the driver gets it, or null for NULL.</param>
/// <param name="Type">The .NET type of the value before it was converted for the database, without nullable. It is needed for NULL.</param>
public sealed record SqlParameterValue(string Name, object? Value, Type Type);
