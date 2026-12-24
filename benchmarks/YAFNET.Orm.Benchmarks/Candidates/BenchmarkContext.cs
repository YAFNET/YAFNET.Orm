// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

#if !NET481

using System;
using System.Data.Common;

using Microsoft.EntityFrameworkCore;

using YAF.Orm.Sqlite;

namespace YAF.Orm.Benchmarks;

/// <summary>
/// The tables for EF Core. The values are stored in the same way as by the library.
/// </summary>
public sealed class BenchmarkContext(DbContextOptions options) : DbContext(options)
{
    public DbSet<Message> Messages => this.Set<Message>();

    public DbSet<Topic> Topics => this.Set<Topic>();

    public DbSet<Member> Members => this.Set<Member>();

    public DbSet<Profile> Profiles => this.Set<Profile>();

    public static BenchmarkContext Create(DbConnection connection, bool isSqlite)
    {
        var builder = new DbContextOptionsBuilder().UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking);

        return new BenchmarkContext((isSqlite ? builder.UseSqlite(connection) : builder.UseSqlServer(connection)).Options);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Message>().ToTable(nameof(Message));
        modelBuilder.Entity<Topic>().ToTable(nameof(Topic));
        modelBuilder.Entity<Member>().ToTable(nameof(Member));
        modelBuilder.Entity<Profile>().ToTable(nameof(Profile));
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        if (this.Database.IsSqlite())
        {
            configurationBuilder.Properties<DateTime>().HaveConversion<SqliteDateConverter>();
            configurationBuilder.Properties<Guid>().HaveConversion<SqliteGuidConverter>();
        }
        else
        {
            configurationBuilder.Properties<DateTime>().HaveConversion<ServerDateConverter>().HaveColumnType("datetime");
        }
    }

    private sealed class SqliteDateConverter() : Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateTime, string>(
        value => SqliteDate.Format(value),
        value => SqliteDate.Parse(value));

    private sealed class SqliteGuidConverter() : Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<Guid, byte[]>(
        value => value.ToByteArray(),
        value => new Guid(value));

    private sealed class ServerDateConverter() : Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateTime, DateTime>(
        value => value,
        value => DateTime.SpecifyKind(value, DateTimeKind.Utc));
}

#endif
