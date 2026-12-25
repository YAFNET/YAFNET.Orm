// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

using YAF.Orm.Schemas;

namespace YAF.Orm.Migrations;

/// <summary>
/// Reads and writes the rows of the table.
/// </summary>
internal sealed class MigrationHistory(DatabaseConnection db)
{
    /// <summary>
    /// An exception is not kept: the first try can be in a transaction that is not usable any more, the error is saved after it.
    /// </summary>
    private readonly Lazy<List<ColumnInfo>> columns = new(() => db.GetColumns<MigrationRecord>(), LazyThreadSafetyMode.PublicationOnly);

    public bool IsCompleted(string name)
    {
        return db.Exists<MigrationRecord>(x => x.Name == name && x.CompletedDate != null);
    }

    /// <summary>
    /// Gets the row of a migration that failed before, or a new one.
    /// </summary>
    public MigrationRecord FindOrCreate(string name)
    {
        return db.Select(db.From<MigrationRecord>().Where(x => x.Name == name).OrderByDescending(x => x.Id)).FirstOrDefault()
               ?? new MigrationRecord { Name = name, CreatedDate = DateTime.UtcNow };
    }

    public void SaveSuccess(MigrationRecord record, string log)
    {
        this.Save(record, DateTime.UtcNow, log, null);
    }

    public void SaveError(MigrationRecord record, string log, Exception error)
    {
        this.Save(record, null, log, error);
    }

    public void Delete(string name)
    {
        db.Delete<MigrationRecord>(x => x.Name == name);
    }

    /// <summary>
    /// The row that exists keeps the values the library does not use. If the transaction of a new row was rolled back, the row is inserted
    /// again.
    /// </summary>
    private void Save(MigrationRecord record, DateTime? completed, string log, Exception? error)
    {
        record.Name = this.Cut(record.Name, nameof(MigrationRecord.Name));
        record.Description = this.Cut(record.Description, nameof(MigrationRecord.Description));
        record.CompletedDate = completed;
        record.Log = this.Cut(log, nameof(MigrationRecord.Log));
        record.ErrorCode = this.Cut(error?.GetType().Name, nameof(MigrationRecord.ErrorCode));
        record.ErrorMessage = this.Cut(error?.Message, nameof(MigrationRecord.ErrorMessage));
        record.ErrorStackTrace = this.Cut(error?.ToString(), nameof(MigrationRecord.ErrorStackTrace));

        if (record.Id == 0)
        {
            db.Insert(record);
        }
        else
        {
            db.Update(record);
        }
    }

    /// <summary>
    /// Cuts a text to the length of the column in the database, for example 255 in MySQL. An error with a long message has to be saved too, its
    /// whole text is in ErrorStackTrace.
    /// </summary>
    private string? Cut(string? text, string column)
    {
        var length = this.columns.Value.Find(other => string.Equals(other.Name, column, StringComparison.OrdinalIgnoreCase))?.MaxLength;

        if (text == null || length == null || text.Length <= length)
        {
            return text;
        }

        return text.Substring(0, char.IsHighSurrogate(text[length.Value - 1]) ? length.Value - 1 : length.Value);
    }
}
