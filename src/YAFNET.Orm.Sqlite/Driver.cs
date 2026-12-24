// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

#if MICROSOFT_DATA_SQLITE
global using DriverConnection = Microsoft.Data.Sqlite.SqliteConnection;
global using DriverReader = Microsoft.Data.Sqlite.SqliteDataReader;
#else
global using DriverConnection = System.Data.SQLite.SQLiteConnection;
global using DriverReader = System.Data.SQLite.SQLiteDataReader;
#endif
