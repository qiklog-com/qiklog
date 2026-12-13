---
name: project-azure-design-notes
description: Azure Container Apps design decisions for QikLog (DB users, Key Vault secret names, env vars, deploy ordering, probes, replica limits, DataProtection keys in Postgres) agreed 2026-10-22
metadata:
  type: project
---

Design inputs for the infra/ Bicep and deploy-azure.yml work. Agreed in a read-only survey on 2026-10-22; nothing provisioned yet.

## DataProtection keys move to Postgres (Garfield, branch claude/eager-lederberg-885b57)
- Jamey approved Microsoft.AspNetCore.DataProtection.EntityFrameworkCore 9.0.0.
- QikLogDbContext implements IDataProtectionKeyContext; Web calls PersistKeysToDbContext with app name "QikLog.Web" (must stay that exact string).
- Web registers QikLogDbContext whenever ConnectionStrings:Postgres is set, so Web needs the same connection string as the API.
- Table data_protection_keys ships in an EF migration that only the API applies at startup. Web never migrates.
- **Why:** Container Apps disk is wiped every restart and revision, so file-system keys would log everyone out on each deploy.
- **How to apply:** no volume and no DataProtection__KeysPath on Web in Bicep. Remove that env var from scripts/azure-functions.sh when replacing it.
- One-time effect: when this ships to Railway, every existing session and antiforgery cookie is invalidated once. That is expected, not a bug.

## Deploy ordering (Container Apps has no depends_on)
- Risk: Web can start before the table exists. API min replicas 0 means on a fresh DB nothing migrates until something wakes the API.
- Workflow order: build and push, then migrate (Container Apps Job running API migrate-only mode, if Garfield adds it), then update API and poll API /healthz until 200 (this wakes it from zero), then update Web, then wait for Web readiness, then make smoke.
- Probes: liveness is TCP only, so a DB outage does not cause a restart loop. Readiness is HTTP /healthz (API 5080, Web 5081 once Web has one). In single-revision mode the old revision keeps serving until the new one is ready.

## Database users
- Phase 1: one app login (not the server admin) shared by API and Web, and it owns the qiklog database. PG 15+ public schema needs CREATE for the migrator.
- Create the role with an idempotent psql bootstrap script (Bicep cannot create PG roles). Admin password is break-glass only and is never mounted into apps.
- Separate per-app users (Web needs tenants read/write for TenantProvisioner anyway) and Entra passwordless come later.
- Add Maximum Pool Size=20 to each app's connection string. B1ms max_connections is about 50.
- Postgres firewall: allow Azure services, since the Consumption env has no VNet.

## Key Vault secret names (Container Apps secrets as KV references via the user-assigned identity)
- postgres-connection-string -> Container Apps secret pg-conn -> env ConnectionStrings__Postgres on BOTH apps
- postgres-admin-password -> bootstrap and migrate-data scripts only, never on apps
- Pending Garfield's env-var inventory: zitadel-client-secret (QikLog__Auth__ClientSecret), hub-api-key (QikLog__HubApiKey), stripe secrets
- Later (needs Jamey's NuGet approval): a KV *key* for ProtectKeysWithAzureKeyVault. Env DataProtection__KeyVaultKeyId plus AZURE_CLIENT_ID (identity client id), and the identity needs Key Vault Crypto User. Why: SaveTokens=true puts OIDC tokens in the cookie, and keys sit unencrypted in Postgres.

## Replicas
- API max 1 until there is a Redis SignalR backplane (LogHub lives on the API). Min 0.
- Web min 1, max 1 for now, with sticky sessions on. Keys in the DB make max 2 safe later.

Related: [[dns-current-state]]
