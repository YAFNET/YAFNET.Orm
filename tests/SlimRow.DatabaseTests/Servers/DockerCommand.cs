// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;

namespace SlimRow.Tests;

/// <summary>
/// Runs the command line of Docker.
/// </summary>
internal static class DockerCommand
{
    private static readonly Lazy<string?> Problem = new(FindProblem);

    /// <summary>
    /// Gets the reason why no container can be started, or null.
    /// </summary>
    public static string? Unavailable => Problem.Value;

    /// <summary>
    /// Runs a command and returns its output.
    /// </summary>
    /// <param name="arguments">The arguments, none of them needs quotes.</param>
    /// <param name="secrets">Environment variables of the command, so that they are not visible in its arguments.</param>
    public static string Run(string arguments, IReadOnlyDictionary<string, string>? secrets = null)
    {
        var start = new ProcessStartInfo("docker", arguments)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        foreach (var secret in secrets ?? new Dictionary<string, string>())
        {
            start.Environment[secret.Key] = secret.Value;
        }

        using var process = Process.Start(start)!;
        var error = process.StandardError.ReadToEndAsync();
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();

        return process.ExitCode == 0
            ? output.Trim()
            : throw new InvalidOperationException($"docker {arguments} failed: {error.Result.Trim()}");
    }

    private static string? FindProblem()
    {
        try
        {
            var system = Run("version --format {{.Server.Os}}");

            return system == "linux" ? null : $"Docker runs containers for {system}, the images need Linux.";
        }
        catch (Win32Exception)
        {
            return "Docker is not installed.";
        }
        catch (InvalidOperationException exception)
        {
            return "Docker is not running. " + exception.Message;
        }
    }
}
