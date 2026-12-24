// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Data.Common;
using System.Linq;

namespace YAF.Orm.Reading;

/// <summary>
/// The columns of a result and the type that is read from them, the key for a compiled row reader.
/// </summary>
internal sealed class RowLayout : IEquatable<RowLayout>
{
    private readonly Type[]? types;

    private readonly int hash;

    private RowLayout(Type resultType, RowShape shape, string[] names, Type[]? types)
    {
        this.ResultType = resultType;
        this.Shape = shape;
        this.Names = names;
        this.types = types;

        unchecked
        {
            this.hash = (resultType.GetHashCode() * 397) ^ (int)shape;

            for (var i = 0; i < names.Length; i++)
            {
                this.hash = (this.hash * 31) + StringComparer.Ordinal.GetHashCode(names[i]);
                this.hash = (this.hash * 31) + (types?[i].GetHashCode() ?? 0);
            }
        }
    }

    public Type ResultType { get; }

    public RowShape Shape { get; }

    public string[] Names { get; }

    public static RowLayout Read(Dialect dialect, DbDataReader reader, Type resultType, RowShape shape, string[]? names)
    {
        var count = reader.FieldCount;

        if (names?.Length != count)
        {
            names = new string[count];

            for (var i = 0; i < count; i++)
            {
                names[i] = reader.GetName(i);
            }
        }

        Type[]? types = null;

        if (dialect.HasFixedColumnTypes)
        {
            types = new Type[count];

            for (var i = 0; i < count; i++)
            {
                types[i] = reader.GetFieldType(i);
            }
        }

        return new RowLayout(resultType, shape, names, types);
    }

    /// <summary>
    /// Gets the type of a column, or object if it can be another one in each row.
    /// </summary>
    public Type GetFieldType(int ordinal)
    {
        return this.types?[ordinal] ?? typeof(object);
    }

    public bool Equals(RowLayout? other)
    {
        return other != null
               && this.hash == other.hash
               && this.ResultType == other.ResultType
               && this.Shape == other.Shape
               && (this.Names == other.Names || this.Names.SequenceEqual(other.Names, StringComparer.Ordinal))
               && (this.types == other.types || (this.types != null && other.types != null && this.types.SequenceEqual(other.types)));
    }

    public override bool Equals(object? obj)
    {
        return this.Equals(obj as RowLayout);
    }

    public override int GetHashCode()
    {
        return this.hash;
    }
}
