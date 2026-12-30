// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;

using YAF.Orm.Expressions;
using YAF.Orm.Models;
using YAF.Orm.Queries;
using YAF.Orm.Reading;
using YAF.Orm.Text;

namespace YAF.Orm;

/// <summary>
/// Builds the SQL of INSERT, UPDATE and DELETE. It has no state that changes, it can be used by several threads.
/// </summary>
/// <param name="dialect">The dialect.</param>
public sealed class StatementBuilder(Dialect dialect)
{
    private readonly Dialect dialect = Guard.NotNull(dialect, nameof(dialect));

    /// <summary>
    /// Builds an INSERT. Columns that the database generates or computes are left out.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="entity">The entity.</param>
    /// <param name="selectIdentity">True to return the generated key. It has no effect for a table without one.</param>
    /// <returns>The SQL.</returns>
    /// <remarks>
    /// All columns are written, except those the database generates or computes. A property that is null is NULL in the row, also if the column has a
    /// default: the database uses the default only for a column that is missing in the statement.
    /// </remarks>
    public SqlStatement Insert<T>(T entity, bool selectIdentity = false)
        where T : class
    {
        Guard.NotNull(entity, nameof(entity));
        var model = EntityModel.For<T>();

        var insert = model.InsertColumns.Count == 0
            ? SqlFragment.Of("INSERT INTO ", this.dialect.QuoteTable(model), " ", this.dialect.EmptyInsertValues)
            : SqlFragment.Of(this.InsertInto(model), ToRow(model, entity));

        return this.Build(selectIdentity && model.AutoIncrement != null
            ? this.dialect.ReturnIdentity(insert, this.dialect.QuoteColumn(model.AutoIncrement))
            : insert);
    }

    /// <summary>
    /// Builds INSERTs with several rows. The rows are split so that no statement has more rows or parameters than the database allows.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="entities">The entities.</param>
    /// <returns>The statements. There are none if there is no entity.</returns>
    /// <remarks>
    /// All columns are written, except those the database generates or computes. A property that is null is NULL in the row, also if the column has a
    /// default: the database uses the default only for a column that is missing in the statement.
    /// </remarks>
    public IEnumerable<SqlStatement> BulkInsert<T>(IEnumerable<T> entities)
        where T : class
    {
        Guard.NotNull(entities, nameof(entities));
        var model = EntityModel.For<T>();

        return model.InsertColumns.Count == 0
            ? entities.Select(entity => this.Insert(entity))
            : this.BulkInsert(model, entities);
    }

    /// <summary>
    /// Builds an UPDATE of all columns. The row is found by the whole primary key.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="entity">The entity.</param>
    /// <returns>The SQL, or null if all columns belong to the key and there is nothing to update.</returns>
    public SqlStatement? Update<T>(T entity)
        where T : class
    {
        Guard.NotNull(entity, nameof(entity));
        var model = EntityModel.For<T>();

        return this.Update(model, entity, this.MatchKey(model, entity));
    }

    /// <summary>
    /// Builds an UPDATE of all columns except the key for the rows of a condition.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="entity">The entity.</param>
    /// <param name="where">The condition, or null for all rows.</param>
    /// <returns>The SQL, or null if all columns belong to the key and there is nothing to update.</returns>
    public SqlStatement? Update<T>(T entity, Expression<Func<T, bool>>? where)
        where T : class
    {
        Guard.NotNull(entity, nameof(entity));

        return this.Update(EntityModel.For<T>(), entity, this.ToWhere(where));
    }

    /// <summary>
    /// Builds an UPDATE of the named columns.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="values">The new values, for example () => new User { Name = name }. A property that is set to null or 0 is updated too.</param>
    /// <param name="where">The condition, or null for all rows.</param>
    /// <returns>The SQL.</returns>
    public SqlStatement UpdateOnly<T>(Expression<Func<T>> values, Expression<Func<T, bool>>? where = null)
    {
        return this.Update(
            values,
            where,
            (column, value, translator) => SqlFragment.Of(this.dialect.QuoteColumn(column), " = ", translator.ToColumnValue(value, column)));
    }

    /// <summary>
    /// Builds an UPDATE that adds numbers to the named columns. A column that is NULL stays NULL.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="values">The numbers to add, for example () => new Topic { Views = 1 }.</param>
    /// <param name="where">The condition, or null for all rows.</param>
    /// <returns>The SQL.</returns>
    public SqlStatement UpdateAdd<T>(Expression<Func<T>> values, Expression<Func<T, bool>>? where = null)
    {
        return this.Update(values, where, this.ToAddition);
    }

