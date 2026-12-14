import { describe, expect, it } from 'vitest';
import { toLine } from './lines';
import { buildItems, copyText, failed, headerOf, highlightSql, highlightStack, laneOf, normalizeId } from './requests';
import type { LogLine } from './types';

const at = (ms: number) => new Date(Date.UTC(2026, 11, 14, 8, 0, 0, ms)).toISOString();
const line = (message: string, ms: number, level: LogLine['level'] = 'info', correlationId?: string): LogLine => ({
  level,
  message,
  timestamp: at(ms),
  correlationId,
});

describe('toLine', () => {
  it('Given a stored line with a CorrelationId property, When read, Then the line carries the ID', () => {
    // Given / When
    const read = toLine({ level: 'info', message: 'a', timestamp: at(0), properties: { CorrelationId: ' 01M9RZ76 ' } });
    // Then
    expect(read?.correlationId).toBe('01M9RZ76');
  });

  it('Given a pushed line whose property name differs in case, When read, Then the ID is still found', () => {
    expect(toLine({ level: 2, message: 'a', timestamp: at(0), properties: { correlationId: 'abc' } })?.correlationId).toBe('abc');
  });

  it('Given an ID with characters QikLog does not accept, When read, Then the line has no ID', () => {
    expect(toLine({ level: 2, message: 'a', timestamp: at(0), properties: { CorrelationId: 'a b<c>' } })?.correlationId).toBeUndefined();
    expect(toLine({ level: 2, message: 'a', timestamp: at(0) })?.correlationId).toBeUndefined();
  });
});

describe('request cards', () => {
  it('Given lines from two requests and one without an ID, When grouped, Then each request is one card where it began', () => {
    // Given
    const rows = [line('a', 0, 'info', 'r1'), line('b', 1, 'info', 'r2'), line('c', 2), line('d', 3, 'info', 'r1')];
    // When
    const items = buildItems(rows, (row) => row.correlationId);
    // Then
    expect(items.map((item) => (item.kind === 'group' ? `${item.trace}:${item.rows.length}` : 'single'))).toEqual([
      'r1:2',
      'r2:1',
      'single',
    ]);
  });

  it('Given an ASP.NET request ID with a colon, When normalized, Then it is kept, like the server keeps it', () => {
    expect(normalizeId('0HN8F4T2R5G1K:00000001')).toBe('0HN8F4T2R5G1K:00000001');
    expect(normalizeId('x'.repeat(65))).toBeUndefined();
  });

  it('Given a failed checkout, When its header is read, Then it is POST /checkout 500 and failed', () => {
    // Given
    const rows = [line('Charging card', 0), line('POST /checkout 500 1160ms', 1200, 'error')];
    // When
    const header = headerOf(rows);
    // Then
    expect(header).toEqual({ title: 'POST /checkout', status: '500', durationMs: 1160 });
    expect(failed(rows, header)).toBe(true);
    expect(failed([line('GET / 200 4ms', 0)], headerOf([line('GET / 200 4ms', 0)]))).toBe(false);
  });

  it('Given EF Core, browser and app lines, When their lanes are read, Then they are sql, browser and server', () => {
    expect(laneOf('Executed DbCommand (18ms) [Parameters=[]]\nSELECT 1')).toBe('sql');
    expect(laneOf('GET /api/orders 200 790ms')).toBe('browser');
    expect(laneOf('Loading orders')).toBe('server');
  });

  it('Given a request, When copied, Then the text has a header and every line with level and lane', () => {
    const text = copyText('r1', [line('Loading', 0), line('GET /a 200 5ms', 5)], () => '08:00:00.000');
    expect(text).toBe('GET /a · 200 · 5ms · r1\n08:00:00.000 INFO  server  Loading\n08:00:00.000 INFO  browser GET /a 200 5ms');
  });
});

describe('highlighting', () => {
  it('Given SQL with markup in a string, When highlighted, Then it stays text and keywords are marked', () => {
    // Given / When
    const tokens = highlightSql(`SELECT "Name" FROM t WHERE x = '<img onerror=alert(1)>'`);
    // Then: tokens are plain text, never HTML
    expect(tokens.find((t) => t.cls === 'str')?.text).toBe(`'<img onerror=alert(1)>'`);
    expect(tokens.filter((t) => t.cls === 'kw').map((t) => t.text)).toEqual(['SELECT', 'FROM', 'WHERE']);
    expect(tokens.map((t) => t.text).join('')).toBe(`SELECT "Name" FROM t WHERE x = '<img onerror=alert(1)>'`);
  });

  it('Given a stack trace, When highlighted, Then the exception type and frames are marked and nothing is lost', () => {
    const text = 'System.NullReferenceException: boom\n   at Shop.Checkout() in /src/Checkout.cs:line 41';
    const tokens = highlightStack(text);
    expect(tokens.map((t) => t.text).join('')).toBe(text);
    expect(tokens.filter((t) => t.cls === 'type').map((t) => t.text)).toEqual(['System.NullReferenceException', 'Shop.Checkout()']);
    expect(tokens.find((t) => t.cls === 'num')?.text).toBe('41');
  });
});
