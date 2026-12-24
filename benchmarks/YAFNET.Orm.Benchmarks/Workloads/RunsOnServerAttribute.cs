// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;

namespace YAF.Orm.Benchmarks;

/// <summary>
/// Marks a workload that is also measured with SQL Server. It must not write.
/// </summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class RunsOnServerAttribute : Attribute;