    /// <summary>
    /// Builds a DELETE for the rows of a condition.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="where">The condition, or null for all rows.</param>
    /// <returns>The SQL.</returns>
    public SqlStatement Delete<T>(Expression<Func<T, bool>>? where)
    {
        return this.Delete(EntityModel.For<T>(), this.ToWhere(where));
    }

    /// <summary>
    /// Builds a DELETE for the rows of a query. The query can have conditions, comments and an alias, and nothing else.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="query">The query. It is not changed.</param>
    /// <returns>The SQL.</returns>
    /// <exception cref="NotSupportedException">The query has another part, for example a join or an order, or it has no condition.</exception>
    public SqlStatement DeleteByQuery<T>(Query<T> query)
    {
        ReadStatements.EnsureSameDatabase(this.dialect, query);

        if (FindOtherPart(query.State) is { } part)
        {
            throw new NotSupportedException($"The query for a DELETE can only have conditions, this one has {part}. A condition can use another query with Sql.In.");
        }

        if (query.State.Where == null)
        {
            throw new NotSupportedException("The query for a DELETE has no condition. Use DeleteAll to delete all rows.");
        }

        return this.Build(new DeleteFragment(query.State));
    }

    /// <summary>
    /// Builds a DELETE for one entity. The row is found by the whole primary key.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="entity">The entity.</param>
    /// <returns>The SQL.</returns>
    public SqlStatement DeleteEntity<T>(T entity)
        where T : class
    {
        Guard.NotNull(entity, nameof(entity));
        var model = EntityModel.For<T>();

        return this.Delete(model, this.MatchKey(model, entity));
    }

    /// <summary>
    /// Builds a DELETE for the row with a key.
    /// </summary>
    /// <typeparam name="T">The class of the table. It must have a key with one column.</typeparam>
    /// <param name="id">The key.</param>
    /// <returns>The SQL.</returns>
    public SqlStatement DeleteById<T>(object id)
    {
        Guard.NotNull(id, nameof(id));
        var model = EntityModel.For<T>();
        var key = KeyCondition.GetSingleKey(model);

        return this.Delete(model, SqlFragment.Of(" WHERE ", KeyCondition.Match(this.dialect, key, key.ToStoredValue(id))));
    }

    /// <summary>
    /// Builds a DELETE for the rows with one of the keys.
    /// </summary>
    /// <typeparam name="T">The class of the table. It must have a key with one column.</typeparam>
    /// <param name="ids">The keys. Without a key no row is deleted.</param>
    /// <returns>The SQL.</returns>
    public SqlStatement DeleteByIds<T>(System.Collections.IEnumerable ids)
    {
        Guard.NotNull(ids, nameof(ids));
        var model = EntityModel.For<T>();
        var key = KeyCondition.GetSingleKey(model);

        return this.Delete(model, SqlFragment.Of(" WHERE ", KeyCondition.MatchAny(this.dialect, key, ids)));
    }

    /// <summary>
    /// Builds a DELETE for all rows.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <returns>The SQL.</returns>
    public SqlStatement DeleteAll<T>()
    {
        return this.Delete(EntityModel.For<T>(), string.Empty);
    }

    /// <summary>
    /// Builds an INSERT for each entity. All have the same text, so it is only written for the first one.
    /// </summary>
    internal IEnumerable<SqlStatement> InsertAll<T>(IEnumerable<T> entities)
        where T : class
    {
        var columns = EntityModel.For<T>().InsertColumns;
        SqlStatement? first = null;

        foreach (var entity in entities)
        {
            if (first == null)
            {
                first = this.Insert(entity);
                yield return first;
                continue;
            }

            Guard.NotNull(entity, nameof(entity));
            var values = new SqlParameterValue[columns.Count];

            for (var i = 0; i < values.Length; i++)
            {
                values[i] = first.Parameters[i] with { Value = this.dialect.ToParameterValue(columns[i].GetValue(entity)) };
            }

            yield return new SqlStatement(first.Text, values);
        }
    }

    /// <summary>
    /// Finds a part of a query that is no condition.
    /// </summary>
    private static string? FindOtherPart(QueryState query)
    {
        (bool IsUsed, string Name)[] parts =
        [
            (query.Joins.Count > 0, "a join"),
            (query.Unions.Exists(union => union.IsDistinct), "a UNION"),
            (query.Unions.Count > 0, "a UNION ALL"),
            (query.GroupBy.Count > 0, "a GROUP BY"),
            (query.Having != null, "a HAVING"),
            (query.IsDistinct, "a DISTINCT"),
            (query.Select != null, "selected columns"),
            (query.OrderBy.Count > 0, "an ORDER BY"),
            (query.HasPaging, "a limit of the rows")
        ];

        return Array.Find(parts, part => part.IsUsed).Name;
    }

