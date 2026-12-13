import { describe, expect, it } from 'vitest';
import { parseLink } from './link';

const id = 'k7mq2x9d4fab';

describe('parseLink', () => {
  it.each([
    [id, 'https://api.qiklog.com'],
    [` https://qiklog.com/l/${id} `, 'https://api.qiklog.com'],
    [`https://www.qiklog.com/l/${id}/raw`, 'https://api.qiklog.com'],
    [`https://app.qiklog.com/l/${id}`, 'https://api.qiklog.com'],
    [`http://localhost:5080/l/${id}`, 'http://localhost:5080'],
  ])('Given %s Then it reads from %s', (link, api) => {
    expect(parseLink(link)).toEqual({ id, api });
  });

  it('Given an api url Then it wins over the link host', () => {
    expect(parseLink(`https://qiklog.com/l/${id}`, 'http://localhost:5080/')).toEqual({
      id,
      api: 'http://localhost:5080',
    });
  });

  it.each([undefined, '', 'demo', 'K7MQ2X9D4FAB', 'https://qiklog.com/tail/demo', `javascript:/l/${id}`, 'https://qiklog.com/l/short', '0000000lll1o'])(
    'Given %s Then it is not a link',
    (link) => {
      expect(parseLink(link)).toBeNull();
    },
  );

  it('Given a lookalike host Then it is not treated as qiklog.com', () => {
    expect(parseLink(`https://evilqiklog.com/l/${id}`)?.api).toBe('https://evilqiklog.com');
  });
});
