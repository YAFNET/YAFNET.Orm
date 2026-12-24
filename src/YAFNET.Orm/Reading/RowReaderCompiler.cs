// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;

using YAF.Orm.Models;
using YAF.Orm.Text;

namespace YAF.Orm.Reading;

/// <summary>
/// Builds and compiles the delegate that reads the rows of a layout.
/// </summary>
internal sealed class RowReaderCompiler
{
    private static readonly ConstructorInfo InvalidCast = typeof(InvalidCastException).GetConstructor([typeof(string)])!;

    private readonly Dialect dialect;

    private readonly RowLayout layout;

    private readonly ParameterExpression reader = Expression.Parameter(typeof(DbDataReader), "reader");

    private readonly Expression openRow;

    private readonly ParameterExpression row;

    private readonly ParameterExpression current = Expression.Parameter(typeof(int).MakeByRefType(), "ordinal");

    private string[] unusedColumns = [];

    public RowReaderCompiler(Dialect dialect, RowLayout layout)
    {
        this.dialect = dialect;
        this.layout = layout;
        this.openRow = dialect.OpenRow(this.reader);
        this.row = this.openRow == this.reader ? this.reader : Expression.Variable(this.openRow.Type, "row");
    }

    public RowReader<T> Compile<T>()
    {
        var body = this.layout.Shape switch
        {
            RowShape.Entities => this.ReadEntities(),
            RowShape.FirstColumns => this.ReadFirstColumns(),
            _ => this.ReadRow()
        };

        if (this.row != this.reader)
        {
            body = Expression.Block([this.row], Expression.Assign(this.row, this.openRow), body);
        }

        return new RowReader<T>(Expression.Lambda<ReadRow<T>>(body, this.reader, this.current).Compile(), this.unusedColumns);
    }

    private static bool IsTuple(Type type)
    {
        return type.IsValueType && type.IsGenericType && type.FullName!.StartsWith("System.ValueTuple`", StringComparison.Ordinal);
    }

    private static bool IsValue(Type type)
    {
        return ValueNormalizer.IsSupported(type);
    }

    /// <summary>
    /// Gets the types of a tuple. From the eighth on they are in another tuple.
    /// </summary>
    private static IEnumerable<Type> GetTupleTypes(Type tuple)
    {
        var arguments = tuple.GetGenericArguments();

        return arguments.Length < 8 ? arguments : arguments.Take(7).Concat(GetTupleTypes(arguments[7]));
    }

    private static NewExpression CreateTuple(Type tuple, Expression[] values)
    {
        var arguments = tuple.GetGenericArguments();

        if (arguments.Length == 8)
        {
            values = [.. values.Take(7), CreateTuple(arguments[7], [.. values.Skip(7)])];
        }

        return Expression.New(tuple.GetConstructor(arguments)!, values);
    }

    private Expression ReadRow()
    {
        var type = this.layout.ResultType;

        if (type == typeof(object))
        {
            return this.ReadDynamic();
        }

        if (IsTuple(type))
        {
            var count = GetTupleTypes(type).Count();

            return count == this.layout.Names.Length
                ? this.ReadFirstColumns()
                : throw new InvalidOperationException($"The result has {this.layout.Names.Length} columns, {type} has {count} values. They are matched by position.");
        }

        return IsValue(type) ? this.ReadFirstColumns() : this.ReadClass(type);
    }

    private Expression ReadFirstColumns()
    {
        var type = this.layout.ResultType;

        if (!IsTuple(type))
        {
            return this.ReadColumn(0, type);
        }

        Type[] types = [.. GetTupleTypes(type)];

        return types.Length <= this.layout.Names.Length
            ? CreateTuple(type, [.. types.Select((valueType, ordinal) => this.ReadColumn(ordinal, valueType))])
            : throw new InvalidOperationException($"The result has {this.layout.Names.Length} columns, {types.Length} are needed.");
    }

    private Expression ReadEntities()
    {
        EntityModel[] models = [.. GetTupleTypes(this.layout.ResultType).Select(EntityModel.For)];
        var count = models.Sum(model => model.Columns.Count);

        if (count != this.layout.Names.Length)
        {
            throw new InvalidOperationException(
                $"The result has {this.layout.Names.Length} columns, {string.Join(", ", models.Select(model => model.Name))} have {count}. The query has to select all columns of each entity.");
        }

        var entities = new Expression[models.Length];
        var ordinal = 0;

        for (var i = 0; i < models.Length; i++)
        {
            var instance = CreateInstance(models[i].Type);
            MemberBinding[] bindings = [.. models[i].Columns.Select(column => Expression.Bind(column.Property, this.ReadColumn(ordinal++, column.Property.PropertyType)))];

            entities[i] = Expression.MemberInit(instance, bindings);
        }

        return CreateTuple(this.layout.ResultType, entities);
    }

