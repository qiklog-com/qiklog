---
title: Serilog
description: One-line Serilog sink that POSTs to QikLog ingest.
order: 8
---

Ship logs from a .NET app with one line after the package reference. The sink
POSTs to the same `POST /v1/logs` contract as `qiklog send` and the try-it-now curl.

## Install

```bash
dotnet add package QikLog.Serilog
```

Until the package is on nuget.org, pack from this repo:

```bash
make pack-serilog
dotnet add package QikLog.Serilog --source artifacts/nuget
```

## One line

```csharp
using Serilog;

Log.Logger = new LoggerConfiguration()
    .WriteTo.QikLog("https://api.qiklog.com", apiKey, "demo")
    .CreateLogger();

Log.Information("hello from serilog");
```

`apiKey` is sent as `Authorization: Bearer`. `source` is the QikLog stream name
(use `demo` to see lines on the landing live panel and `/tail/demo`).

Events flush in batches of 50 or every 2 seconds, then each event is posted as
its own `POST /v1/logs`. On ingest failure (4xx, 5xx, or network error) the
event is written to Serilog SelfLog and **dropped** — no retry, backoff, or
re-queue. Do not treat this sink as a delivery guarantee.

```csharp
Serilog.Debugging.SelfLog.Enable(Console.Error);
```

## Send to a log link

No account or key, just the [link](/docs/log-links/):

```csharp
Log.Logger = new LoggerConfiguration()
    .Enrich.FromLogContext()
    .WriteTo.QikLog("https://qiklog.com/l/k7mq2x9d4fab")
    .CreateLogger();
```

Anyone with the link can read these lines, so use it while debugging. Lines over 2,048
characters are shortened, and the sink stops when the link is full or expired. This is
newer than version 0.1.0. A `CorrelationId` property is kept with the line, which is how
[tracing a request](/docs/tracing/) works.

## Next steps

- [Ingest API](/docs/ingest-api/) — JSON fields and status codes
- [API keys](/docs/api-keys/) — mint a Bearer key
- [Live tail](/docs/live-tail/) — watch the source in the browser
- [CLI](/docs/cli/) — send and watch from a terminal
