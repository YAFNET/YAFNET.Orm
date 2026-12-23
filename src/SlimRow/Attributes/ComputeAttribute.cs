// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;

namespace SlimRow.Attributes;

/// <summary>
/// The column is computed by the database. It is read, but never written.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class ComputeAttribute : Attribute;
