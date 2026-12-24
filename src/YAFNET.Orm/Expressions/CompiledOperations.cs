// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;

namespace YAF.Orm.Expressions;

/// <summary>
/// Compiled delegates for operators, methods and constructors. The number of them is limited by the code of the application, they do
/// not depend on values.
/// </summary>
internal static class CompiledOperations
{
    private static readonly ConcurrentDictionary<(ExpressionType Node, Type Operand, Type Result, MethodInfo? Method), Func<object?, object?>> UnaryOperations = new();

    private static readonly ConcurrentDictionary<(ExpressionType Node, Type Left, Type Right, bool IsLiftedToNull, MethodInfo? Method), Func<object?, object?, object?>> BinaryOperations = new();

    private static readonly ConcurrentDictionary<MethodInfo, Func<object?, object?[], object?>> Methods = new();

    private static readonly ConcurrentDictionary<ConstructorInfo, Func<object?[], object?>> Constructors = new();

    public static Func<object?, object?> For(UnaryExpression expression)
    {
        return UnaryOperations.GetOrAdd(
            (expression.NodeType, expression.Operand.Type, expression.Type, expression.Method),
            static key =>
            {
                var value = Expression.Parameter(typeof(object), "value");
                var operation = Expression.MakeUnary(key.Node, Expression.Convert(value, key.Operand), key.Result, key.Method);

                return Expression.Lambda<Func<object?, object?>>(Box(operation), value).Compile();
            });
    }

    public static Func<object?, object?, object?> For(BinaryExpression expression)
    {
        return BinaryOperations.GetOrAdd(
            (expression.NodeType, expression.Left.Type, expression.Right.Type, expression.IsLiftedToNull, expression.Method),
            static key =>
            {
                var left = Expression.Parameter(typeof(object), "left");
                var right = Expression.Parameter(typeof(object), "right");
                var operation = Expression.MakeBinary(
                    key.Node,
                    Expression.Convert(left, key.Left),
                    Expression.Convert(right, key.Right),
                    key.IsLiftedToNull,
                    key.Method);

                return Expression.Lambda<Func<object?, object?, object?>>(Box(operation), left, right).Compile();
            });
    }

    public static Func<object?, object?[], object?> For(MethodInfo method)
    {
        return Methods.GetOrAdd(
            method,
            static key =>
            {
                var instance = Expression.Parameter(typeof(object), "instance");
                var arguments = Expression.Parameter(typeof(object[]), "arguments");
                var call = Expression.Call(
                    key.IsStatic ? null : Expression.Convert(instance, key.DeclaringType!),
                    key,
                    ReadArguments(key, arguments));

                return Expression.Lambda<Func<object?, object?[], object?>>(Box(call), instance, arguments).Compile();
            });
    }

    public static Func<object?[], object?> For(ConstructorInfo constructor)
    {
        return Constructors.GetOrAdd(
            constructor,
            static key =>
            {
                var arguments = Expression.Parameter(typeof(object[]), "arguments");

                return Expression.Lambda<Func<object?[], object?>>(Box(Expression.New(key, ReadArguments(key, arguments))), arguments).Compile();
            });
    }

    private static UnaryExpression Box(Expression expression)
    {
        return Expression.Convert(expression, typeof(object));
    }

    private static UnaryExpression[] ReadArguments(MethodBase method, ParameterExpression arguments)
    {
        return [.. method.GetParameters().Select((parameter, index) =>
            Expression.Convert(Expression.ArrayIndex(arguments, Expression.Constant(index)), parameter.ParameterType))];
    }
}
