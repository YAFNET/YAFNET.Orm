// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Data.Common;
#if !NET481
using System.Diagnostics;
#endif

namespace YAF.Orm.Execution;

/// <summary>
/// The activity of a command for OpenTelemetry. The class does nothing on .NET Framework, or if nobody listens.
/// </summary>
internal readonly struct CommandActivity : IDisposable
{
#if NET481

    public static CommandActivity Start(Dialect dialect, DbCommand command)
    {
        return default;
    }

    public void SetError(Exception exception)
    {
        // there is no activity on .NET Framework
    }

    public void Dispose()
    {
    }

#else

    private static readonly ActivitySource Source = new(
        Database.ActivitySourceName,
        typeof(CommandActivity).Assembly.GetName().Version?.ToString());

    private readonly Activity? activity;

    private CommandActivity(Activity? activity)
    {
        this.activity = activity;
    }

    /// <summary>
    /// Starts an activity with the names of the semantic conventions for databases. The values of the parameters are not in it.
    /// </summary>
    public static CommandActivity Start(Dialect dialect, DbCommand command)
    {
        if (!Source.HasListeners())
        {
            return default;
        }

        var system = GetSystemName(dialect.Kind);
        var activity = Source.StartActivity(system, ActivityKind.Client);
        activity?.SetTag("db.system.name", system);
        activity?.SetTag("db.query.text", command.CommandText);

        return new CommandActivity(activity);
    }

    public void SetError(Exception exception)
    {
        this.activity?.SetTag("error.type", exception.GetType().FullName);
        this.activity?.SetStatus(ActivityStatusCode.Error, exception.Message);
    }

    public void Dispose()
    {
        this.activity?.Dispose();
    }

    private static string GetSystemName(DatabaseKind kind)
    {
        return kind switch
        {
            DatabaseKind.SqlServer => "microsoft.sql_server",
            DatabaseKind.MySql => "mysql",
            DatabaseKind.PostgreSql => "postgresql",
            _ => "sqlite"
        };
    }

#endif
}
