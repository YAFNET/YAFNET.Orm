// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace YAF.Orm.Schemas;

/// <content>
/// The rule for long names. PostgreSQL cuts off a name that is too long without an error, two names could be the same then.
/// </content>
public abstract partial class SchemaDialect
{
    /// <summary>
    /// The first eight digits of the hash and the character in front of them.
    /// </summary>
    private const int HashLength = 9;

    /// <summary>
    /// Shortens the name of a constraint or an index if it is too long: it gets the start of the name and a hash of the whole name. The
    /// application can still use the whole name.
    /// </summary>
    internal string LimitName(string name)
    {
        if (this.MeasureName(name) <= this.MaxNameLength)
        {
            return name;
        }

        var length = name.Length;

        while (this.MeasureName(name.Substring(0, length)) > this.MaxNameLength - HashLength || char.IsHighSurrogate(name[length - 1]))
        {
            length--;
        }

        using var algorithm = SHA256.Create();
        var hash = algorithm.ComputeHash(Encoding.UTF8.GetBytes(name));
        var result = new StringBuilder(name, 0, length, length + HashLength).Append('_');

        for (var i = 0; i < (HashLength - 1) / 2; i++)
        {
            result.Append(hash[i].ToString("x2", CultureInfo.InvariantCulture));
        }

        return result.ToString();
    }

    /// <summary>
    /// Checks the name of a table, view or column. The application decides about it, so it is not changed.
    /// </summary>
    internal string CheckName(string name)
    {
        if (name.Length == 0)
        {
            throw new ArgumentException("The name of a table or column is empty.");
        }

        return this.MeasureName(name) <= this.MaxNameLength
            ? name
            : throw new ArgumentException(
                $"The name '{name}' is too long, {this.Dialect.ServerName} allows {this.MaxNameLength.ToString(CultureInfo.InvariantCulture)}.");
    }
}
