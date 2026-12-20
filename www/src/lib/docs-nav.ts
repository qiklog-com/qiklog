/** Docs navigation: real pages from src/content/docs, grouped; previews point at design pages. */
export interface NavItem {
  title: string;
  href: string;
  slug?: string;
  preview?: boolean;
}

export const DOC_GROUPS: { label: string; items: NavItem[] }[] = [
  {
    label: 'Start',
    items: [
      { title: 'Overview', slug: 'getting-started', href: '/docs/' },
      { title: 'Quickstart', slug: 'quickstart', href: '/docs/quickstart/' },
      { title: 'Log links', slug: 'log-links', href: '/docs/log-links/' },
    ],
  },
  {
    label: 'Send',
    items: [
      { title: 'Trace a request', slug: 'tracing', href: '/docs/tracing/' },
      { title: 'Serilog', slug: 'serilog', href: '/docs/serilog/' },
      { title: 'Ingest API', slug: 'ingest-api', href: '/docs/ingest-api/' },
    ],
  },
  {
    label: 'Read',
    items: [
      { title: 'Live tail', slug: 'live-tail', href: '/docs/live-tail/' },
      { title: 'CLI', slug: 'cli', href: '/docs/cli/' },
      { title: 'Embed a log', slug: 'embed', href: '/docs/embed/' },
    ],
  },
  {
    label: 'Account',
    items: [
      { title: 'API keys', slug: 'api-keys', href: '/docs/api-keys/' },
      { title: 'Manage UI', slug: '07-manage-ui', href: '/docs/07-manage-ui/' },
      { title: 'Billing', slug: '08-billing', href: '/docs/08-billing/' },
      { title: 'Architecture', slug: 'architecture', href: '/docs/architecture/' },
    ],
  },
  {
    label: 'Workflows',
    items: [
      { title: 'Claude skill', href: '/skill/' },
      { title: 'MCP server', href: '/agents/#mcp', preview: true },
      { title: 'Webhook catcher', href: '/webhooks/', preview: true },
      { title: 'Short link + QR', href: '/short-links/', preview: true },
      { title: 'Paying with x402', href: '/agents/#x402', preview: true },
    ],
  },
];

/** Real doc pages in reading order, for previous and next links. */
export const DOC_ORDER: NavItem[] = DOC_GROUPS.flatMap((group) => group.items.filter((item) => item.slug));
