// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Data.Common;
using System.Text;

namespace YAF.Orm.Migrations;

/// <summary>
/// The base class of a migration: a change of the database that is made once. The name of the class is its key in the table, it must not
/// change later. Without the attribute Description it is also the description.
/// </summary>
/// <remarks>
/// A migration runs in a transaction. MySQL ends it at each statement that changes the schema, so a migration that fails can be half done
/// there. If it has several steps, each one should first check if it is needed.
/// </remarks>
public abstract class MigrationBase
{
    private DatabaseConnection? connection;

    private Action<DbCommand>? previousCallback;

    private int? previousTimeout;

    /// <summary>
    /// Gets the connection. All its commands belong to the transaction.
    /// </summary>
    public DatabaseConnection Db => this.connection ?? throw new InvalidOperationException("The migration has a connection only while it runs.");

    /// <summary>
    /// Gets the transaction, or null if <see cref="UsesTransaction"/> is false. The migrator ends it.
    /// </summary>
    public DatabaseTransaction? Transaction { get; private set; }

    /// <summary>
    /// Gets the text that is saved in the table. Each statement is added to it without the values of its parameters, the migration can add
    /// more.
    /// </summary>
    public StringBuilder Log { get; } = new();

    /// <summary>
    /// Gets a value indicating whether the migration runs in a transaction. It has to be false for RebuildTable in SQLite if foreign keys are
    /// turned on and one references the table, also one of the table itself: they can't be turned off in a transaction. Then an error does not
    /// take back the steps before.
    /// </summary>
    protected internal virtual bool UsesTransaction => true;

    /// <summary>
    /// Makes the change.
    /// </summary>
    public abstract void Up();

    /// <summary>
    /// Takes the change back, see <see cref="Migrator.Revert{T}"/>. Not every migration can do this.
    /// </summary>
    public virtual void Down()
    {
        throw new NotSupportedException($"The migration {this.GetType().Name} can't be taken back.");
    }

    internal void Attach(DatabaseConnection db, DatabaseTransaction? transaction)
    {
        this.connection = db;
        this.Transaction = transaction;
        this.previousCallback = db.BeforeExecute;
        this.previousTimeout = db.OperationTimeout;
        db.BeforeExecute = command =>
        {
            this.Log.Append(command.CommandText).Append(";\n");
            this.previousCallback?.Invoke(command);
        };
    }

    internal void Detach()
    {
        if (this.connection != null)
        {
            this.connection.BeforeExecute = this.previousCallback;
            this.connection.OperationTimeout = this.previousTimeout;
        }

        this.connection = null;
        this.Transaction = null;
    }
}
