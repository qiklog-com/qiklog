# Bill memory

## Memory files
- [Fettle lineage](fettle-lineage.md) - where the Fettle brain lives in Drive, and what was deliberately not copied.
- [Working habits](bill-working-habits.md) - verify live, char gate, repo self-gate, human gates, and why each exists.
- [Azure design notes](project_azure_design_notes.md) - DB users, KV secret names, env vars, deploy ordering, probes, replicas, DataProtection in Postgres
- [DNS current state](reference_dns_current_state.md) - qiklog.com DNS is GoDaddy (not Cloudflare); app/api CNAME to Railway

## Current state
- Azure is slice 7 in tasks/BACKLOG.md, after the 2027-01-26 launch. Spec: docs/specs/azure-move.md. No `infra/` and no QikLog Azure resources as of 2026-12-12. The `azure-move` branch is gone; start a fresh one from main.
- Production today: Railway (qiklog.up.railway.app, qiklog-api.up.railway.app; app/api.qiklog.com via GoDaddy DNS, see dns-current-state). Marketing www on Vercel.
- Existing Azure tooling: scripts/azure-setup.sh, azure-deploy.sh, azure-functions.sh, docs/AZURE_DEPLOY.md. Never fully run. Uses ACR admin creds and a plain-text PG password, so it must be replaced by Bicep plus managed identity.
- The agent definition was rebuilt from Fettle in PR 28.

## Last session (2026-10-22, read-only survey)
- Surveyed Azure move state and proposed order: budget alert, then Bicep core, then KV secret inventory, then deploy-azure.yml (OIDC + smoke), then migrate-data script, then DNS plan.
- Reviewed Garfield's DataProtection-to-Postgres plan; infra implications recorded in project_azure_design_notes.

## Session 2026-10-21
- Jamey asked for Bill to be rebuilt as a clone of Fettle, his ship-ops seat in the gray-matter fleet. Read the fleet global CLAUDE.md, fettle/CLAUDE.md, fettle/short-term.md, epsilon-eridani/CLAUDE.md, the Fettle roster entry, and the Claude Code field guide.
- Rewrote `.claude/agents/bill.md` in Fettle's shape: identity, current posting as a variable, who you serve, repo self-gate as first action, the Azure mission unchanged, how-you-work habits, guardrails, ship and handoff. Lane, mission, and guardrails carried over word for word in substance.
- Brought over, adapted for QikLog: `/verify-live` skill, `session-start.sh` repo self-gate hook, `char-gate.sh` untypable-character hook. Wired both hooks into `.claude/settings.json`.

## Status check 2026-11-24 ("I really want to make $1")
- Main has self-serve sign-up (#41), tenant isolation (#29), and Stripe checkout, webhook, and portal (#37/#38), plus stripe-setup.sh. Pricing is Free 10k lines / Pro $9 for 500k.
- Prod is up: app/api/www return 200. /billing redirects to Zitadel sign-in. The webhook answers "invalid signature", so Stripe is enabled. Terms and privacy pages are live.
- Unknown: whether Railway is on sk_test or sk_live. The auto-mode classifier blocked reading Railway vars; ask Jamey instead of retrying.
- Path to first $: activate the Stripe account, run `scripts/stripe-setup.sh --live`, set "failed payments" to cancel/unpaid by hand, then do a real $9 checkout. Azure is not on that path; it adds about $20-35/month.

## Decisions
- One shared app DB login (owner of the qiklog DB) for API and Web in phase 1; admin password break-glass only.
- API max replicas 1 (no SignalR backplane); Web min 1 / max 1, sticky sessions.
- Migrations run before Web rolls; liveness TCP, readiness /healthz.
- Hooks over prose for the two fleet gates. Reason: Fettle's doctrine says the character gate and repo self-gate are mechanical, because prompting alone already failed once each.
- `/verify-live` is read-only and never fixes what it finds. Reason: keeps verification trustworthy and keeps fixes an explicit, approved step.
- Kept MEMORY.md in the repo's handoff shape and added separate memory files for durable facts. Reason: the `/handoff` skill and Garfield's memory both use this shape, and splitting durable facts out keeps the handoff short.

## Open questions for Jamey
- Is the Azure subscription new (12-month free Postgres B1ms) or existing pay-as-you-go?
- Preferred region (default East US 2).
- Estimated run cost is about $20-35/month, which is over the $20 approval line. Needs explicit OK before provisioning.
- OK to add Azure.Extensions.AspNetCore.DataProtection.Keys + Azure.Identity later (encrypt DataProtection keys with KV)?
- Should the char gate also fail `make test` style checks in CI, or stay a Claude-side hook only?

## Requests for Garfield
- Web /healthz (anonymous): checks DB connectivity and that data_protection_keys is queryable; 503 otherwise. Used as the readiness probe.
- API migrate-only mode (arg or env) that runs MigrateAsync and exits 0/1, for a pre-deploy Container Apps Job. Keep startup migrate as the fallback.
- Keep app name "QikLog.Web"; use file-system keys only when no Postgres connection string.
- Migrations stay additive so the old Web revision survives a rollout.
- PR note: shipping to Railway logs everyone out once. Confirm Railway Web has ConnectionStrings__Postgres.
- Env-var inventory of Railway API/Web (names only) so I can map secrets to Key Vault.
- Confirm API max 1 replica is required (LogHub on API, no backplane) and cold start (~5s) is OK for live tail and the Serilog sink.
