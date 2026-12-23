// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

#if NET481
global using DriverConnection = System.Data.SqlClient.SqlConnection;
global using DriverError = System.Data.SqlClient.SqlError;
global using DriverException = System.Data.SqlClient.SqlException;
global using DriverParameter = System.Data.SqlClient.SqlParameter;
#else
global using DriverConnection = Microsoft.Data.SqlClient.SqlConnection;
global using DriverError = Microsoft.Data.SqlClient.SqlError;
global using DriverException = Microsoft.Data.SqlClient.SqlException;
global using DriverParameter = Microsoft.Data.SqlClient.SqlParameter;
#endif
