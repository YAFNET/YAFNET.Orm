// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;

using YAF.Orm.Models;

namespace YAF.Orm.Expressions;

/// <summary>
/// Reads the value of an expression without a row, for example a captured variable. The value is read again at each call, the
/// compiled delegates for the single steps are cached.
/// </summary>
internal static class ValueReader
{
    private static readonly ConcurrentDictionary<Type, bool> ByRefLikeTypes = new();

    private static readonly ConcurrentDictionary<MethodBase, bool> InvokableMethods = new();

    public static object? Read(Expression expression)
    {
        switch (expression)
        {
            case ConstantExpression constant:
                return constant.Value;
            case MemberExpression member when !IsByRefLike(member.Type):
                return ReadMember(member);
            case UnaryExpression { NodeType: not (ExpressionType.Quote or ExpressionType.Throw) } unary
                when !IsByRefLike(unary.Type) && !IsByRefLike(unary.Operand.Type):
                return ReadUnary(unary);
            case BinaryExpression binary:
                return ReadBinary(binary);
            case ConditionalExpression conditional:
                return Read((bool)Read(conditional.Test)! ? conditional.IfTrue : conditional.IfFalse);
            case MethodCallExpression call when CanInvoke(call.Method, call):
                return ReadCall(call);
            case NewExpression { Constructor: { } constructor } creation when CanInvoke(constructor, creation):
                return CompiledOperations.For(constructor)([.. creation.Arguments.Select(Read)]);
            case NewArrayExpression { NodeType: ExpressionType.NewArrayInit } array:
                return ReadArray(array);
            default:
                return Compile(expression);
        }
    }

    /// <summary>
    /// A captured variable is a field of a class of its own, a compiled delegate for each one would cost time at the first use and stay in
    /// memory. The exceptions of a property would be wrapped, so it has a delegate, like a field of null.
    /// </summary>
    private static object? ReadMember(MemberExpression member)
    {
        var instance = member.Expression == null ? null : Read(member.Expression);

        return member.Member is FieldInfo field && (field.IsStatic || instance != null)
            ? field.GetValue(instance)
            : MemberReader.For(member.Member)(instance);
    }

    private static object? ReadUnary(UnaryExpression unary)
    {
        var value = Read(unary.Operand);

        // boxing, a cast to a base class and int to int? do not change the object
        if (unary.NodeType == ExpressionType.Convert && unary.Method == null && value != null && unary.Type.IsInstanceOfType(value))
        {
            return value;
        }

        return unary.NodeType == ExpressionType.ArrayLength
            ? ((Array)value!).Length
            : CompiledOperations.For(unary)(value);
    }

    private static object? ReadBinary(BinaryExpression binary)
    {
        switch (binary.NodeType)
        {
            case ExpressionType.AndAlso when binary.Type == typeof(bool) && binary.Method == null:
                return (bool)Read(binary.Left)! && (bool)Read(binary.Right)!;
            case ExpressionType.OrElse when binary.Type == typeof(bool) && binary.Method == null:
                return (bool)Read(binary.Left)! || (bool)Read(binary.Right)!;
            case ExpressionType.Coalesce when binary.Conversion == null:
                return Read(binary.Left) ?? Read(binary.Right);
            case ExpressionType.AndAlso or ExpressionType.OrElse or ExpressionType.Coalesce:
                return Compile(binary);
            default:
                return CompiledOperations.For(binary)(Read(binary.Left), Read(binary.Right));
        }
    }

    private static object? ReadCall(MethodCallExpression call)
    {
        var instance = call.Object == null ? null : Read(call.Object);

        // the case of a value must not depend on the language of the request
        if (instance is string text && InvariantCase.IsCultureCall(call.Method))
        {
            return InvariantCase.Change(text, call.Method);
        }

        return CompiledOperations.For(call.Method)(instance, [.. call.Arguments.Select(Read)]);
    }

    private static Array ReadArray(NewArrayExpression array)
    {
        var result = Array.CreateInstance(array.Type.GetElementType()!, array.Expressions.Count);

        for (var i = 0; i < array.Expressions.Count; i++)
        {
            result.SetValue(Read(array.Expressions[i]), i);
        }

        return result;
    }

    /// <summary>
    /// A lambda as an argument, a ref parameter and a span can't be put in an array of objects.
    /// </summary>
    private static bool CanInvoke(MethodBase method, IArgumentProvider call)
    {
        for (var i = 0; i < call.ArgumentCount; i++)
        {
            if (call.GetArgument(i) is LambdaExpression or UnaryExpression { NodeType: ExpressionType.Quote })
            {
                return false;
            }
        }

        return InvokableMethods.GetOrAdd(method, HasOnlyObjects);
    }

    private static bool IsByRefLike(Type type)
    {
        // .NET Framework has no type for the attribute, it is part of the assembly that needs it
        return type.IsValueType && !type.IsPrimitive && ByRefLikeTypes.GetOrAdd(
            type,
            static key => key.CustomAttributes.Any(
                attribute => attribute.AttributeType.FullName == "System.Runtime.CompilerServices.IsByRefLikeAttribute"));
    }

    private static bool HasOnlyObjects(MethodBase method)
    {
        return !method.GetParameters().Any(parameter => parameter.ParameterType.IsByRef || IsByRefLike(parameter.ParameterType))
               && !(method is MethodInfo { ReturnType: var type } && (type == typeof(void) || IsByRefLike(type)))
               && !IsByRefLike(method.DeclaringType!);
    }

    /// <summary>
    /// The slow way for rare expressions, for example a call with a lambda.
    /// </summary>
    private static object? Compile(Expression expression)
    {
        return Expression
            .Lambda<Func<object?>>(Expression.Convert(InvariantCase.Rewrite(expression), typeof(object)))
            .Compile()();
    }
}
