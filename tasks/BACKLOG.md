# Backlog

Work one slice at a time. Check a box only when tests pass and the slice is merged. Items marked (ask) need Jamey's yes first. Items marked (Jamey) are his to do.

Priority: P1 blocks the next milestone, P2 belongs in the slice but can slip, P3 is nice to have.

## Setup (before slice 1)

- [x] P1 Jamey decides the Azure order, retention and launch date (2026-12-12)
- [ ] P2 Jamey answers the two open questions left in SPEC.md
- [x] P1 Merge the plan PR (Jamey)
- [x] P1 Merge PR 47 (embed tail scrolling), then deploy the web service to Railway by hand (ask)
- [x] P1 Look at /embed/tail/demo and the log link embed in a browser. PR 47 was only tested in code, and both share its style change
- [ ] P1 Rebase and merge PR 45 (tail on a phone, local times). It has conflicts. Drop its test-line change if it repeats PR 46
- [ ] P2 Rebase and merge PR 30 (sign-in keys in Postgres). It has conflicts. Azure needs it, and it should also stop Railway deploys signing people out. Shipping it signs everyone out once (ask)
- [x] P2 Rescue Bill's Azure notes from the git stash (they now live in docs/specs/azure-move.md and Bill's memory). PR 28 edits the same memory file, so expect a conflict there
- [ ] P2 Merge PR 32 (parked agent-family specs, docs only)
- [ ] P2 Merge or close PRs 27, 28 and 33. Hold or close PR 31 until slice 7, since the Azure design may shift
- [x] P2 Point CLAUDE.md at SPEC.md and this file, with Azure after launch

## Slice 1: first dollar

Garfield and Bill prepare, Jamey flips the switches.

- [ ] P1 Create a key for the demo tenant, switch the web app to it, check the landing page and Try it now, then revoke the old hub key (Jamey)
- [ ] P1 A person who is not Jamey signs up, creates a key and sees their own line, with nobody helping
- [ ] P1 Cancel in the Stripe portal works, and the plan returns to Free at period end (test mode)
- [ ] P1 Activate the Stripe account and set failed payments to cancel or unpaid (Jamey)
- [ ] P1 Run scripts/stripe-setup.sh --live, pay $9, see Pro, refund it (Jamey)
- [ ] P1 Fix the billing guide, which still says checkout is not wired
- [ ] P1 One person in Jamey's network pays $9 (Jamey)
- [ ] P2 Smoke test that signs in and reads billing status, so a broken money path is noticed (Bill)

## Slice 2: keep this link

- [ ] P1 Spec in docs/specs/keep-link.md, reviewed by Jamey before any code
- [ ] P1 ADR: how a line with no API key belongs to a tenant
- [ ] P1 Migration for link ownership, additive only
- [ ] P1 Claim endpoint: signed in, link still live, first claim wins
- [ ] P1 The claim survives sign-up, so "Keep this link" returns to the same link, now kept
- [ ] P1 Reads go private on every path: page, embed, plain text, JSON and both SignalR hubs (/hubs/logs and the anonymous /hubs/links)
- [ ] P1 Viewers already watching lose access when the link is kept, unless they own it
- [ ] P1 Kept links skip the 24-hour expiry, the 500-line cap and the purge job
- [ ] P1 Lines sent after keeping count against the plan. Earlier lines do not
- [ ] P1 Tenant isolation tests for kept links
- [ ] P2 Name a kept link, list it on Manage, replace its URL if it leaks, delete it
- [ ] P2 Free plan limit on kept links (3, proposed)
- [ ] P2 Read a kept link from a terminal with an API key
- [ ] P1 features/keep-link.feature covered by tests

## Slice 3: history worth paying for

- [ ] P1 Monthly usage counter per tenant, separate from stored rows. Must ship before any deletion
- [ ] P1 ADR: retention (24 hours Free, 30 days Pro, decided 2026-12-12), and what happens on upgrade and downgrade
- [ ] P1 Retention job that deletes in small batches and logs counts only (ask before the first production run)
- [ ] P1 Index for reading one tenant's source by time, checked against a realistic row count
- [ ] P1 Page back through history in the API and the tail page. Today a read stops at 500 lines
- [ ] P1 Plan wording on the pricing page, billing page and docs matches the retention rules
- [ ] P2 Filter by level and time range
- [ ] P2 "You have reached the end of Free history" with one quiet upgrade link
- [ ] P2 Download a range as text or JSON
- [ ] P1 features/history.feature covered by tests

