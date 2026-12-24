// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

namespace YAF.Orm;

/// <summary>
/// The operators for bits with two operands.
/// </summary>
public enum BitwiseOperator
{
    /// <summary>
    /// Bits that are in both numbers.
    /// </summary>
    And,

    /// <summary>
    /// Bits that are in at least one number.
    /// </summary>
    Or,

    /// <summary>
    /// Bits that are in exactly one number.
    /// </summary>
    Xor
}
