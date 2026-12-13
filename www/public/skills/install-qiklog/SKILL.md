---
name: install-qiklog
description: Installs QikLog live logging in an ASP.NET Core app, on the server (ILogger or Serilog), in the browser (a script tag) and for the database (EF Core SQL), with one x-correlation-id per request. Use when someone asks to add, install, set up or remove QikLog, send .NET logs to a log link, or trace a request from browser to server to database.
compatibility: The server part needs .NET 9 or later. Needs network access to qiklog.com and nuget.org.
metadata:
  version: "1.0.1"
---

# Install QikLog

QikLog shows an app's log lines live at one address, called a log link. This skill adds it
in up to three places, so one request can be read from the click to the SQL:

| Part | What it adds | Guide |
|------|--------------|-------|
| Server | Sends `ILogger` or Serilog lines to the link | [references/server.md](references/server.md) |
| Browser | Gives each request an `x-correlation-id` and logs it | [references/browser.md](references/browser.md) |
| Database | Sends the SQL that EF Core runs | [references/database.md](references/database.md) |

## Rules

- **Anyone with the link can read the lines.** It is for debugging. Turn it on in
  development only, unless the person asks for more after you have told them this.
- Do not commit the link. Keep it in user secrets or an environment variable, and have the
  app do nothing when it is not set.
- Do not turn on `EnableSensitiveDataLogging`, and do not log passwords, tokens, request
  bodies or customer data.
- Do not change existing log providers, levels or middleware beyond what the guides say.
- Follow the project's own rules. If they require approval for new packages, ask first.

## Steps

1. **Look at the app.** Find the web project, its .NET version, whether it uses Serilog or
   plain `ILogger`, where the HTML comes from, whether the API is on another origin, and how
   it reaches its database. Note any `x-correlation-id` middleware it already has: reuse it.
2. **Agree on the parts.** Do the ones the person named. If they named none, do every part
   the app has, and say which you are skipping and why. The database part needs the server
   part.
3. **Get a link.** Use theirs if they have one. Otherwise create one, with no account:

   ```bash
   curl -X POST https://qiklog.com/l
   ```

   Use the `url` value from the reply. A link lasts 24 hours and holds 500 lines.
4. **Make the changes.** Read the guide for each part before you edit. Do the server first.
5. **Check it.** Build, run the app and make one request that touches the database. Then
   read the lines back, where `LINK` is the link's address:

   ```bash
   curl "LINK/raw?last=20"
   ```

   Look for a line from each part you installed. Lines with an ID end in
   `correlation=<id>`, and `LINK/raw?correlation=<id>` shows only that request. If no line
   ends that way, the QikLog service may not store IDs yet. Say so. Do not work around it.
6. **Report.** Give the link, the files you changed, what you saw in step 5, and anything
   you could not check. Say how to turn it off: remove the `QikLog:Link` setting.

If you cannot open the project's files or run commands, ask for the files you need
(`Program.cs`, the `.csproj`, `appsettings.json`, the main HTML page), give back the edited
versions, and tell the person how to do step 5. Do not say that it works.

## Remove it

Undo what the guides add: the package, the `AddQikLog` or `WriteTo.QikLog` call, the
middleware, the `Logging:QikLog` levels, the script tag and the `QikLog:Link` setting. Keep
the middleware if something else uses the ID.
