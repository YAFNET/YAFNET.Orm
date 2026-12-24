// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;

namespace YAF.Orm.Attributes;

/// <summary>
/// The enum is stored with its name. Without the attribute an enum is stored as its number.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class EnumAsTextAttribute : Attribute;
