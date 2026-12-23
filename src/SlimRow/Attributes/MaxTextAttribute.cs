// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;

namespace SlimRow.Attributes;

/// <summary>
/// The column has the longest text type of the database.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class MaxTextAttribute : Attribute;
