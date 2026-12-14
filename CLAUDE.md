# QikLog

Lightweight log tailing for .NET developers: `tail -f` in a browser, plus a CLI and SDKs. Pre-alpha, invite-only beta live. Goal now: a product strangers can sign up for and pay for.

## Shared rules (also used by Cursor)

@.cursor/rules/qiklog.mdc
@.cursor/rules/user-docs.mdc
@docs/TESTING.md

Note: the "What we are NOT building right now" list in qiklog.mdc predates Phase 2. Auth, multi-tenancy, and Postgres persistence now exist. Current scope is below; it wins when the two disagree.

## Current scope

The plan is in SPEC.md and the working list is in tasks/BACKLOG.md. Work one slice at a time, in order. docs/process/HUMAN-GATES.md lists where Jamey must say yes. Older plan docs (docs/PROJECT_PLAN.md, docs/TODO.md, POST_LAUNCH.md, docs/LAUNCH_CHECKLIST.md, docs/SHIP_CHECKLIST.md) are history.

1. **Before launch (Tue 2027-01-26):** first dollar, keep this link, history by plan, reliable .NET sending, ready for strangers, quiet test.
2. **After launch:** the Azure move (docs/specs/azure-move.md), search and alerts, reach. Railway stays live until DNS cutover is approved.

Out of scope until asked: mobile/desktop clients in `clients/`, new brand work, OpenTelemetry.

## Layout

- `src/QikLog.Core` domain, `QikLog.Api` minimal API + SignalR `LogHub`, `QikLog.Web` Blazor Server dashboard, `QikLog.Cli`, `QikLog.Infrastructure` (Postgres), `QikLog.Serilog` sink (on NuGet), `QikLog.Extensions.Logging` ILogger provider (log links only, on NuGet).
- `tests/` xUnit + Shouldly. `QikLog.Smoke.Tests` hit a live deployment and only run with `QIKLOG_SMOKE=1`.
- `www/` Astro marketing site and end-user docs (Vercel).
- `packages/browser/` the browser script that adds `x-correlation-id` and logs requests to a log link. Copy changes to `www/public/browser/0.1/`; a test checks they match.
- `packages/embed/` the `<qiklog-tail>` web component (Stencil) and its React, Vue and Angular wrappers. `make embed` rebuilds the copy served from `www/public/embed/`.
- `scripts/` + `Makefile` deploy and dev tooling. `docs/` internal docs.

## Specs

New feature specs use GitHub Spec Kit: `/speckit-specify`, `/speckit-clarify`, `/speckit-plan`, `/speckit-tasks` (skills in `.claude/skills/speckit-*`). Specs go in `specs/NNN-name/`, project rules in `.specify/memory/constitution.md`. Older specs stay in `docs/specs/`. Scenarios still go in `features/*.feature` and become `Given_X_When_Y_Then_Z` xUnit tests. Do not run `/speckit-implement` without Jamey's yes on the spec.

## Commands

- `make test` before every commit. CI runs the same filter (`Category!=E2E&Category!=Smoke`).
- `make up-d` / `make verify` local stack; `make smoke` against production (URLs in Makefile).
- `make azure-setup`, `make azure-deploy` for Azure.

## Replicants

Work is split between Bob replicants defined in `.claude/agents/`:

- **garfield** — application code: `src/`, `tests/`, `www/`.
- **bill** — infrastructure: `infra/`, `scripts/`, `.github/workflows/`, Dockerfiles, deploy docs.
- **reviewer** — read-only PR review.

Each replicant stays in its lane, works on its own branch (ideally its own git worktree), and keeps notes in its project memory under `.claude/agent-memory/<name>/`. Homer is not a QikLog replicant; HOMER.md is historical status from earlier sessions. Read it for context, but don't write to it.

## Always

- Never commit secrets or print them. `.env`, `appsettings.Development.json`, `secrets.json` stay local.
- Conventional Commits, small commits, PRs to `main`. Never push to `main` directly.
- Ask Jamey before: DNS changes, deleting cloud resources or data, anything that adds more than $20/month, publishing a NuGet package, or sending email.
