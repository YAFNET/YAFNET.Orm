// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;

using NUnit.Framework;

namespace SlimRow.Tests;

/// <summary>
/// Removes the containers and databases after the last test.
/// </summary>
[SetUpFixture]
public class ServerCleanup
{
    [OneTimeTearDown]
    public void StopServers()
    {
        var errors = new List<Exception>();

        foreach (var driver in Drivers.All)
        {
            try
            {
                driver.Stop();
            }
            catch (Exception exception)
            {
                errors.Add(exception);
            }
        }

        if (errors.Count > 0)
        {
            throw new AggregateException("Not every server could be cleaned up.", errors);
        }
    }
}
