// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Data;
using System.Data.SqlTypes;

namespace YAF.Orm.SqlServer;

/// <summary>
/// The types of the parameters. They do not depend on the value, except for decimals, and for texts and bytes that need a type without a limit.
/// </summary>
internal static class SqlServerParameter
{
    private const int MaxTextLength = 4000;

    private const int MaxBytesLength = 8000;

    /// <summary>
    /// The numbers of digits for a decimal. Each one can have a plan of its own on the server, so there are only a few.
    /// </summary>
    private static readonly byte[] DecimalPrecisions = [9, 19, 28, 29];

    public static void SetType(DriverParameter parameter, Type type)
    {
        if (type == typeof(string))
        {
            parameter.SqlDbType = SqlDbType.NVarChar;
            parameter.Size = parameter.Value is string { Length: > MaxTextLength } ? -1 : MaxTextLength;
        }
        else if (type == typeof(byte[]))
        {
            parameter.SqlDbType = SqlDbType.VarBinary;
            parameter.Size = parameter.Value is byte[] { Length: > MaxBytesLength } ? -1 : MaxBytesLength;
        }
        else if (type == typeof(Guid))
        {
            parameter.SqlDbType = SqlDbType.UniqueIdentifier;
        }
        else
        {
            SetValueType(parameter, Type.GetTypeCode(type));
        }
    }

    private static void SetValueType(DriverParameter parameter, TypeCode type)
    {
        parameter.SqlDbType = type switch
        {
            TypeCode.Int32 => SqlDbType.Int,
            TypeCode.Int64 => SqlDbType.BigInt,
            TypeCode.Decimal => SqlDbType.Decimal,
            TypeCode.Double => SqlDbType.Float,
            TypeCode.Boolean => SqlDbType.Bit,
            _ => type == TypeCode.DateTime ? GetDateType(parameter.Value) : throw new NotSupportedException($"A parameter with the type {type} is not known.")
        };

        if (type == TypeCode.Decimal)
        {
            parameter.Precision = GetPrecision(parameter.Value is decimal value ? value : 0);
        }
    }

    /// <summary>
    /// The columns are DATETIME. A DATETIME2 is another value than the rounded one in the column, and the index could not be used. Only a date that
    /// is too small for them needs it, it can be compared.
    /// </summary>
    private static SqlDbType GetDateType(object? value)
    {
        return value is DateTime date && date < SqlServerDialect.FirstDate ? SqlDbType.DateTime2 : SqlDbType.DateTime;
    }

    /// <summary>
    /// Gets the number of digits. A result has at most 38: with more digits than needed in front of the decimal point the server cuts off
    /// those behind it.
    /// </summary>
    private static byte GetPrecision(decimal value)
    {
        var digits = new SqlDecimal(value).Precision;

        return Array.Find(DecimalPrecisions, precision => precision >= digits);
    }
}
