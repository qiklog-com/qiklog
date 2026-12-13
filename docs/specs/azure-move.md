# Spec: Azure move

Status: design only, slice 7 in tasks/BACKLOG.md, after the Jan 26, 2027 launch. Agreed 2026-10-22, written up 2026-12-12 from Bill's handoff. Nothing is built and no Azure resources exist for QikLog.

## Problem

The API and web app run on Railway and are deployed by hand. The goal is Azure Container Apps with infrastructure as code, deploys that store no cloud secrets, and a way back if it goes wrong.

## Scope

- Container Apps (Consumption), Container Registry Basic, PostgreSQL Flexible Server B1ms, Key Vault, Log Analytics, and one user-assigned managed identity. Region default East US 2.
- Bicep for all of it, under infra/.
- A GitHub Actions deploy using azure/login with OIDC.
- A rehearsed data copy from Railway, then a DNS cutover.

The old scripts (scripts/azure-setup.sh, azure-deploy.sh, azure-functions.sh) are replaced, not reused. They rely on registry admin credentials and a plain-text database password. docs/AZURE_DEPLOY.md is out of date.

## Rules

1. Cost is about $20 to $35 a month, over the $20 line, so Jamey says yes before anything is created. A $30 budget alert (email at 50, 80 and 100 percent) goes in first.
2. API: 0 to 1 replicas. Web: exactly 1, with sticky sessions. The live tail hub is on the API and has no backplane.
3. Registry pulls and Key Vault reads go through the managed identity.
4. Liveness is TCP only, so a database outage does not cause a restart loop. Readiness is HTTP /healthz.
5. Sign-in keys live in Postgres (PR 30). No volume and no DataProtection__KeysPath on the web app. The application name stays exactly QikLog.Web.
6. Migrations only add, so the old web version survives a rollout. Only the API runs migrations, and the web app never does.
7. Railway stays live until Jamey approves the cutover, and for two quiet weeks after.

## Deploy order

Container Apps has no "depends on", so the workflow sets the order.

1. Build and push images tagged with the git SHA.
2. Run migrations as their own step.
3. Update the API and poll /healthz until it returns 200. This also wakes it from zero.
4. Update the web app and wait until it is ready.
5. Run make smoke against the azurecontainerapps.io addresses.

## Database

- One app login, shared by the API and web app, that owns the qiklog database. It is not the server admin.
- Created by a rerunnable psql script, because Bicep cannot create Postgres roles. The migrator needs CREATE on the public schema.
- The admin password is for emergencies and scripts, and is never given to the apps.
- Maximum Pool Size=20 per app. B1ms allows about 50 connections.
- Firewall: allow Azure services, because the Consumption environment has no VNet.
- Data copy with pg_dump and pg_restore, rehearsed on a throwaway database with row counts compared. Never against production without Jamey's yes.

## Key Vault secret names

- postgres-connection-string maps to ConnectionStrings__Postgres on both apps.
- postgres-admin-password is for scripts only.
- Still to map: the Zitadel client secret, the hub key and the Stripe secrets. This needs a names-only list of the Railway variables.

## DNS

DNS is at GoDaddy. Run dig again before acting. On 2026-12-12, app pointed to m04szyb0.up.railway.app and api to 0umysld7.up.railway.app.

## App changes needed

- Web /healthz, anonymous: 503 when the database or the sign-in key table cannot be read (in PR 30).
- API mode that runs migrations and exits 0 or 1, with migrate-on-startup as the fallback (in PR 30).
- A decision on whether a 5 second API cold start is acceptable for live tail and the .NET packages.

## Open questions for Jamey

1. Which subscription: the one used for shortlink-agent, or a new one? A new one may include 12 months of free Postgres B1ms.
2. Is East US 2 the right region?
3. Later: are the packages Azure.Extensions.AspNetCore.DataProtection.Keys and Azure.Identity OK, to encrypt the sign-in keys with Key Vault?

## Conditions of Satisfaction

1. One workflow run takes a clean subscription scope to a working deployment, and a second run changes nothing.
2. No secret is stored in GitHub or in the repo.
3. A deploy signs nobody out.
4. make smoke passes on the Azure addresses before any DNS change.
5. Row counts match after the rehearsal and after the real copy.
6. The rollback steps have been tried once before cutover.
