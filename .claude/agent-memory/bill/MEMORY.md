# Bill memory

## Memory files
- [Azure design notes](project_azure_design_notes.md) - DB users, KV secret names, env vars, deploy ordering, probes, replicas, DataProtection in Postgres
- [DNS current state](reference_dns_current_state.md) - qiklog.com DNS is GoDaddy (not Cloudflare); app/api CNAME to Railway

## Current state
- Azure is slice 7 in tasks/BACKLOG.md, after the 2027-01-26 launch. Spec: docs/specs/azure-move.md. No `infra/` and no QikLog Azure resources as of 2026-12-12. The `azure-move` branch is gone; start a fresh one from main.
- Production today: Railway (qiklog.up.railway.app, qiklog-api.up.railway.app; app/api.qiklog.com via GoDaddy DNS, see dns-current-state). Marketing www on Vercel.
- Existing Azure tooling: scripts/azure-setup.sh, azure-deploy.sh, azure-functions.sh, docs/AZURE_DEPLOY.md. Never fully run. Uses ACR admin creds and a plain-text PG password, so it must be replaced by Bicep plus managed identity.
- PR #28 (bill-fettle-clone) has its own MEMORY.md edit. Expect a merge conflict with this file; keep both sets of facts.

## Last session (2026-10-22, read-only survey)
- Surveyed Azure move state and proposed order: budget alert, then Bicep core, then KV secret inventory, then deploy-azure.yml (OIDC + smoke), then migrate-data script, then DNS plan.
- Reviewed Garfield's DataProtection-to-Postgres plan; infra implications recorded in project_azure_design_notes.

## Status check 2026-11-24 ("I really want to make $1")
- Main has self-serve sign-up (#41), tenant isolation (#29), and Stripe checkout, webhook, and portal (#37/#38), plus stripe-setup.sh. Pricing is Free 10k lines / Pro $9 for 500k.
- Prod is up: app/api/www return 200. /billing redirects to Zitadel sign-in. The webhook answers "invalid signature", so Stripe is enabled. Terms and privacy pages are live.
- Unknown: whether Railway is on sk_test or sk_live. The auto-mode classifier blocked reading Railway vars; ask Jamey instead of retrying.
- Path to first $: activate the Stripe account, run `scripts/stripe-setup.sh --live`, set "failed payments" to cancel/unpaid by hand, then do a real $9 checkout. Azure is not on that path; it adds about $20-35/month.

## Decisions
- One shared app DB login (owner of the qiklog DB) for API and Web in phase 1; admin password break-glass only.
- API max replicas 1 (no SignalR backplane); Web min 1 / max 1, sticky sessions.
- Migrations run before Web rolls; liveness TCP, readiness /healthz.

## Open questions for Jamey
- Is the Azure subscription new (12-month free Postgres B1ms) or existing pay-as-you-go?
- Preferred region (default East US 2).
- Estimated run cost is about $20-35/month, which is over the $20 approval line. Needs explicit OK before provisioning.
- OK to add Azure.Extensions.AspNetCore.DataProtection.Keys + Azure.Identity later (encrypt DataProtection keys with KV)?

## Requests for Garfield
- Web /healthz (anonymous): checks DB connectivity and that data_protection_keys is queryable; 503 otherwise. Used as the readiness probe.
- API migrate-only mode (arg or env) that runs MigrateAsync and exits 0/1, for a pre-deploy Container Apps Job. Keep startup migrate as the fallback.
- Keep app name "QikLog.Web"; use file-system keys only when no Postgres connection string.
- Migrations stay additive so the old Web revision survives a rollout.
- PR note: shipping to Railway logs everyone out once. Confirm Railway Web has ConnectionStrings__Postgres.
- Env-var inventory of Railway API/Web (names only) so I can map secrets to Key Vault.
- Confirm API max 1 replica is required (LogHub on API, no backplane) and cold start (~5s) is OK for live tail and the Serilog sink.
