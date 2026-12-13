# QikLog.Extensions.Logging

Sends `ILogger` lines to a [QikLog](https://www.qiklog.com) log link. No account or key.

```csharp
builder.Logging.AddQikLog("https://qiklog.com/l/k7mq2x9d4fab");
```

Choose what to send under `Logging:QikLog:LogLevel`, without changing your other logs:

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

A `CorrelationId` in the log scope travels with each line, so one request can be followed
from browser to server to database. See [Trace a request](https://qiklog.com/docs/tracing/).

- Anyone with the link can read the lines. Use it while debugging and do not log secrets.
- Lines are sent in the background and never slow down or break your app. There is no retry:
  a line that cannot be sent is dropped, and the first problem is written to stderr.
- A link holds 500 lines of up to 2,048 characters. Longer lines are shortened. Sending
  stops when the link is full or expired.
