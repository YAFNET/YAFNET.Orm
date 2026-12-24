// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System.Collections.Generic;

namespace YAF.Orm.Migrations;

/// <summary>
/// The result of <see cref="Migrator.Run"/>.
/// </summary>
/// <param name="Completed">The names of the migrations that were run now.</param>
/// <param name="Skipped">The names of the migrations that were run before.</param>
/// <param name="Error">The error of the migration that failed, or null. The migrations after it were not run.</param>
public sealed record MigrationResult(IReadOnlyList<string> Completed, IReadOnlyList<string> Skipped, MigrationException? Error)
{
    /// <summary>
    /// Gets a value indicating whether all migrations are done.
    /// </summary>
    public bool IsSuccess => this.Error == null;
}
