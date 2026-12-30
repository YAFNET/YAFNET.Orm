# YAFNET.Orm

A small data access library for .NET Framework 4.8.1 and .NET 10: typed queries from lambda expressions, inserts, updates and deletes, tables from classes, schema changes and migrations. It is made for [YAF.NET](https://github.com/YAFNET/YAFNET) and has the features the forum needs, but it does not depend on it.

[![NuGet](https://img.shields.io/nuget/v/YAFNET.Orm.svg)](https://www.nuget.org/packages/YAFNET.Orm)
[![build dotnet](https://github.com/YAFNET/YAFNET.Orm/actions/workflows/build.yml/badge.svg)](https://github.com/YAFNET/YAFNET.Orm/actions/workflows/build.yml)
[![Coverage](https://github.com/YAFNET/YAFNET.Orm/raw/badges/badge_linecoverage.svg)](https://github.com/YAFNET/YAFNET.Orm/actions/workflows/build.yml)

## Packages

Install the package of your database, it brings the core package with it.

| Package | Database | Driver |
|---|---|---|
| [YAFNET.Orm](https://www.nuget.org/packages/YAFNET.Orm) | the core, without a driver | |
| [YAFNET.Orm.SqlServer](https://www.nuget.org/packages/YAFNET.Orm.SqlServer) | SQL Server | Microsoft.Data.SqlClient, on .NET Framework System.Data.SqlClient |
| [YAFNET.Orm.MySql](https://www.nuget.org/packages/YAFNET.Orm.MySql) | MySQL and MariaDB | MySqlConnector |
| [YAFNET.Orm.PostgreSQL](https://www.nuget.org/packages/YAFNET.Orm.PostgreSQL) | PostgreSQL | Npgsql |
| [YAFNET.Orm.Sqlite](https://www.nuget.org/packages/YAFNET.Orm.Sqlite) | SQLite | System.Data.SQLite |
| [YAFNET.Orm.Sqlite.Data](https://www.nuget.org/packages/YAFNET.Orm.Sqlite.Data) | SQLite, only .NET 10 | Microsoft.Data.Sqlite |

```
dotnet add package YAFNET.Orm.Sqlite
```

The namespace is `YAF.Orm`.

## Classes

A class is a table and a property is a column. Attributes describe what the names and types do not say.

```csharp
using YAF.Orm.Attributes;

public class Forum
{
    [AutoIncrement]
    [Alias("ForumID")]
    public int ID { get; set; }

    [Required]
    [StringLength(50)]
    public string Name { get; set; }
}

public class Topic
{
    [AutoIncrement]
    [Alias("TopicID")]
    public int ID { get; set; }

    [References(typeof(Forum))]
    [Index]
    public int ForumID { get; set; }

    [Required]
    [StringLength(100)]
    public string Title { get; set; }

    [Default(0)]
    public int Views { get; set; }

    public DateTime Posted { get; set; }
}
```

`[Required]` can also be the attribute of `System.ComponentModel.DataAnnotations`, then ASP.NET validates the input with it as well.

An index on several columns is an attribute of the class. The order of the properties is the order in the index, and a class can have more than one:

```csharp
[CompositeIndex(nameof(ForumID), nameof(Posted))]
[CompositeIndex(nameof(ForumID), nameof(Title), Unique = true)]
public class Topic
```

It gets the same name as one that a migration creates with `CreateIndex`, so an existing index is found again.

## Connections

A `Database` has the dialect and the connection string. Create it once and keep it.

```csharp
using YAF.Orm;
using YAF.Orm.Sqlite;

var database = new Database(new SqliteDialect(), "Data Source=forum.db");

using var db = database.Open();
```

The other dialects are `SqlServerDialect`, `MySqlDialect` and `PostgreSqlDialect`. `database.Wrap(connection, transaction)` uses a connection that is already open.

## Writing

```csharp
db.CreateTableIfNotExists<Forum>();
db.CreateTableIfNotExists<Topic>();

var forumId = (int)db.Insert(new Forum { Name = "News" }, selectIdentity: true);

db.InsertAll(new[]
{
    new Topic { ForumID = forumId, Title = "Welcome", Posted = DateTime.UtcNow },
    new Topic { ForumID = forumId, Title = "Rules", Posted = DateTime.UtcNow }
});

// only the named columns
db.UpdateOnly(() => new Topic { Title = "Forum rules" }, x => x.Title == "Rules");

// Views = Views + 1
db.UpdateAdd(() => new Topic { Views = 1 }, x => x.ForumID == forumId);

db.Delete<Topic>(x => x.Views == 0);
```

`Update`, `Upsert`, `BulkInsert` and `DeleteById` exist as well.

## Reading

```csharp
var topic = db.Single<Topic>(x => x.Title == "Welcome");

var titles = db.Column<string>(db.From<Topic>().OrderBy(x => x.Title).Select(x => x.Title));

var page = db.SelectMulti<Topic, Forum>(
    db.From<Topic>()
        .Join<Forum>((t, f) => f.ID == t.ForumID)
        .Where<Topic, Forum>((t, f) => t.Views > 0 && f.Name.StartsWith("N"))
        .OrderByDescending(t => t.Posted)
        .Limit(0, 20));

foreach (var (t, f) in page)
{
    Console.WriteLine($"{f.Name}: {t.Title}");
}
```

A projection is read into any class with properties of the same names, and sub-queries are values:

```csharp
// Sql.Outer is a column of the query around it
var topics = db.From<Topic>()
    .Where<Topic, Forum>((t, f) => t.ForumID == Sql.Outer(f.ID))
    .Select(t => Sql.Count(t.ID));

var forums = db.Select<ForumLine>(
    db.From<Forum>().Select(f => new { f.Name, Topics = Sql.Query<int>(topics) }));
```

```csharp
public class ForumLine
{
    public string Name { get; set; }

    public int Topics { get; set; }
}
```

The functions for groups are `Sql.Count`, `Sql.CountDistinct`, `Sql.Sum`, `Sql.Avg`, `Sql.Min` and `Sql.Max`. The average of integers has a fraction in every database, and it is null without a value:

```csharp
var averages = db.Select<(int ForumID, double? Views)>(
    db.From<Topic>().GroupBy(x => x.ForumID).Select(x => new { x.ForumID, Views = Sql.Avg(x.Views) }));
```

Besides `Join` and `LeftJoin` there are `RightJoin`, `FullJoin` and `CrossJoin`. If an entity has no row, `SelectMulti` gives an object with default values and not null, also for the main table. MySQL and MariaDB have no FULL JOIN, there `FullJoin` throws a `NotSupportedException`. SQLite has RIGHT and FULL JOIN since version 3.39, the drivers of both packages bring a newer one.

`Union` adds the rows of another query and leaves out equal rows, `UnionAll` keeps them. After them only the order, the paging and more unions can follow:

```csharp
var ids = db.Column<int>(
    db.From<Topic>().Where(x => x.Views > 100).Select(x => x.ID)
        .Union(db.From<Topic>().Where(x => x.Title.StartsWith("N")).Select(x => x.ID))
        .OrderBy(x => x.ID)
        .Take(10));
```

Several unions are done from left to right. A query that has unions itself is added as a whole, as if it had parentheses.

SQL as a text works too, the values are always parameters:

```csharp
var count = db.Scalar<int>("SELECT COUNT(*) FROM Topic WHERE Views > @views", new { views = 0 });
```

In a whole statement the parameters keep their names, so `EXEC name @id = @id` works. In a part of a query, like the text of `Where`, they get numbers.

Every method has an asynchronous version, for example `SelectAsync`, with a `CancellationToken`.

Two things are different from C#, because the database calculates them:

- A condition with `!=` does not find rows with NULL in the column: `x.Name != "a"` needs `|| x.Name == null` for them.
- SQL Server keeps only 6 decimal places if a product or a quotient of decimals could have more than 38 digits, and two columns with the usual type for a decimal can. A smaller type has room for more: `[ColumnType(DatabaseKind.SqlServer, "DECIMAL(18,6)")]`.

## Transactions

```csharp
using (var transaction = db.BeginTransaction())
{
    db.Insert(new Forum { Name = "Support" });

    transaction.Commit();
}
```

## Schema and migrations

There are methods for tables, columns, keys, indexes and views, and `GetSchemaDiff` compares the classes with the database. A migration runs once, in its own transaction, and is saved in the table `Migration`:

```csharp
using YAF.Orm.Migrations;

var result = new Migrator(database, typeof(Migration1)).Run();
```

```csharp
[Description("Topics can be locked")]
public class Migration1 : MigrationBase
{
    public override void Up()
    {
        this.Db.Execute("ALTER TABLE Topic ADD IsLocked int NULL");
    }
}
```

## Names of tables

A `NamingStrategy` changes the names of tables, columns and indexes, for example to add a prefix:

```csharp
var options = new DialectOptions { Naming = new PrefixNaming() };
var prefixed = new Database(new SqliteDialect(options), "Data Source=prefixed.db");
```

```csharp
public class PrefixNaming : NamingStrategy
{
    public override string GetTableName(string name) => "yaf_" + name;

    public override string GetIndexName(string modelName, string columnName, bool isUnique)
        => "yaf_" + base.GetIndexName(modelName, columnName, isUnique);
}
```

In SQLite and PostgreSQL the name of an index belongs to the whole database or schema. Without the second method the same classes with another prefix could not have their indexes there.

## Dates

Dates are stored in UTC: a local `DateTime` is converted, one without a kind is taken as UTC, and what is read has the kind UTC. For a database with local dates the values can be stored as they are, then nothing is converted and a date that is read has no kind:

```csharp
var local = new Database(new SqliteDialect(new DialectOptions { DateStyle = DateStyle.AsGiven }), "Data Source=local.db");
```

SQLite stores a date as text with a `Z` at the end, and the texts do not have the order of the dates: `10:00:00Z` comes after `10:00:00.5Z`. The queries take the `Z` away to compare and sort dates. A comparison with a value still uses the index of the column. A large table that is often sorted by a date needs an index of its own for it:

```csharp
db.Execute("CREATE INDEX idx_topic_posted_order ON Topic (RTRIM(Posted, 'Z'))");
```

SQL that is written as text, also in `OrderBy("Posted")`, is not changed. It needs the `RTRIM` itself.

A `TimeSpan` is stored as its ticks, in a column for a `long`.

## Watching the commands

`Database` has the callbacks `BeforeExecute`, `AfterExecute` and `AfterOpen`. `OnUnusedColumn` reports a column of a result that no property of the class takes, so its value would be lost. That is usually a wrong name in a projection, a test can throw there:

```csharp
var strict = new Database(new SqliteDialect(), "Data Source=forum.db")
{
    OnUnusedColumn = column => throw new InvalidOperationException(column.ToString())
};
```

The library also writes an activity for each command, for OpenTelemetry its source is `Database.ActivitySourceName`.

## What it does not do

There is no change tracking, no lazy loading and no `IQueryable` provider.

## Build and test

```
dotnet build
dotnet test tests/YAFNET.Orm.Tests
dotnet test tests/YAFNET.Orm.DatabaseTests
```

`YAFNET.Orm.Tests` only needs SQLite. `YAFNET.Orm.DatabaseTests` starts SQL Server, MySQL, MariaDB and PostgreSQL in Docker containers and skips a database it can't start. The .NET Framework tests need Windows.

The benchmarks compare the library with plain ADO.NET, Dapper and EF Core:

```
dotnet run -c Release -f net10.0 --project benchmarks/YAFNET.Orm.Benchmarks -- --filter '*'
```

## License

[Apache License 2.0](https://github.com/YAFNET/YAFNET.Orm/blob/master/LICENSE.md), see also the [NOTICE](https://github.com/YAFNET/YAFNET.Orm/blob/master/NOTICE) file