## Slice 4: sending you can trust

- [ ] P1 Batch ingest endpoint. One request, many lines, usage counted per line. POST /v1/logs stays unchanged
- [ ] P1 Serilog sink sends real batches
- [ ] P1 Serilog sink retries on network errors, 429 and 5xx with backoff and a bounded queue
- [ ] P1 Serilog sink does not retry 401, 402 or 403, and says why once in SelfLog
- [ ] P1 Count dropped lines and report the number when sending recovers
- [ ] P1 QikLog.Extensions.Logging: an ILoggerProvider with the same sending core. A first version sends to a log link only, one line per request and no retries (docs/specs/browser-trace.md). Keys, batches and retries are left
- [ ] P1 Both packages accept a log link alone, with no key. Both are built with browser tracing (docs/specs/browser-trace.md)
- [ ] P1 Verify the sink against the live API (issue 23)
- [ ] P2 Flush on shutdown with a time limit
- [ ] P2 Docs page for each package with a copy and paste example
- [x] P1 Publish QikLog.Serilog 0.2.0 and QikLog.Extensions.Logging 0.1.0 (ask)
- [ ] P1 features/sending.feature covered by tests

## Slice 5: ready for strangers

- [ ] P1 Truth pass over qiklog.com, the docs, the README and the app
- [ ] P1 Terms page stops saying pre-alpha (Jamey, legal text)
- [ ] P1 GitHub About link points to qiklog.com (ask)
- [ ] P1 Publish the answer to "is it open source?" (Jamey)
- [ ] P1 Phone pass on the landing page, tail, Manage and billing at 390 pixels wide
- [ ] P1 Measure the five numbers: link created, first line from outside a browser, link kept, came back in week two, upgraded. Counts only, never log content
- [ ] P1 A warning not to log secrets wherever a snippet is shown
- [ ] P1 Data rules written and true: retention, deletion on request, encryption in transit and at rest
- [ ] P1 Delete my data: a user can remove a source, a kept link or the whole account
- [ ] P1 Merge to main deploys the API and web app to Railway, then runs make smoke. Today both are deployed by hand from ~/dev/qiklog-deploy (ask, changes production deploys)
- [ ] P1 Uptime check and an error alert that reaches Jamey
- [ ] P1 Postgres backup, with one restore tried for real
- [x] P2 Fix the flaky timing tests (PlaygroundBehaviorTests, HomeKeyLeakTests)
- [ ] P2 Fix a third timing test: the 429 case in SerilogSinkIngestTests failed once on a busy Mac. Likely cause: the rate limit resets on the clock minute, so a slow run can cross into a fresh window
- [ ] P2 Point make smoke at app.qiklog.com and api.qiklog.com by default
- [ ] P3 Mask strings that look like API keys before they are stored

## Slice 6: quiet test, then launch

- [ ] P1 Invite list of 30 developers (Jamey)
- [ ] P1 Send the invites one by one (Jamey)
- [ ] P1 Weekly note: the five numbers, what annoyed people, what gets fixed
- [ ] P1 Decide against the thresholds: launch, fix and run again, or stop self-serve
- [ ] P1 12-second recording: get a link, paste the curl, the line lands
- [ ] P1 Load check: one popular link with many viewers, and a burst of new links
- [ ] P1 Tue Jan 26: Show HN, then r/dotnet, then r/webdev (Jamey posts)
- [ ] P2 Launch-day page: what to watch, how to roll back, how to switch off link creation
- [ ] P2 Annual Pro at $90 (ask)

## Slice 7: Azure move

Bill's slice, after launch. Nothing is built yet. The design is in docs/specs/azure-move.md. docs/AZURE_DEPLOY.md is out of date, and the old scripts/azure-*.sh files must not be run: they use registry admin credentials and a plain-text database password.

Before anything is created:

- [ ] P1 Jamey picks the subscription (the shortlink-agent one or a new one) and confirms East US 2 (Jamey)
- [ ] P1 Jamey approves the cost, about $20 to $35 a month (ask)
- [ ] P1 Review docs/specs/azure-move.md and settle its open questions
- [ ] P1 Names-only list of the Railway API and web variables, mapped to Key Vault secret names. No values (Jamey, the AI cannot read them)

App changes (Garfield):

