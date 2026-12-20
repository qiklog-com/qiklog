/** Where the dashboard and the API live. Set PUBLIC_APP_URL and PUBLIC_API_URL at build time. */
export const appUrl = (import.meta.env.PUBLIC_APP_URL ?? 'http://localhost:5081').replace(/\/$/, '');
export const apiUrl = (
  import.meta.env.PUBLIC_API_URL ?? (import.meta.env.PROD ? 'https://api.qiklog.com' : 'http://localhost:5080')
).replace(/\/$/, '');

export const signInUrl = `${appUrl}/login`;
export const signUpUrl = `${appUrl}/signup`;
export const billingUrl = `${appUrl}/billing`;

export const PRODUCT_LINKS = [
  { href: '/#see-it-live', label: 'Live logs', note: 'Lines from browser, server and SQL', preview: false },
  { href: '/webhooks/', label: 'Webhook catcher', note: 'See callbacks as they arrive', preview: true },
  { href: '/short-links/', label: 'Short links + QR', note: 'Watch clicks land like logs', preview: true },
] as const;

export const NAV_LINKS = [
  { href: '/agents/', label: 'Agents' },
  { href: '/pricing/', label: 'Pricing' },
  { href: '/docs/', label: 'Docs' },
  { href: '/changelog/', label: 'Changelog' },
] as const;