    private SqlFragment ToRow(EntityModel model, object entity)
    {
        SqlFragment[] values = [.. model.InsertColumns.Select(column => KeyCondition.ToParameter(this.dialect, column, column.GetValue(entity)))];

        return SqlFragment.Of("(", new CompositeFragment(values, ", "), ")");
    }

    private IEnumerable<SqlStatement> BulkInsert<T>(EntityModel model, IEnumerable<T> entities)
        where T : class
    {
        var largest = Math.Max(1, Math.Min(this.dialect.MaxInsertRows, this.dialect.PreferredParameters / model.InsertColumns.Count));
        var insert = this.InsertInto(model);
        var rows = new List<SqlFragment>();

        foreach (var entity in entities)
        {
            rows.Add(this.ToRow(model, Guard.NotNull(entity, nameof(entities))));

            if (rows.Count == largest)
            {
                yield return this.Build(SqlFragment.Of(insert, new CompositeFragment(rows, ", ")));
                rows.Clear();
            }
        }

        if (rows.Count > 0)
        {
            yield return this.Build(SqlFragment.Of(insert, new CompositeFragment(rows, ", ")));
        }
    }

    private string InsertInto(EntityModel model)
    {
        return $"INSERT INTO {this.dialect.QuoteTable(model)} ({string.Join(", ", model.InsertColumns.Select(this.dialect.QuoteColumn))}) VALUES ";
    }

    private SqlFragment MatchKey(EntityModel model, object entity)
    {
        return SqlFragment.Of(" WHERE ", KeyCondition.MatchEntity(this.dialect, model, entity));
    }

    private SqlFragment ToAddition(ColumnModel column, Expression value, ExpressionTranslator translator)
    {
        var name = this.dialect.QuoteColumn(column);
        var number = translator.ToColumnValue(value, column);

        if (number is ParameterFragment { Value: null })
        {
            throw new ArgumentException($"The number that is added to {column} is null.");
        }

        return Type.GetTypeCode(column.ValueType) is >= TypeCode.SByte and <= TypeCode.Decimal && !column.ValueType.IsEnum
            ? SqlFragment.Of(name, " = ", name, " + ", number)
            : throw new NotSupportedException($"{column} is not a number, nothing can be added to it.");
    }

    private SqlStatement? Update(EntityModel model, object entity, SqlFragment where)
    {
        return model.UpdateColumns.Count == 0
            ? null
            : this.Update(model, [.. model.UpdateColumns.Select(column => KeyCondition.Match(this.dialect, column, column.GetValue(entity)))], where);
    }

    private SqlStatement Update<T>(
        Expression<Func<T>> values,
        Expression<Func<T, bool>>? where,
        Func<ColumnModel, Expression, ExpressionTranslator, SqlFragment> assign)
    {
        Guard.NotNull(values, nameof(values));
        var model = EntityModel.For<T>();
        var translator = new ExpressionTranslator(this.dialect, values);

        if (values.Body is not MemberInitExpression { NewExpression.Arguments.Count: 0, Bindings.Count: > 0 } initializer)
        {
            throw new NotSupportedException($"'{values}' does not name the columns to update, use () => new {model.Name} {{ Column = value }}.");
        }

        var assignments = new List<SqlFragment>();

        foreach (var binding in initializer.Bindings)
        {
            if (binding is not MemberAssignment assignment || model.FindColumn(binding.Member.Name) is not { } column)
            {
                throw new NotSupportedException($"'{values}' can't be translated to SQL, {model.Name}.{binding.Member.Name} is not a column.");
            }

            assignments.Add(assign(column, assignment.Expression, translator));
        }

        return this.Update(model, assignments, this.ToWhere(where));
    }

    private SqlStatement Update(EntityModel model, IReadOnlyList<SqlFragment> assignments, SqlFragment where)
    {
        return this.Build(
            SqlFragment.Of("UPDATE ", this.dialect.QuoteTable(model), " SET ", new CompositeFragment(assignments, ", "), where),
            model);
    }

    private SqlStatement Delete(EntityModel model, SqlFragment where)
    {
        return this.Build(SqlFragment.Of("DELETE FROM ", this.dialect.QuoteTable(model), where), model);
    }

    private SqlFragment ToWhere(LambdaExpression? where)
    {
        return where == null
            ? string.Empty
            : SqlFragment.Of(" WHERE ", OperandComposer.ToSql(new ExpressionTranslator(this.dialect, where).ToCondition()));
    }

    private SqlStatement Build(SqlFragment fragment, EntityModel? model = null)
    {
        return SqlWriter.ToStatement(
            this.dialect,
            fragment,
            model == null ? null : new SourceScope([new TableSource(model, null)], false, null));
    }
}
