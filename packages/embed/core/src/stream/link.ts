export const DEFAULT_API = 'https://api.qiklog.com';

export interface LinkTarget {
  id: string;
  api: string;
}

// Mirrors LogLinkId in src/QikLog.Core/Links/LogLinkId.cs.
const ID = /^[2-9a-hjkmnp-z]{12}$/;

/**
 * Accepts what people have on their clipboard: the whole address, or just the id.
 * A qiklog.com address always reads from the API host. Any other host is taken to be
 * a self-hosted API.
 */
export function parseLink(link: string | undefined, apiUrl?: string): LinkTarget | null {
  const value = link?.trim() ?? '';
  const override = apiUrl?.trim().replace(/\/+$/, '');
  if (ID.test(value)) return { id: value, api: override || DEFAULT_API };

  let url: URL;
  try {
    url = new URL(value);
  } catch {
    return null;
  }
  if (url.protocol !== 'https:' && url.protocol !== 'http:') return null;

  const id = /\/l\/([^/]+)(?:\/raw|\/lines)?\/?$/.exec(url.pathname)?.[1] ?? '';
  if (!ID.test(id)) return null;

  const ours = url.hostname === 'qiklog.com' || url.hostname.endsWith('.qiklog.com');
  return { id, api: override || (ours ? DEFAULT_API : url.origin) };
}
