# QikLog browser client

One plain script, no build step and no dependencies. It adds an `x-correlation-id` header (a
ULID) to the page's own requests and sends one line per request to a log link.

- How to use it: `www/src/content/docs/tracing.md`
- What it must and must not do: `docs/specs/browser-trace.md`

```bash
node --test packages/browser/*.test.js
cp packages/browser/qiklog.js www/public/browser/0.1/   # after every change
```

In a bundle, call `qiklog.start({ link, origins })`. It returns a function that undoes it.
It is not on npm yet.
