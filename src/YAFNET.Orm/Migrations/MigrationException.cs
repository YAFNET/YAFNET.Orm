// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;

namespace YAF.Orm.Migrations;

/// <summary>
/// The error of a migration. The inner exception is the reason.
/// </summary>
/// <param name="migration">The name of the migration.</param>
/// <param name="reason">The error.</param>
public sealed class MigrationException(string migration, Exception reason)
    : Exception($"The migration {migration} failed: {Guard.NotNull(reason, nameof(reason)).Message}", reason)
{
    /// <summary>
    /// Gets the name of the migration.
    /// </summary>
    public string Migration { get; } = migration;
}
