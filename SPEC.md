# QikLog: spec

console.log for your server. Get a link. Send it a line. Watch it land.

Planned by Claude for Jamey, Sat 2026-12-12, in the same shape as shortlink-agent. Jamey decided the Azure order, retention and launch date the same day (see Decisions).

This file says what QikLog is and what comes next. tasks/BACKLOG.md is the working list. Where an older plan (docs/PROJECT_PLAN.md, docs/TODO.md, POST_LAUNCH.md, docs/LAUNCH_CHECKLIST.md, docs/SHIP_CHECKLIST.md) disagrees about what is next, this file wins. Positioning, pricing and sales stay in docs/MARKETING_PLAN.md.

## Why this exists
A developer with code on a server wants to know one thing: did it run, and what did it say? Today that means SSH, a host's log tab, or a monitoring suite. QikLog gives them one URL. They send a line to it, open it, and watch. The goal now is a product strangers can sign up for and pay for.

## Goals
1. Blank browser to your own line from real code in under 60 seconds, with no account.
2. A reason to stay: keep the link, make it private, and the code that sends to it never changes.
3. A reason to pay: history. Scroll back to what happened before you opened the tab.
4. Sending that .NET developers can trust: batched, retried, and never silently lost.
5. First paying customer, then $240 a month (27 Pro accounts).

## Non-goals
- Not an observability platform. No metrics, traces or dashboards of charts.
- No OpenTelemetry work until asked. The specs in docs/specs/otel stay parked.
- No mobile or desktop client work in clients/.
- No Team tier, seats or roles until a customer asks to pay for a second seat.
- No new brand work.
- No SDKs beyond curl, C# and JavaScript.

## Stack
What is already here. Changes need Jamey's yes.
- .NET 9, ASP.NET Core minimal APIs, SignalR, Blazor Server with Fluent UI.
- PostgreSQL with EF Core. Zitadel Cloud for sign-in. Stripe for billing.
- Astro for qiklog.com, on Vercel. API and web app on Railway, moving to Azure Container Apps in slice 7.
- xUnit and Shouldly for tests.

## Where it stands (checked in the code, 2026-12-12)
Built:
- Log links: create, send, live tail, plain text and JSON reads. 24 hours, 500 lines.
- Self-serve sign-up with a private workspace per user. API keys created and revoked on the Manage page.
- Stripe checkout, webhook, customer portal and plan status, for Free (10,000 lines a month) and Pro ($9, 500,000 lines).
- Live tail, the CLI, and QikLog.Serilog 0.1.0 on NuGet.

Missing:
- "Keep this link" does not exist. It only sends people to sign up.
- Account logs have no retention limit and no history paging, so the Pro promise of history has nothing behind it yet.
- The Serilog sink makes one request per event and drops lines on failure.
- No ILogger package, no batch ingest endpoint, no search, no alerts, no funnel numbers.

Good to know:
- A merge updates qiklog.com only. The API and web app are deployed to Railway by hand.
- No Azure resources or infrastructure code exist yet, only a design.

Not verified from here:
- Whether Stripe is in live mode, whether anyone has paid, and whether the old hub key is revoked. The last notes on these are from late November.

## Process
- One slice at a time, in backlog order.
- When a slice starts, write its spec with Spec Kit (`/speckit-specify`, which writes specs/NNN-name/spec.md), then failing tests, then code. Specs written before 2026-12-14 stay in docs/specs/. .specify/memory/constitution.md gathers the project rules, and docs/TESTING.md is the rule book.
- Behavior is described in features/ first. QikLog has no Gherkin runner on purpose, so each scenario becomes an xUnit test named Given_X_When_Y_Then_Z. Do not write scenarios for everything.
- Human gates are listed in docs/process/HUMAN-GATES.md. Decisions worth remembering get a short note in docs/adr.
- garfield builds app code, bill builds infrastructure, reviewer reads every PR.

## Features, in order
### Slice 1: first dollar
- Stripe live, a real sign-up by someone who is not Jamey, a cancel that works, and one person paying $9.

### Slice 2: keep this link
- A signed-in user claims a live link into their workspace. Reading goes private, expiry goes away, the send URL keeps working.
- Link lines belong to no tenant today, and tenancy is worked out through the API key. A kept link has no key, so ownership needs a new home in the data. This is the riskiest change in the plan.

### Slice 3: history worth paying for
- Retention by plan: 24 hours on Free, 30 days on Pro. Scroll back, filter by level and time, download.
- The monthly cap is counted from stored rows. Deleting old rows would quietly give the cap back, so a separate usage counter ships before any deletion.

### Slice 4: sending you can trust
- A batch ingest endpoint, a Serilog sink that batches and retries, and QikLog.Extensions.Logging for ILogger. Both accept just a log link.

### Slice 5: ready for strangers
- Every public sentence is true, the phone layout works, the five numbers that decide are measured, customer data has written rules, and a merge reaches production with a smoke test.

### Slice 6: quiet test, then launch
- 30 invited developers, pass or fail against the thresholds in docs/MARKETING_PLAN.md, then Show HN and r/dotnet.

### Slice 7: Azure move
- Container Apps, Postgres Flexible Server, Key Vault and OIDC deploys. Railway stays live until Jamey approves the DNS cutover.

### Slice 8: search and alerts
- Text search over kept history, and "tell me when a line matches" by webhook and Slack.

### Slice 9: reach
- A tiny JavaScript client, the coding-agent snippet, a shareable read-only tail, CLI installs and pain pages.

## Milestones
Launch on Jan 26 is decided. The other dates are estimates that lead to it. Each gate matters more than its date.

| Milestone | Slices | Target | Gate |
| --- | --- | --- | --- |
| M1 First dollar | 1 | Dec 19 | Someone who is not Jamey has paid $9 |
| M2 Ready for strangers | 2 to 5 | Jan 8 | Blank browser to a kept, private link with no help |
| M3 Quiet test | 6 | Jan 11 to 24 | 20 of 30 send a real line unaided, 10 return in week two, 3 pay |
| M4 Launch | 6 | Tue Jan 26 | Show HN is up, and the numbers are being watched |
| M5 Azure | 7 | February | Smoke tests pass on Azure, then Jamey approves cutover |
| M6 Grow | 8 and 9 | After M4 | Picked by what paying users ask for |

This replaces the Jan 5 launch in docs/MARKETING_PLAN.md, which no longer fits: the keep step is not built, and the quiet test needs two weeks to show who comes back.

## Definition of done (for M2)
- A stranger can create a link, keep it, send from real code, scroll back, upgrade and cancel without Jamey.
- One tenant can never read another tenant's lines, and tests prove it for kept links too.
- A short QikLog outage does not lose lines from the .NET packages, and they never crash or block the host app.
- make test passes, CI is green, and make smoke passes against production.
- No secrets in the repo. Nothing on qiklog.com is untrue.

## Honest limits to say out loud
- Single instance. No Redis and no SignalR backplane until there is more than one replica.
- A log link is readable by anyone who has it, until it is kept.
- QikLog does not remove secrets from log lines. The docs must say so.

## Decisions (Jamey, 2026-12-12)
1. Azure moves after launch. It adds about $20 to $35 a month and does not help earn the first dollar. CLAUDE.md now says the same.
2. History is kept 24 hours on Free and 30 days on Pro.
3. Launch is Tue Jan 26, 2027.

## Open questions for Jamey
1. What is the one-sentence answer to "is it open source?"
2. How many kept links does a Free account get? The plan assumes 3.

For slice 7, not now: which Azure subscription, and is East US 2 the right region?
