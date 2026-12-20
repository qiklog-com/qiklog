# QikLog marketing site (www.qiklog.com)

Static landing page and **end-user documentation**. The product UI lives on `app.qiklog.com` (local `:5081`).

## Stack

- **[Astro](https://astro.build)** pages, with React islands for the live parts (demo feed, try-it demo, pricing tabs, /start)
- Tailwind CSS v4; the design system is in `src/styles/site.css` (dark first, `html.light` for light, `--live` green for live states and the primary button only)
- Geist and JetBrains Mono, self-hosted through `@fontsource-variable`
- The look comes from the Lovable design handoff (Dec 2026). The feed components in `src/components/qiklog/` and their demo data in `src/lib/qiklog/` started as Lovable's code
- Pages marked Preview or Planned (webhook catcher, short links, MCP, x402) are designs with sample data, not working features

## Commands

```bash
cd www
npm install
npm run dev      # http://localhost:4321
npm run build    # dist/
```

From repo root: `make www-dev` / `make www-build`.

## Environment

Copy `.env.example` → `.env` and set `PUBLIC_APP_URL` to your dashboard URL.

## Documentation

User-facing guides live in `src/content/docs/` as Markdown (Astro content collection). Pages render at `/docs/` with sidebar navigation and prev/next links.

| File | Topic |
|------|--------|
| `getting-started.md` | Concepts and learning path |
| `quickstart.md` | Docker local run |
| `ingest-api.md` | `POST /v1/logs` |
| `live-tail.md` | Browser tail viewer |
| `api-keys.md` | Auth and rate limits |
| `cli.md` | `qiklog` commands |

Add a doc: create a new `.md` with `title`, `description`, and `order` in frontmatter.

## Deploy

Build `dist/` and host on `www.qiklog.com`. Point DNS (CNAME) at your static host; keep the product on `app.qiklog.com`.