- [ ] P1 PR 30 is merged: sign-in keys in Postgres, web /healthz, and an API mode that only runs migrations
- [ ] P1 Migrations only add, so the old web version survives a rollout
- [ ] P1 Check that a 5 second API cold start is acceptable for live tail and the .NET packages. If not, keep one API replica running and update the cost

Infrastructure (Bill):

- [ ] P1 Budget alert first: $30, email at 50, 80 and 100 percent
- [ ] P1 Bicep for Container Apps, registry, Postgres Flexible Server, Key Vault, Log Analytics and one managed identity. Replaces the old scripts
- [ ] P1 One replica at most for the API and the web app. The live tail hub has no backplane
- [ ] P1 App database login that is not the server admin, created by a rerunnable script
- [ ] P1 GitHub Actions deploy with OIDC, no stored cloud secrets, a person approves production
- [ ] P1 Deploy order: images, migrations as their own step, API until healthy, web until ready, smoke tests
- [ ] P1 Data copy from Railway, rehearsed on a throwaway database, with row counts compared (ask before production data)
- [ ] P1 Smoke tests pass on the Azure addresses
- [ ] P1 Cutover and rollback plan, then DNS cutover (ask)
- [ ] P2 Shut down Railway after two quiet weeks (ask)
- [ ] P2 ADR: why Azure, and what it costs
- [ ] P3 Encrypt the sign-in keys with Key Vault. Needs two new packages (ask)

## Slice 8: search and alerts

Start only when a paying user asks, or the launch numbers say history is why people pay.

- [ ] P1 Text search across one source, inside the plan's retention
- [ ] P1 Alert rule: level or text match sends a webhook, with a quiet period so it cannot flood
- [ ] P1 Webhook addresses are checked so they cannot reach private networks
- [ ] P2 Slack format, then email (ask, email needs a provider)
- [ ] P2 Alert history, pause and delete
- [ ] P3 Search across every source in a workspace

## Slice 9: reach

- [ ] P1 Tiny JavaScript client on npm that takes just the link (ask). The client is built in packages/browser and served from qiklog.com. Publishing is what is left
- [ ] P1 Trace one request from browser to server to database (docs/specs/browser-trace.md). Asked for by Jamey 2026-12-12, built ahead of order
- [ ] P2 Web component that shows a log link on any site, with React, Vue and Angular wrappers (docs/specs/embed-component.md). Asked for by Jamey 2026-12-12, built ahead of order
- [x] P2 Deploy the API to Railway so the component gets pushed lines. Until then it re-reads every 5 seconds (ask)
- [ ] P2 Publish @qiklog/embed and its wrappers to npm, which also puts them on jsDelivr and unpkg (ask)
- [ ] P2 Let the component show a kept link through the read-only view below, so an embed can outlive 24 hours and its address cannot be used to send
- [ ] P1 Coding-agent page: the snippet for CLAUDE.md and Cursor rules, using the plain text read
- [ ] P2 Share a read-only view of a kept link, with an end date
- [ ] P2 Pain pages, one per search a stuck developer types
- [ ] P2 CLI through Homebrew and as a .NET tool
- [ ] P3 "Copy for AI" on an error line: the message, its properties and the lines around it
- [x] P3 Agent skill that wires QikLog into an app (qiklog-com/claude-plugin, downloads at `/skill/`)

## Parking lot

Not planned. Moving one into a slice is a scope change and needs Jamey's yes.

- OpenTelemetry, both directions (docs/specs/otel)
- Agent family packs (PR 32). x402 payments live in their own repo and never depend on QikLog
- Log volume controls: all, critical only, paused
- Trace id and source language on a log line. Keep the data model open to them
- Redis and a SignalR backplane, until there is a second replica
- Team tier, seats, roles, SAML
- Self-hosting as an enterprise offering. Hidden from the public docs 2026-12-13. The old page is in git history at www/src/content/docs/self-hosting.md
- CLI sign-in through the browser
- Moving DNS to Cloudflare. DNS is at GoDaddy today, and docs/TODO.md describes a move that has not happened
- Mobile and desktop clients, isometric diagrams, new brand work
- Product Hunt and ads

## Guardrails (add when a slice touches the area)

- [ ] Architecture tests: Core has no web or database references, and every tenant query goes through the tenant filter
- [ ] dotnet format check in CI, after one formatting-only PR
- [ ] CI check that a migration only adds, unless a person labels it
- [ ] Secret scan in CI
