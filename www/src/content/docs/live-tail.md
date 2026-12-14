---
title: Live tail
description: Watch logs stream in the browser with the Blazor dashboard.
order: 5
---

The dashboard is where you **watch** logs in real time.

## Open a tail

URL pattern:

```text
/tail/{source}
```

**Example:** [app.qiklog.com/tail/demo](https://app.qiklog.com/tail/demo)

Marketing landing scene 3 embeds the same panel at `/embed/tail/{source}` (minimal chrome, iframe-friendly).

A log link has the same compact view at `/embed/l/{id}`. Both embed pages take two optional query parameters:

- `?theme=light` or `?theme=dark` matches the page around the iframe. Leave it off for the default look.
- `?correlation=<id>` shows only the lines of one request (its `x-correlation-id`).

Only approved sites can put these pages in an iframe.

Replace `demo` with whatever `source` name you use when ingesting.

## What you see

- **Timestamp** — when the event occurred (or when the server received it)
- **Level** — color-coded severity
- **Message** — the log body
- **Status badge** — SignalR connection state (`connected`, `reconnecting`, etc.)
- **Auto-scroll** — follows new lines (toggle off to freeze the viewport)
- **Clear** — empties the on-screen buffer (does not delete stored history)
- **Group requests** — folds lines that share an `x-correlation-id` into one card per request, with SQL and stack traces highlighted. See [Tracing](/docs/tracing/#read-one-request).

The on-screen buffer keeps the most recent **500** lines. Older lines drop from the view but remain in Postgres.

Turn on **History** (default on) to preload the latest stored rows for that source from `GET /v1/sources/{source}/logs` before live SignalR events arrive.

## How it works

The web app connects to the API SignalR hub and joins group `source:{name}`. Every successful `POST /v1/logs` for that source is pushed to your browser immediately.

## Tail and authentication

Sign in to watch your own sources. Only you and your organization can see them.

## Tips

- Use one source per service or environment so tabs stay focused.
- Keep the tail tab open while reproducing a bug, then ship logs from your app or curl in another terminal.
- If the badge stays `disconnected` or you see **Live tail unavailable**, sign out, sign in again, and reload the page.

## Next steps

- [API keys](/docs/api-keys/) — lock down ingest before you ship to production
- [CLI](/docs/cli/) — send and tail-file from your terminal
