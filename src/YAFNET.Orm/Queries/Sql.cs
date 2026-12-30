// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;

namespace YAF.Orm;

/// <summary>
/// SQL functions for lambdas. The methods are translated, they can't be called outside of a lambda.
/// </summary>
public static class Sql
{
    /// <summary>
    /// Counts the rows in which the value is not NULL.
    /// </summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="value">The value, for example x.ID.</param>
    /// <returns>The number of rows.</returns>
    public static int Count<T>(T value) => throw NotTranslated();

    /// <summary>
    /// Counts the rows.
    /// </summary>
    /// <param name="sql">The SQL inside of the parentheses, for example "1" or "*". A text column is counted like any other value.</param>
    /// <returns>The number of rows.</returns>
    public static int Count(string? sql) => throw NotTranslated();

    /// <summary>
    /// Counts the different values. NULL is not counted.
    /// </summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="value">The value.</param>
    /// <returns>The number of different values.</returns>
    public static int CountDistinct<T>(T value) => throw NotTranslated();

    /// <summary>
    /// Gets the largest value.
    /// </summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="value">The value. For a bool the result is true if one row is true.</param>
    /// <returns>The largest value.</returns>
    public static T Max<T>(T value) => throw NotTranslated();

    /// <summary>
    /// Gets the smallest value.
    /// </summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="value">The value. For a bool the result is true if all rows are true.</param>
    /// <returns>The smallest value.</returns>
    public static T Min<T>(T value) => throw NotTranslated();

    /// <summary>
    /// Gets the sum of the values.
    /// </summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="value">The value.</param>
    /// <returns>The sum.</returns>
    public static T Sum<T>(T value) => throw NotTranslated();

    /// <summary>
    /// Gets the average of the values that are not NULL. It has a fraction, also for integers.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The average, or null if there is no value.</returns>
    public static double? Avg(int? value) => throw NotTranslated();

    /// <summary>
    /// Gets the average of the values that are not NULL. It has a fraction, also for integers.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The average, or null if there is no value.</returns>
    public static double? Avg(long? value) => throw NotTranslated();

    /// <summary>
    /// Gets the average of the values that are not NULL.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The average, or null if there is no value.</returns>
    public static double? Avg(double? value) => throw NotTranslated();

    /// <summary>
    /// Gets the average of the values that are not NULL. The number of decimal places depends on the database.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The average, or null if there is no value.</returns>
    public static decimal? Avg(decimal? value) => throw NotTranslated();

    /// <summary>
    /// Checks if a value is in a list. An empty list contains nothing.
    /// </summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="value">The value.</param>
    /// <param name="values">The list.</param>
    /// <returns>True if the value is in the list.</returns>
    public static bool In<T>(T value, params T[] values) => throw NotTranslated();

    /// <summary>
    /// Checks if a value is in a list. An empty list contains nothing.
    /// </summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="value">The value.</param>
    /// <param name="values">The list.</param>
    /// <returns>True if the value is in the list.</returns>
    public static bool In<T>(T value, IEnumerable<T> values) => throw NotTranslated();

    /// <summary>
    /// Checks if a value that can be null is in a list. An empty list contains nothing.
    /// </summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="value">The value.</param>
    /// <param name="values">The list.</param>
    /// <returns>True if the value is in the list.</returns>
    public static bool In<T>(T? value, IEnumerable<T> values)
        where T : struct => throw NotTranslated();

    /// <summary>
    /// Checks if a value is in the result of a query.
    /// </summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="value">The value.</param>
    /// <param name="query">The query, it has to select one column.</param>
    /// <returns>True if the value is in the result.</returns>
    public static bool In<T>(T value, Query query) => throw NotTranslated();

    /// <summary>
    /// Joins the texts of a group, in no certain order. A NULL is left out with its separator.
    /// </summary>
    /// <param name="value">The text of a row.</param>
    /// <param name="separator">The text between two of them. It can't be a column.</param>
    /// <returns>The joined text, or null if there is none.</returns>
    /// <remarks>
    /// MySQL cuts the result off after group_concat_max_len bytes, 1024 by default, without an error. SQL Server needs version 2017, and the
    /// property Version of its dialect has to say so.
    /// </remarks>
    public static string? Join(string? value, string separator) => throw NotTranslated();

    /// <summary>
    /// Uses the result of a query as a value. The query is copied, later changes of it have no effect.
    /// </summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="query">The query, it has to select one column.</param>
    /// <returns>The value.</returns>
    public static T Query<T>(Query query) => throw NotTranslated();

    /// <summary>
    /// Uses a column of the outer query in a query that is inside of another one.
    /// </summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="value">The column of the outer query.</param>
    /// <returns>The value.</returns>
    public static T Outer<T>(T value) => throw NotTranslated();

    /// <summary>
    /// Says which alias the columns of a value belong to.
    /// </summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="value">The column, or a whole entity in a projection.</param>
    /// <param name="alias">The alias of the table.</param>
    /// <returns>The value.</returns>
    public static T Alias<T>(T value, string alias) => throw NotTranslated();

    /// <summary>
    /// Uses a text as SQL. As a condition the text has to be a condition, otherwise it has to be a value.
    /// </summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="sql">The SQL. It must not contain input of a user.</param>
    /// <returns>The value.</returns>
    public static T Raw<T>(string sql) => throw NotTranslated();

    private static InvalidOperationException NotTranslated()
    {
        return new InvalidOperationException("The functions of Sql can only be used in the lambda of a query.");
    }
}