    private MemberInitExpression ReadClass(Type type)
    {
        var instance = CreateInstance(type);
        var properties = ResultProperties.Match(type, this.layout.Names, this.dialect.Naming);
        var bindings = new List<MemberBinding>();

        for (var i = 0; i < properties.Length; i++)
        {
            if (properties[i] is { } property)
            {
                bindings.Add(Expression.Bind(property, this.ReadColumn(i, property.PropertyType)));
            }
        }

        this.unusedColumns = [.. this.layout.Names.Where((_, ordinal) => properties[ordinal] == null)];

        return Expression.MemberInit(instance, bindings);
    }

    private static NewExpression CreateInstance(Type type)
    {
        return !type.IsAbstract && (type.IsValueType || type.GetConstructor(Type.EmptyTypes) != null)
            ? Expression.New(type)
            : throw new InvalidOperationException($"{type} can't be created, it needs a public constructor without parameters.");
    }

    private MethodCallExpression ReadDynamic()
    {
        return Expression.Call(
            typeof(DynamicRow),
            nameof(DynamicRow.Create),
            null,
            Expression.Constant(this.layout.Names),
            Expression.NewArrayInit(typeof(object), this.layout.Names.Select((_, ordinal) => this.ReadColumn(ordinal, typeof(object)))));
    }

    /// <summary>
    /// Reads a column. NULL is the default value of the type.
    /// </summary>
    private BlockExpression ReadColumn(int ordinal, Type type)
    {
        var position = Expression.Constant(ordinal);

        return Expression.Block(
            Expression.Assign(this.current, position),
            Expression.Condition(
                this.dialect.IsNullValue(this.row, position),
                Expression.Default(type),
                this.ReadValue(position, ordinal, type)));
    }

    private Expression ReadValue(Expression position, int ordinal, Type type)
    {
        var valueType = Nullable.GetUnderlyingType(type) ?? type;

        if (valueType != typeof(object) && !IsValue(valueType))
        {
            throw new InvalidOperationException($"The column '{this.layout.Names[ordinal]}' can't be read as {type}.");
        }

        var fieldType = this.layout.GetFieldType(ordinal);
        Expression value;

        try
        {
            value = valueType.IsEnum
                ? this.ReadEnum(position, fieldType, valueType)
                : this.ReadValue(position, fieldType, valueType);
        }
        catch (InvalidCastException exception)
        {
            // a NULL can be read as any type, and a driver has to give it some type
            value = Expression.Throw(Expression.New(InvalidCast, Expression.Constant(exception.Message)), valueType);
        }

        return value.Type == type ? value : Expression.Convert(value, type);
    }

    private Expression ReadValue(Expression position, Type fieldType, Type valueType)
    {
        var value = this.dialect.ReadValue(this.row, position, fieldType, valueType);

        // a DateTimeOffset is a point in time, it is stored in UTC with every style
        if (this.dialect.DateStyle == DateStyle.AsGiven && value.Type == typeof(DateTime) && valueType != typeof(DateTimeOffset))
        {
            value = Expression.Call(typeof(DateTime), nameof(DateTime.SpecifyKind), null, value, Expression.Constant(DateTimeKind.Unspecified));
        }

        return ValueConversion.Convert(value, valueType);
    }

    private Expression ReadEnum(Expression position, Type fieldType, Type type)
    {
        var isText = this.dialect.IsText(this.row, position, fieldType);

        if (isText is ConstantExpression { Value: bool known })
        {
            return known ? ReadName() : ReadNumber();
        }

        return Expression.Condition(isText, ReadName(), ReadNumber());

        Expression ReadName()
        {
            return Expression.Call(
                typeof(ValueConversion),
                nameof(ValueConversion.ParseEnum),
                [type],
                this.ReadValue(position, fieldType, typeof(string)));
        }

        Expression ReadNumber()
        {
            return Expression.Convert(this.ReadValue(position, fieldType, Enum.GetUnderlyingType(type)), type);
        }
    }
}
