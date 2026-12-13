---
name: dns-current-state
description: qiklog.com DNS is authoritative at GoDaddy (not Cloudflare); app/api CNAME to Railway. Verified with dig on 2026-10-22
metadata:
  type: reference
---

On 2026-10-22, `dig NS qiklog.com` returned ns41/ns42.domaincontrol.com, which is **GoDaddy**. The earlier note saying Cloudflare was wrong. The Cloudflare move in docs/TODO.md is planned but not done.

- app.qiklog.com CNAME m04szyb0.up.railway.app
- api.qiklog.com CNAME 0umysld7.up.railway.app
- Both custom domains were serving 200 on 2026-10-22.

**How to apply:** write the cutover and rollback plan against GoDaddy (the `gddy` CLI, or the UI) unless Jamey finishes the Cloudflare move first. Re-run dig before acting, because this can change.
