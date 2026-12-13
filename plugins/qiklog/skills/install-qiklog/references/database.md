# Database

Nothing is installed in the database. EF Core already logs each SQL command while it handles
the request, so the server part carries those lines to the link with the same ID. This works
for every EF Core provider, including SQL Server and Azure SQL.

Do the server part first.

## With ILogger

Add one level to the `QikLog` section in `appsettings.json`. SQL goes to the link and the
app's other logs stay as they are:

```json
{
  "Logging": {
    "QikLog": {
      "LogLevel": {
        "Default": "Information",
        "Microsoft": "Warning",
        "Microsoft.EntityFrameworkCore.Database.Command": "Information"
      }
    }
  }
}
```

## With Serilog

```csharp
config.MinimumLevel.Override("Microsoft.EntityFrameworkCore.Database.Command", LogEventLevel.Information);
```

It needs `using Serilog.Events;`. This turns SQL on for the app's other sinks too, so put it
inside the `if` that checks for the link, and tell the person.

## Keep data out of it

- EF Core shows parameter values as `?`. `EnableSensitiveDataLogging` turns that off. If the
  app already calls it, tell the person that values will reach the link, and ask before you
  go on.
- Values written into the SQL text itself, such as string-built `FromSqlRaw`, are shown.
- A database error can quote data, such as the value that broke a unique index.

## No SQL lines?

- The context may use its own logger. Look for `UseLoggerFactory` or `LogTo` where the
  `DbContext` is set up.
- A context made with `new`, not from dependency injection, does not use the app's logging
  unless it is given the app's `ILoggerFactory`.
- The request may not have run a query, or the answer came from a cache.

## Dapper or plain ADO.NET

There is no such line to send, so write one next to the query. Log the SQL text with its
parameter names, never the values:

```csharp
var started = Stopwatch.GetTimestamp();
var rows = await connection.QueryAsync<Order>(sql, new { customerId });
logger.LogInformation("SQL ({Elapsed:0}ms) {Sql}", Stopwatch.GetElapsedTime(started).TotalMilliseconds, sql);
```

It needs `using System.Diagnostics;`. If the app sends every query through one helper, add
it there. Otherwise add it only to the queries the person is debugging.
