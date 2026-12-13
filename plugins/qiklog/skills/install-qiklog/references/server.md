# Server

Sends the app's log lines to the link and puts the request's ID on each one. Use the
Serilog section if the app calls `UseSerilog` or `AddSerilog`. Otherwise use `ILogger`.

## 1. Add the package

| App logs with | Package | Needs |
|---------------|---------|-------|
| `ILogger` | `QikLog.Extensions.Logging` | 0.1.0 or later |
| Serilog | `QikLog.Serilog` | Later than 0.1.0, which cannot send to a log link |

See what nuget.org has:

```bash
curl -s https://api.nuget.org/v3-flatcontainer/qiklog.extensions.logging/index.json
curl -s https://api.nuget.org/v3-flatcontainer/qiklog.serilog/index.json
```

If a version that fits is listed, run `dotnet add package` with it and go to step 2.

### If it is not on nuget.org yet

Tell the person, and ask before you go on: this builds QikLog's public source on their
machine, and other machines and CI cannot restore the package until it is published.

Clone outside the project, in a temporary folder. For Serilog, use `QikLog.Serilog` in place
of `QikLog.Extensions.Logging`:

```bash
git clone --depth 1 https://github.com/qiklog-com/qiklog "$TMP_DIR/qiklog"
dotnet pack "$TMP_DIR/qiklog/src/QikLog.Extensions.Logging" -c Release \
  -p:Version=0.1.1-local -o "$HOME/.qiklog/packages"
```

The `-local` version keeps this build apart from the published ones. Add the folder as a
package source for this solution, then install:

```bash
dotnet new nugetconfig   # only if the solution has no nuget.config
dotnet nuget add source "$HOME/.qiklog/packages" --name qiklog-local --configfile nuget.config
dotnet add package QikLog.Extensions.Logging --version 0.1.1-local
```

If `nuget.config` uses package source mapping, map `QikLog.*` to `qiklog-local`.

## 2. Store the link

From the web project's folder, with the real link:

```bash
dotnet user-secrets init
dotnet user-secrets set "QikLog:Link" "https://qiklog.com/l/k7mq2x9d4fab"
```

User secrets load only in the `Development` environment. Anywhere else, set the environment
variable `QikLog__Link`.

## 3. ILogger

In `Program.cs`, before `builder.Build()`:

```csharp
var qikLogLink = builder.Configuration["QikLog:Link"];
if (!string.IsNullOrWhiteSpace(qikLogLink))
    builder.Logging.AddQikLog(qikLogLink);
```

If the app calls `builder.Logging.ClearProviders()`, put this after it.

Choose what is sent, in `appsettings.json`. This changes nothing in the app's other logs:

```json
{
  "Logging": {
    "QikLog": {
      "LogLevel": {
        "Default": "Information",
        "Microsoft": "Warning"
      }
    }
  }
}
```

Merge it into the `Logging` section that is there. Then add this first, right after
`builder.Build()`, before any other middleware:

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

## 4. Serilog

Add to the configuration the app already has. Keep its other sinks and levels:

```csharp
builder.Host.UseSerilog((context, config) =>
{
    // ...what the app already sets...
    config.Enrich.FromLogContext();

    var qikLogLink = context.Configuration["QikLog:Link"];
    if (!string.IsNullOrWhiteSpace(qikLogLink))
        config.WriteTo.QikLog(qikLogLink);
});
```

If the app builds `Log.Logger` itself, add the same calls there. Levels set on the logger
apply to every sink, so do not raise or lower them just for QikLog.

Then add this first, right after `builder.Build()`. It needs `using Serilog.Context;`:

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

## Good to know

- The ID comes from the browser, so anyone can send any value. Use it to find lines, never
  to decide what someone may do.
- Lines go out in the background. If QikLog cannot be reached, the app carries on and the
  lines are dropped.
- If the app already has an ID under another name, keep its middleware and add the value as
  `CorrelationId` too.

## Check only this part

```bash
curl -H "x-correlation-id: install-check-1" http://localhost:5000/
curl "LINK/raw?last=20"
```

Use the app's own port and a page that logs something.
