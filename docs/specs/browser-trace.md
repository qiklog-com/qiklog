# Spec: trace a request from browser to server to database

Written 2026-12-12. Asked for by Jamey, ahead of slice order. Builds the JavaScript client
from slice 9 and the "a log link is all you need" part of slice 4, for Serilog and `ILogger`.

## Problem

A click fails. The browser knows which request failed, the server has the log lines, and
the database ran the SQL, but nothing says which of those belong together.

## Scope

One ID per request, carried in the `x-correlation-id` header and shown on every line.

- **Browser.** A script tag that wraps `fetch` and `XMLHttpRequest`, adds the header, and
  sends one line per request to a log link: `GET /api/cart 500 43ms`.
- **Server.** Middleware the app pastes in (documented, not a package) puts the header in
  the Serilog log context or the `ILogger` scope. `WriteTo.QikLog(link)` and
  `builder.Logging.AddQikLog(link)` send lines to a log link.
- **Database.** EF Core logs its SQL inside the same request, so those lines carry the same
  ID with no extra code.
- **QikLog.** Log links accept and store the ID. The live tail shows it and filters by it.
  `/raw` and `/lines` filter with `?correlation=`.

## Out of scope

- OpenTelemetry. It records spans, which need a trace viewer, and SPEC.md parks it.
- The ID inside the database itself (a SQL comment or session setting). It makes each
  query's text unique, which defeats prepared statements.
- An ASP.NET Core middleware package, sending with an API key from `ILogger`, batching and
  retries (slice 4).
- Uncaught browser errors, console capture, publishing to npm or NuGet (ask).

## Rules

1. The ID is a ULID, one per request. It sorts by time, and at 128 bits it can become an
   OpenTelemetry trace ID later. QikLog accepts any ID of 1 to 64 characters from
   `A-Z a-z 0-9 . _ - :`, so apps that already have one can keep it. Anything else is
   ignored and the line is still stored.
2. It is stored as the property `CorrelationId`. No database migration.
3. The header goes to the page's own origin, and to other origins only when listed. A
   custom header makes a cross-origin call need a CORS preflight, and would break calls to
   third parties that do not allow it.
4. A request that already has the header keeps its value.
5. The client never logs query strings, fragments, headers, bodies or other origins' calls.
   It does log the path, and a log link is readable by anyone who has it. Without a link,
   the client only adds the header.
6. The client never changes what the page's own request does or returns. If QikLog is down,
   the page does not notice. It stops sending when the link is full, expired or unknown.
7. Sending to QikLog uses a request that needs no preflight, so the ID travels in the query
   there. Servers can send it as a header.

## Conditions of Satisfaction

1. Same-origin `fetch` and XHR calls carry a valid ULID, different for each request.
2. Unlisted cross-origin calls are untouched. Listed ones carry the header.
3. An existing header value is kept and used in the log line.
4. The page's own headers, body, method, result and errors are unchanged.
5. The log line has method, path, status and time, and no query string.
6. A link stores the ID from the query or the header, and a malformed one is ignored.
7. `/raw` and `/lines` filter by ID. `/raw` shows the ID only on lines that have one.
8. Live viewers receive the ID. The tail filters to one request and back.
9. The Serilog sink takes only a link, keeps multi-line SQL as one line, shortens lines over
   the limit, and stops when the link is gone.
10. `AddQikLog` takes only a link, sends in order in the background, reads `CorrelationId`
    from the scope, has its own log levels, never holds up the app, and says once on stderr
    when something goes wrong.
11. A sample app shows browser, server and SQL lines under one ID.
