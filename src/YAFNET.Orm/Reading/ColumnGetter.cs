// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Linq.Expressions;

using YAF.Orm.Text;

namespace YAF.Orm.Reading;

/// <summary>
/// Reads a column with the method of <see cref="DbDataReader"/> for its type, so that numbers are not boxed.
/// </summary>
internal static class ColumnGetter
{
    private static readonly Dictionary<Type, string> Methods = new()
    {
        [typeof(bool)] = nameof(DbDataReader.GetBoolean),
        [typeof(byte)] = nameof(DbDataReader.GetByte),
        [typeof(short)] = nameof(DbDataReader.GetInt16),
        [typeof(int)] = nameof(DbDataReader.GetInt32),
        [typeof(long)] = nameof(DbDataReader.GetInt64),
        [typeof(float)] = nameof(DbDataReader.GetFloat),
        [typeof(double)] = nameof(DbDataReader.GetDouble),
        [typeof(decimal)] = nameof(DbDataReader.GetDecimal),
        [typeof(string)] = nameof(DbDataReader.GetString),
        [typeof(Guid)] = nameof(DbDataReader.GetGuid),
        [typeof(DateTime)] = nameof(DbDataReader.GetDateTime)
    };

    public static Expression Read(Expression reader, Expression ordinal, Type fieldType)
    {
        if (fieldType == typeof(object))
        {
            return Expression.Call(reader, nameof(DbDataReader.GetValue), null, ordinal);
        }

        var value = Methods.TryGetValue(fieldType, out var method)
            ? Expression.Call(reader, method, null, ordinal)
            : Expression.Call(reader, nameof(DbDataReader.GetFieldValue), [fieldType], ordinal);

        return fieldType == typeof(DateTime)
            ? Expression.Call(typeof(ValueNormalizer), nameof(ValueNormalizer.ToUtc), null, value)
            : value;
    }
}
