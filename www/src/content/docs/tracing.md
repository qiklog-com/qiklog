---
title: Trace a request
description: Follow one request from the browser to your server to the database, under one ID.
order: 7
---

A button fails. Which server lines belong to that click, and which SQL did it run? Give each request an ID in the browser, carry it through your server, and read every line that has it.

```text
ERROR POST /api/checkout 500 116ms                         browser
INFO  Executed DbCommand (3ms) SELECT COUNT(*) FROM ...    database
ERROR POST /api/checkout threw                             server
      InvalidOperationException: cart was null
```

To have Claude make these changes for you, use the [install skill](/skill/).

All three carry the same `x-correlation-id`, a [ULID](https://github.com/ulid/spec) made for that one request. You need a [log link](/docs/log-links/) and an ASP.NET Core app.

## 1. Browser

Put this before your other scripts, with your own link:

```html
<script src="https://qiklog.com/browser/0.1/qiklog.js"
        data-qiklog="https://qiklog.com/l/k7mq2x9d4fab"></script>
```

Every `fetch` and `XMLHttpRequest` to your own site now has the header, and sends one line to the link when it finishes: method, path, status and time. A request that already has an `x-correlation-id` keeps it.

To add your own line:

```javascript
qiklog.log("cart was empty", { level: "warn" });
```

Leave `data-qiklog` empty to add the header and log nothing.

### If your API is on another origin

Name it, or it is left alone:

```html
<script src="https://qiklog.com/browser/0.1/qiklog.js"
        data-qiklog="https://qiklog.com/l/k7mq2x9d4fab"
        data-origins="https://api.example.com"></script>
```

A custom header makes the browser ask your API for permission first (a CORS preflight). Allow the header there, or the calls will fail:

```csharp
policy.WithOrigins("https://www.example.com")
      .WithHeaders("content-type", "x-correlation-id");
```

If your site has a Content Security Policy, add `https://qiklog.com` to `script-src` and `connect-src`.

## 2. Server

Send your server's lines to the same link. Use the half that matches how your app logs.

### With ILogger

This is what an ASP.NET Core app uses unless you changed it.

```bash
dotnet add package QikLog.Extensions.Logging
```

```csharp
builder.Logging.AddQikLog("https://qiklog.com/l/k7mq2x9d4fab");
```

Choose what goes to the link in `appsettings.json`. Your other logs stay as they are:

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

Then put the ID on every line written during the request. Add this first, right after `builder.Build()`, before any other middleware:

```csharp
app.Use(async (context, next) =>
{
    var id = context.Request.Headers["x-correlation-id"].ToString();
    if (id.Length is 0 or > 64)
    {
        await next();
        return;
    }

    using (app.Logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = id }))
    {
        try
        {
            await next();
        }
        catch (Exception ex)
        {
            // ASP.NET Core logs this too, but after the ID is gone.
            app.Logger.LogError(ex, "{Method} {Path} threw", context.Request.Method, context.Request.Path.Value);
            throw;
        }
    }
});
```

### With Serilog

```csharp
builder.Host.UseSerilog((context, config) => config
    .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
    .MinimumLevel.Override("Microsoft.EntityFrameworkCore.Database.Command", LogEventLevel.Information)
    .Enrich.FromLogContext()
    .WriteTo.QikLog("https://qiklog.com/l/k7mq2x9d4fab"));
```

`WriteTo.QikLog(link)` needs version 0.2.0 or later of [`QikLog.Serilog`](/docs/serilog/).

Then put the ID on every line written during the request. Add this first, right after `builder.Build()`:

```csharp
app.Use(async (context, next) =>
{
    var id = context.Request.Headers["x-correlation-id"].ToString();
    if (id.Length is 0 or > 64)
    {
        await next();
        return;
    }

    using (LogContext.PushProperty("CorrelationId", id))
    {
        try
        {
            await next();
        }
        catch (Exception ex)
        {
            // ASP.NET Core logs this too, but after the ID is gone.
            app.Logger.LogError(ex, "{Method} {Path} threw", context.Request.Method, context.Request.Path.Value);
            throw;
        }
    }
});
```

The ID comes from the browser, so anyone can send any value. Use it to find lines, never to decide what someone may do.

## 3. Database

Nothing to add. EF Core logs each SQL command while it handles the request, so those lines carry the ID. The `Microsoft.EntityFrameworkCore.Database.Command` level above is what turns them on. EF Core shows parameter values as `?` unless you call `EnableSensitiveDataLogging`, so leave that off.

With Dapper or plain ADO.NET there is no such line. Log one yourself next to the query.

## Read one request

In the live tail, every line that shares an ID folds into one card. Its header reads like `GET /api/cart/1 200 74ms 4 lines`, taken from the browser's line for that request.

- Click the header to open or close the card. Failed requests are red and start open, with their SQL and stack trace showing.
- Each line has a **browser**, **server** or **sql** badge, its time into the request, and a bar that shows when it ran.
- **Copy** puts the whole request on your clipboard as text, ready to paste into an issue or a chat.
- Click the colored ID to keep only that request. **Show all lines** goes back.

Turn off **Group requests** to see plain lines in arrival order.

From a terminal or a coding agent:

```bash
curl "https://qiklog.com/l/k7mq2x9d4fab/raw?correlation=01M9PRF4KAYG6001W588KX8JCZ"
```

Lines are listed in the order QikLog received them. The browser and the server send separately, so the browser's line can land before the server's.

## Other languages

Send the header, or the `correlation` query value, with the line:

```bash
curl https://qiklog.com/l/k7mq2x9d4fab -H "x-correlation-id: $ID" -d "charging card"
```

An ID is 1 to 64 letters, digits, dots, dashes, underscores or colons, so ASP.NET request IDs work as they are. The line is still stored if the ID is not valid, just without it.

## Before you use it

- **Anyone with the link can read the lines, and the link is in your page's source.** Use it while you debug, not on a live site. Query strings, headers and bodies are never sent, but paths are, so look out for paths that hold a secret such as `/reset/abc123`. SQL and exception messages from your server go to the link too.
- **A link holds 500 lines.** Each request uses one from the browser plus whatever your server logs. When the link is full or expired, the script stops sending and your page carries on.

## Next steps

- [Log links](/docs/log-links/): limits and status codes
- [Serilog](/docs/serilog/): send lines to your own account with a key
