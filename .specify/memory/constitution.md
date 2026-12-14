<!--
Sync Impact Report
Version: (template) -> 1.0.0
Ratified from existing project rules: SPEC.md, CLAUDE.md, docs/TESTING.md,
docs/process/HUMAN-GATES.md. No principle is new; this file gathers them so
Spec Kit commands (/speckit-specify, /speckit-plan, /speckit-tasks) check against them.
Templates reviewed: spec-template.md, plan-template.md, tasks-template.md (no changes needed).
-->

# QikLog Constitution

console.log for your server. Get a link. Send it a line. Watch it land.

## Core Principles

### I. One link, no ceremony
A stranger gets from a blank browser to their own line from real code in under
60 seconds, with no account. Free public log links stay free and need no wallet,
key or sign-up. No feature may add a step to that path.

### II. Logs, not an observability platform
QikLog is live tail and history for log lines. No metrics, traces, chart dashboards
or OpenTelemetry work until Jamey asks. SDKs stay limited to curl, C# and JavaScript.
Anything in the parking lot of tasks/BACKLOG.md stays parked until Jamey moves it.

### III. Tenant isolation is sacred (NON-NEGOTIABLE)
Every read of a line goes through the tenant filter or the link's own rules. Any
change to who can read a line gets its own PR, the reviewer agent, isolation tests,
and Jamey's own read. A link is a secret and is never written to application logs.
Credentials and tokens are stored hashed and shown once.

### IV. Spec, scenarios, failing tests, then code (NON-NEGOTIABLE)
Each feature starts with a spec (Spec Kit: specs/NNN-name/spec.md) that Jamey reads
before code starts. Behaviour that matters is written as Given/When/Then in
features/*.feature. QikLog has no Gherkin runner on purpose: each scenario becomes an
xUnit + Shouldly test named Given_X_When_Y_Then_Z, written failing first.
docs/TESTING.md is the rule book. `make test` passes before every commit.

### V. Small, additive, off by default
Migrations only add, unless a person labels them. New endpoints ship behind a config
flag that is off by default. One deployable API: features are modules in the existing
projects unless they must scale on their own. New packages need a one-line reason.

## Stack and constraints

- .NET 9, ASP.NET Core minimal APIs, SignalR, Blazor Server with Fluent UI.
- PostgreSQL with EF Core. Zitadel Cloud for sign-in. Stripe for billing.
- Astro for qiklog.com on Vercel. API and web on Railway, moving to Azure Container Apps.
- Payment protocols (x402) come from the separate qiklog-com/x402-dotnet package.
  QikLog builds no 402 logic of its own.
- Never commit, read or print secrets. Jamey sets values; code refers to them by name.

## Workflow and human gates

- One slice at a time, in the order in SPEC.md and tasks/BACKLOG.md.
- Conventional Commits, small commits, PRs to `main`, never a direct push. The AI never merges.
- Jamey says yes before: scope or slice-order changes, Stripe live mode, prices and plan
  limits, anything over $20 a month, DNS, deleting cloud resources or data, the first
  production run of any deleting job, deploy changes, publishing to NuGet or npm,
  sending email, and every public sentence on qiklog.com.
- garfield builds app code, bill builds infrastructure, reviewer reads every PR.

## Governance

This constitution gathers rules that already live in SPEC.md, CLAUDE.md, docs/TESTING.md
and docs/process/HUMAN-GATES.md. Where they disagree, docs/process/HUMAN-GATES.md wins on
gates and SPEC.md wins on scope, and this file is corrected to match. Amendments need
Jamey's yes and a version bump: MAJOR for a removed or redefined principle, MINOR for a
new one, PATCH for wording. /speckit-plan checks each plan against these principles and
lists any violation with its reason.

Specs written before Spec Kit stay in docs/specs/. New feature specs go in specs/.

**Version**: 1.0.0 | **Ratified**: 2026-12-14 | **Last Amended**: 2026-12-14
