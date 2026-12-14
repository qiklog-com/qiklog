---
title: CLI
description: qiklog tail, send, watch, tail-file, and key management from the terminal.
order: 9
---

The `qiklog` CLI ships and receives logs from your terminal — useful for scripts, CI, live tail, and tailing local files.

## Install

There is no public download yet. Until there is, send lines with [`curl`](/docs/ingest-api/) or [Serilog](/docs/serilog/), and watch them in the [live tail](/docs/live-tail/).

## tail — follow a log link

Follows a [log link](/docs/) live in your terminal. No account or key: the link is the secret.

```bash
qiklog tail https://qiklog.com/l/k7mq2x9d4fab
```

The full address, the `/raw` address, or just the 12-character id all work. It starts with the lines already on the link, then adds new ones as they land.

Lines that share a request ID (the `x-correlation-id` the browser script and the .NET packages send) fold into one row per request: method, path, status and time. A failed request starts open. An EF Core command shows its SQL statement and how long it took, and a stack trace sits under its exception.

| Key | Does |
|-----|------|
| `↑` `↓` or `j` `k` | Move between lines and requests |
| `Enter` or click | Open or close a request |
| `Space` or double-click | Details: every line in full, with a small timeline |
| `v` or `Ctrl+O` | Show all folded SQL and stack traces |
| `e` / `E` | Next or previous error |
| `/` | Filter by text or request ID. `Esc` clears it |
| `G` or `End` | Follow live lines again |
| `y` | Copy the request, as the web tail's copy button does |
| `o` | Open the link in the browser |
| `?` | All keys |
| `q` | Quit |

The mouse wheel scrolls. To select text with the mouse, hold `Option` (macOS) or `Shift`, or start with `--no-mouse`.

| Option | Description |
|--------|-------------|
| `--request` / `-r` | Only the lines of one request |
| `--lines` / `-n` | How many stored lines to start with (default and most: 500) |
| `--plain` | One line per log line, no screen. The default when the output is piped |

Piped, it prints one line per log line and keeps following, so it works with `grep`:

```bash
qiklog tail k7mq2x9d4fab | grep -i error
```

`NO_COLOR` turns colours off.

## Options for send, watch and tail-file

| Option | Env var | Default | Description |
|--------|---------|---------|-------------|
| `--api` | — | `http://localhost:5080` | API base URL. Use `https://api.qiklog.com` |
| `--key` / `-k` | `QIKLOG_API_KEY` | — | API key when auth is enabled |

## send — one log line

```bash
qiklog send \
  --source demo \
  --message "deploy finished" \
  --level info
```

With an API key:

```bash
qiklog send \
  -s demo -m "deploy finished" \
  --key "$QIKLOG_API_KEY"
```

Against the hosted API (invite beta):

```bash
export QIKLOG_API_KEY='ql_…'   # from Manage or an invite
qiklog send \
  --api https://qiklog-api.up.railway.app \
  -s demo -m "hello from the CLI" -l info
```

The CLI sends `Authorization: Bearer <key>` (same credential the API also accepts as `X-QikLog-API-Key`). There is no interactive OAuth login for `send` / `watch` / `tail-file` — that is intentional for agent-style ingest.

Exit code `0` on **202 Accepted**; non-zero on failure with stderr details.

## watch — live-tail a source

Connects to the same SignalR hub as the browser (`/hubs/logs`), calls `Subscribe` for a source, and prints each `LogReceived` line to stdout:

```bash
qiklog watch \
  --source demo \
  --api https://api.qiklog.com \
  --key "$QIKLOG_API_KEY"
```

Press `Ctrl+C` to stop. Lines look like `HH:mm:ss.fff LEVEL source message`.

**No history on subscribe.** The hub joins the source group only; it does not replay the buffer. Open a watch session first, then `send` (or curl) to the same source to see lines. For past entries, use the browser tail page or `GET /v1/sources/{source}/logs`.

Wrong or missing keys fail with a clear stderr message (exit code `1`), not a hung connection.

## tail-file — ship a local file

Follows a file like `tail -f` and POSTs each new line:

```bash
qiklog tail-file ./app.log --source mybox
```

Press `Ctrl+C` to stop. Useful for dev boxes and quick demos without changing application code.

## Typical workflows

**Smoke test after deploy**

```bash
qiklog send -s production -m "release v1.2.3 live" -l info --api https://api.qiklog.com --key "$QIKLOG_API_KEY"
```

**Watch live (CLI or browser)**

```bash
qiklog watch -s production --api https://api.qiklog.com --key "$QIKLOG_API_KEY"
```

Or open `/tail/production` on the web app while shipping logs.

## Next steps

You are through the core docs. Wire a .NET app with [Serilog](/docs/serilog/), or revisit [Getting started](/docs/) for the mental model.
