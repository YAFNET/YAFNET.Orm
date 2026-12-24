// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

namespace YAF.Orm;

/// <summary>
/// The way a <see cref="System.DateTime"/> is stored and read.
/// </summary>
public enum DateStyle
{
    /// <summary>
    /// Dates are stored in UTC: a local one is converted, one without a kind is taken as UTC. A date that is read has the kind UTC.
    /// </summary>
    Utc,

    /// <summary>
    /// Dates are stored as they are, whatever their kind is. A date that is read has no kind. This is for databases with local dates.
    /// </summary>
    AsGiven
}
