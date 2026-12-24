// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

using YAF.Orm.Attributes;

namespace YAF.Orm.Migrations;

/// <summary>
/// Runs the migrations that were not run yet and remembers them in the table Migration. Only one migrator should run at a time.
/// </summary>
public sealed class Migrator
{
    private readonly Database database;

    private readonly Type[] migrations;

    /// <summary>
    /// Initializes a new instance of the <see cref="Migrator"/> class.
    /// </summary>
    /// <param name="database">The database.</param>
    /// <param name="migrations">The classes of the migrations in the order in which they run.</param>
    public Migrator(Database database, params Type[] migrations)
    {
        this.database = Guard.NotNull(database, nameof(database));
        this.migrations = [.. Guard.NotNull(migrations, nameof(migrations)).Select(CheckType)];

        if (this.migrations.GroupBy(type => type.Name, StringComparer.OrdinalIgnoreCase).FirstOrDefault(group => group.Count() > 1) is { } same)
        {
            throw new ArgumentException($"There are several migrations with the name {same.Key}.", nameof(migrations));
        }
    }

    /// <summary>
    /// Creates the table Migration if it is not in the database. <see cref="Run"/> also does this.
    /// </summary>
    /// <returns>True if the table is new.</returns>
    public bool InitializeTable()
    {
        using var db = this.database.Open();

        return db.CreateTableIfNotExists<MigrationRecord>();
    }

    /// <summary>
    /// Runs the migrations that have no row with a CompletedDate. After an error the others are not run. The error is saved in the row; the next
    /// call runs the migration again and uses the same row.
    /// </summary>
    /// <param name="throwIfError">True to throw the error, false to get it with the result.</param>
    /// <returns>The result.</returns>
    /// <exception cref="MigrationException">A migration failed and <paramref name="throwIfError"/> is true.</exception>
    public MigrationResult Run(bool throwIfError = false)
    {
        var completed = new List<string>();
        var skipped = new List<string>();
        MigrationException? error = null;

        using var db = this.database.Open();
        db.CreateTableIfNotExists<MigrationRecord>();
        var history = new MigrationHistory(db);

        foreach (var type in this.migrations)
        {
            if (history.IsCompleted(type.Name))
            {
                skipped.Add(type.Name);

                continue;
            }

            error = RunOne(db, history, type);

            if (error != null)
            {
                break;
            }

            completed.Add(type.Name);
        }

        return error != null && throwIfError ? throw error : new MigrationResult(completed, skipped, error);
    }

    /// <summary>
    /// Takes back a migration that was run, with its method Down, and deletes its row.
    /// </summary>
    /// <typeparam name="T">The migration.</typeparam>
    /// <returns>True if it was taken back, false if it was not run before.</returns>
    /// <exception cref="MigrationException">The migration failed. Its row stays.</exception>
    public bool Revert<T>()
        where T : MigrationBase
    {
        var type = CheckType(typeof(T));
        using var db = this.database.Open();
        db.CreateTableIfNotExists<MigrationRecord>();
        var history = new MigrationHistory(db);

        if (!history.IsCompleted(type.Name))
        {
            return false;
        }

        try
        {
            RunInTransaction(db, Create(type), migration => migration.Down(), _ => history.Delete(type.Name));
        }
        catch (Exception exception)
        {
            throw new MigrationException(type.Name, exception);
        }

        return true;
    }

    private static MigrationException? RunOne(DatabaseConnection db, MigrationHistory history, Type type)
    {
        var record = history.FindOrCreate(type.Name);
        record.Description = type.GetCustomAttribute<DescriptionAttribute>()?.Text ?? type.Name;
        MigrationBase? migration = null;

        try
        {
            migration = Create(type);
            RunInTransaction(db, migration, current => current.Up(), current => history.SaveSuccess(record, current.Log.ToString()));

            return null;
        }
        catch (Exception exception)
        {
            try
            {
                history.SaveError(record, migration?.Log.ToString() ?? string.Empty, exception);
            }
            catch (Exception saveException)
            {
                return new MigrationException(type.Name, new AggregateException("The error of the migration can't be saved.", exception, saveException));
            }

            return new MigrationException(type.Name, exception);
        }
    }

    /// <summary>
    /// Runs a migration. The change of its row belongs to the same transaction, so both are saved or none.
    /// </summary>
    private static void RunInTransaction(DatabaseConnection db, MigrationBase migration, Action<MigrationBase> run, Action<MigrationBase> save)
    {
        using var transaction = migration.UsesTransaction ? db.BeginTransaction() : null;

        try
        {
            migration.Attach(db, transaction);
            run(migration);
        }
        finally
        {
            migration.Detach();
        }

        save(migration);
        transaction?.Commit();
    }

    private static MigrationBase Create(Type type)
    {
        try
        {
            return (MigrationBase)Activator.CreateInstance(type, true)!;
        }
        catch (TargetInvocationException exception) when (exception.InnerException != null)
        {
            throw exception.InnerException;
        }
    }

    private static Type CheckType(Type type)
    {
        if (!typeof(MigrationBase).IsAssignableFrom(Guard.NotNull(type, nameof(type))) || type.IsAbstract)
        {
            throw new ArgumentException($"{type} is no migration, it has to be derived from {nameof(MigrationBase)}.", nameof(type));
        }

#pragma warning disable S3011 // the constructor of a migration can be private, see Create
        return type.GetConstructor(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null) != null
            ? type
            : throw new ArgumentException($"The migration {type} needs a constructor without parameters.", nameof(type));
#pragma warning restore S3011
    }
}
