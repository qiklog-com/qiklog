---
title: API keys
description: Create keys, authenticate ingest, and understand rate limits.
order: 6
---

API keys protect the **ingest** endpoint so random traffic cannot spam your project.

## When keys are required

Every `POST /v1/logs` needs a key. Without one you get **401**. [Log links](/docs/log-links/) need no key.

## Key format

Keys look like:

```text
ql_{8-char-prefix}_{secret}
```

Example shape: `ql_a1b2c3d4_xYz9...` — the full secret is shown **once** at creation.

## Create a key

Sign in, open **Manage → API keys** at `/manage` on the web app, click **Create API key**, and save the plaintext from the dialog. The key belongs to your organization's workspace; logs sent with it are visible only to you and your organization.

## Use a key on ingest

Hosted API: `https://api.qiklog.com`. Full JSON contract: [Ingest API](/docs/ingest-api/).

### Authorization header (recommended)

```bash
curl -X POST https://api.qiklog.com/v1/logs \
  -H "Authorization: Bearer ql_your_full_key_here" \
  -H "Content-Type: application/json" \
  -d '{"source":"demo","level":"info","message":"authenticated"}'
```

### X-QikLog-API-Key header

```bash
curl -X POST https://api.qiklog.com/v1/logs \
  -H "X-QikLog-API-Key: ql_your_full_key_here" \
  -H "Content-Type: application/json" \
  -d '{"source":"demo","message":"hello"}'
```

`X-Api-Key` is accepted as a legacy alias of `X-QikLog-API-Key`.

### Environment variable for CLI

```bash
export QIKLOG_API_KEY=ql_your_full_key_here
dotnet run --project src/QikLog.Cli -- send -s demo -m "hello"
```

## Security notes

- Keys are stored as **Argon2id** hashes; only a lookup prefix is stored in plain text.
- Revoke a key from **Manage → API keys → Revoke**. Ingest with a revoked key returns **401**. To rotate, create a new key, switch your apps to it, then revoke the old one.
- Never commit keys to git or paste them into public tickets.

## Rate limits

Each key is limited to **120 ingest requests per minute** by default. Over the limit you receive **429 Too Many Requests**.

## Next steps

- [CLI](/docs/cli/) — `send` and `tail-file` with `--key`
- [Ingest API](/docs/ingest-api/) — request format reference
