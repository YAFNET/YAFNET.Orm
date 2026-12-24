// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

namespace YAF.Orm.Tests;

/// <summary>
/// What is needed to start a database server and to create a database.
/// </summary>
/// <param name="Name">The name of the server.</param>
/// <param name="Variable">The environment variable for the connection string of a server that runs already.</param>
/// <param name="Image">The image.</param>
/// <param name="Port">The port in the container.</param>
/// <param name="PasswordVariable">The variable of the container for the password.</param>
/// <param name="Options">Other options for docker run.</param>
/// <param name="ConnectionString">The connection string: {0} is the port, {1} the password.</param>
/// <param name="CreateDatabase">The SQL that creates the database {0}.</param>
/// <param name="DropDatabase">The SQL that deletes the database {0}.</param>
internal sealed record ServerImage(
    string Name,
    string Variable,
    string Image,
    int Port,
    string PasswordVariable,
    string Options,
    string ConnectionString,
    string CreateDatabase,
    string DropDatabase);
