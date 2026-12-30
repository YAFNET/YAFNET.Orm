// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

#if NET481
global using DriverBulkCopy = System.Data.SqlClient.SqlBulkCopy;
global using DriverBulkCopyOptions = System.Data.SqlClient.SqlBulkCopyOptions;
global using DriverConnection = System.Data.SqlClient.SqlConnection;
global using DriverError = System.Data.SqlClient.SqlError;
global using DriverException = System.Data.SqlClient.SqlException;
global using DriverParameter = System.Data.SqlClient.SqlParameter;
global using DriverTransaction = System.Data.SqlClient.SqlTransaction;
#else
global using DriverBulkCopy = Microsoft.Data.SqlClient.SqlBulkCopy;
global using DriverBulkCopyOptions = Microsoft.Data.SqlClient.SqlBulkCopyOptions;
global using DriverConnection = Microsoft.Data.SqlClient.SqlConnection;
global using DriverError = Microsoft.Data.SqlClient.SqlError;
global using DriverException = Microsoft.Data.SqlClient.SqlException;
global using DriverParameter = Microsoft.Data.SqlClient.SqlParameter;
global using DriverTransaction = Microsoft.Data.SqlClient.SqlTransaction;
#endif
