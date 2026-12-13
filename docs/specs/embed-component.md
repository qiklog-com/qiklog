# Spec: embeddable log component

Written 2026-12-12. Asked for by Jamey: a web component that shows log output on another
site, usable from plain HTML, Angular, React and Vue. Hosted on qiklog.com first, a CDN later.

## Problem

A log link can be watched on qiklog.com only. `/embed/l/{id}` is an iframe that other sites
are not allowed to frame, and it costs a Blazor circuit per viewer. Someone who wants a live
log on their own page has nothing to paste.

## Scope

- `<qiklog-tail link="...">`, written once in Stencil (`packages/embed/core`).
- Generated wrappers: `packages/embed/react`, `vue`, `angular`.
- `/hubs/links`, a SignalR hub that streams one log link with no credential.
- The browser bundle at `https://www.qiklog.com/embed/v0/qiklog-embed.esm.js`.

## Out of scope

- Account sources (`/tail/{source}`). They need a credential, and a credential in a public
  page is a leak.
- Kept links, and an address that can read but not send (slices 2 and 9).
- Publishing to npm. Every package is `private` until Jamey says yes.

## Rules

1. The existing hub, `/hubs/logs`, is unchanged and still needs a credential.
2. `/hubs/links` can only join link groups, one link per connection, over WebSockets only,
   with 1 KB messages. The link must exist, and one address can hold 100 connections
   (`QikLog:Links:ConnectionsPerIp`). It does not change who can read a link: `GET /l/{id}/lines` already
   answers anyone who has the id.
3. History comes from `GET /l/{id}/lines`. After that, lines are pushed. If push is not
   available, the component re-reads every 5 seconds and tries push again every 30.
4. Log text is never treated as markup.
5. The address carries the major version (`v0`), so a breaking change cannot reach a page
   that already embeds it.
6. The bundle is committed under `www/public/embed/`, so the site builds as before. CI
   fails if it does not match the source.

## Moving to a CDN

The npm package holds the same files at `dist/qiklog-embed/`. Once it is published, the
script address becomes
`https://cdn.jsdelivr.net/npm/@qiklog/embed@0/dist/qiklog-embed/qiklog-embed.esm.js`
with no change to the component. The qiklog.com address keeps working.

## Conditions of Satisfaction

1. With auth enforcement on and no credential, a page receives the lines of the link it asks for and no others. (`LinkHubTests`)
2. The anonymous hub refuses source names, tenant group names and a second link. (`LinkHubTests`)
3. `/hubs/logs` still refuses a connection with no credential. (`SignalRHubAuthTests`)
4. Lines are neither lost nor doubled when they land during loading or while disconnected. (`link-stream.test.ts`)
5. With push blocked, lines still appear. (`link-stream.test.ts`)
6. An expired or unknown link says so and stops asking. (`link-stream.test.ts`)
7. The component works from another origin in plain HTML, React, Vue and Angular. (Checked by hand in Chromium, 2026-12-12)
