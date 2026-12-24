// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Data;

namespace YAF.Orm.SqlServer;

/// <summary>
/// The types of the parameters. They do not depend on the value, except for texts and bytes that need a type without a limit.
/// </summary>
internal static class SqlServerParameter
{
    private const int MaxTextLength = 4000;

    private const int MaxBytesLength = 8000;

    /// <summary>
    /// The largest number of digits of a decimal in .NET.
    /// </summary>
    private const byte DecimalPrecision = 29;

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

    /// <summary>
    /// The columns are DATETIME. A DATETIME2 is another value than the rounded one in the column, and the index could not be used.
    /// </summary>
    private static void SetValueType(DriverParameter parameter, TypeCode type)
    {
        parameter.SqlDbType = type switch
        {
            TypeCode.Int32 => SqlDbType.Int,
            TypeCode.Int64 => SqlDbType.BigInt,
            TypeCode.Decimal => SqlDbType.Decimal,
            TypeCode.Double => SqlDbType.Float,
            TypeCode.Boolean => SqlDbType.Bit,
            TypeCode.DateTime => SqlDbType.DateTime,
            _ => throw new NotSupportedException($"A parameter with the type {type} is not known.")
        };

        if (type == TypeCode.Decimal)
        {
            parameter.Precision = DecimalPrecision;
        }
    }
}
