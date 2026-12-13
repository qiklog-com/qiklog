import { afterEach, describe, expect, it, vi } from 'vitest';
import { LinkStream, type Push } from './link-stream';
import type { StreamStatus } from './types';

const at = (ms: number) => new Date(Date.UTC(2026, 11, 12, 20, 0, 0, ms)).toISOString();
const stored = (message: string, ms: number) => ({ source: 'link-x', level: 'info', message, timestamp: at(ms) });
/** What the hub sends: a numeric level and more timestamp digits. */
const pushed = (message: string, ms: number) => ({
  source: 'link-x',
  level: 2,
  message,
  timestamp: at(ms).replace('Z', '4567+00:00'),
});

class FakePush implements Push {
  send: (raw: unknown) => void = () => {};
  drop: () => void = () => {};
  constructor(private readonly works: () => boolean) {}
  async open(onLine: (raw: unknown) => void, onClosed: () => void) {
    if (!this.works()) throw new Error('no push');
    this.send = onLine;
    this.drop = onClosed;
  }
  close() {
    this.drop();
  }
}

function setup(options: { pushWorks?: boolean; lines?: unknown[]; status?: number } = {}) {
  const server = { lines: [] as unknown[], status: 200, pushWorks: true, ...options };
  const pushes: FakePush[] = [];
  const shown: string[] = [];
  const live: string[] = [];
  const statuses: StreamStatus[] = [];
  const request = vi.fn(async () => new Response(JSON.stringify(server.lines), { status: server.status }));
  const stream = new LinkStream({
    target: { id: 'k7mq2x9d4fab', api: 'https://api.test' },
    maxLines: 500,
    pollMs: 10,
    reconnectMs: 1,
    pollsPerReconnect: 2,
    fetch: request as unknown as typeof fetch,
    createPush: () => {
      const push = new FakePush(() => server.pushWorks);
      pushes.push(push);
      return push;
    },
    onStatus: (status) => statuses.push(status),
    onRows: (rows, arrived) => {
      shown.splice(0, shown.length, ...rows.map((r) => r.message));
      live.push(...arrived.map((l) => l.message));
    },
  });
  started.push(stream);
  return { server, pushes, shown, live, statuses, request, stream };
}

const started: LinkStream[] = [];
afterEach(() => started.splice(0).forEach((s) => s.stop()));

describe('LinkStream', () => {
  it('Given a link with lines When it opens Then it shows them, goes live, and adds pushed lines', async () => {
    const t = setup({ lines: [stored('first', 1)] });
    void t.stream.start();
    await vi.waitFor(() => expect(t.statuses.at(-1)).toBe('live'));

    t.pushes[0].send(pushed('second', 2));

    expect(t.shown).toEqual(['first', 'second']);
    expect(t.live).toEqual(['second']);
  });

  it('Given a line lands between the first read and the subscription Then it is shown once', async () => {
    const t = setup({ lines: [stored('first', 1)] });
    t.request.mockImplementationOnce(async () => {
      const body = JSON.stringify(t.server.lines);
      t.server.lines = [...t.server.lines, stored('gap', 2)];
      return new Response(body);
    });
    void t.stream.start();
    await vi.waitFor(() => expect(t.statuses.at(-1)).toBe('live'));

    expect(t.shown).toEqual(['first', 'gap']);
  });

  it('Given a line is pushed while history is loading Then it is neither lost nor doubled', async () => {
    const t = setup();
    t.request.mockImplementationOnce(async () => new Response('[]'));
    // The second read answers from before the line was stored, then the push arrives.
    t.request.mockImplementationOnce(async () => {
      t.server.lines = [stored('racing', 5)];
      t.pushes[0].send(pushed('racing', 5));
      return new Response('[]');
    });
    void t.stream.start();
    await vi.waitFor(() => expect(t.statuses.at(-1)).toBe('live'));

    expect(t.shown).toEqual(['racing']);
  });

  it('Given a live tail When the connection drops Then lines sent meanwhile appear after it reconnects', async () => {
    const t = setup();
    void t.stream.start();
    await vi.waitFor(() => expect(t.statuses.at(-1)).toBe('live'));
    t.pushes[0].send(pushed('before', 1));
    t.server.lines = [stored('before', 1), stored('during', 2)];

    t.pushes[0].drop();
    await vi.waitFor(() => expect(t.pushes).toHaveLength(2));
    await vi.waitFor(() => expect(t.statuses.at(-1)).toBe('live'));

    expect(t.shown).toEqual(['before', 'during']);
  });

  it('Given two lines are pushed out of order When it reconnects Then each is shown once, in stored order', async () => {
    const t = setup();
    void t.stream.start();
    await vi.waitFor(() => expect(t.statuses.at(-1)).toBe('live'));
    t.pushes[0].send(pushed('b', 2));
    t.pushes[0].send(pushed('a', 1));
    t.server.lines = [stored('a', 1), stored('b', 2)];

    t.pushes[0].drop();
    await vi.waitFor(() => expect(t.pushes).toHaveLength(2));
    await vi.waitFor(() => expect(t.statuses.at(-1)).toBe('live'));

    expect(t.shown).toEqual(['a', 'b']);
    expect(t.live).toEqual(['b', 'a']);
  });

  it('Given identical lines with one timestamp When only the first was pushed Then the second still appears', async () => {
    const t = setup();
    void t.stream.start();
    await vi.waitFor(() => expect(t.statuses.at(-1)).toBe('live'));
    t.pushes[0].send(pushed('retry', 1));
    t.server.lines = [stored('retry', 1), stored('retry', 1)];

    t.pushes[0].drop();
    await vi.waitFor(() => expect(t.shown).toEqual(['retry', 'retry']));
    expect(t.live).toEqual(['retry', 'retry']);
  });

  it('Given the element is removed When a line was already on its way Then it is ignored', async () => {
    const t = setup();
    void t.stream.start();
    await vi.waitFor(() => expect(t.statuses.at(-1)).toBe('live'));

    t.stream.stop();
    t.pushes[0].send(pushed('late', 1));

    expect(t.shown).toEqual([]);
    expect(t.live).toEqual([]);
  });

  it('Given push is unavailable Then it polls, and goes live once push works', async () => {
    const t = setup({ pushWorks: false });
    void t.stream.start();
    await vi.waitFor(() => expect(t.statuses.at(-1)).toBe('polling'));
    t.server.lines = [stored('polled', 1)];
    await vi.waitFor(() => expect(t.live).toEqual(['polled']));

    t.server.pushWorks = true;
    await vi.waitFor(() => expect(t.statuses.at(-1)).toBe('live'));
    expect(t.shown).toEqual(['polled']);
  });

  it.each([
    [404, 'missing'],
    [410, 'expired'],
  ])('Given the server answers %i Then it says %s and stops asking', async (status, expected) => {
    const t = setup({ status });
    void t.stream.start();
    await vi.waitFor(() => expect(t.statuses.at(-1)).toBe(expected));
    const calls = t.request.mock.calls.length;

    await new Promise((resolve) => setTimeout(resolve, 40));
    expect(t.request).toHaveBeenCalledTimes(calls);
    expect(t.statuses.at(-1)).toBe(expected);
  });

  it('Given the element is removed Then nothing is read or reported again', async () => {
    const t = setup({ pushWorks: false });
    void t.stream.start();
    await vi.waitFor(() => expect(t.statuses.at(-1)).toBe('polling'));
    t.stream.stop();
    const calls = t.request.mock.calls.length;
    t.server.lines = [stored('late', 1)];

    await new Promise((resolve) => setTimeout(resolve, 40));
    expect(t.request).toHaveBeenCalledTimes(calls);
    expect(t.shown).toEqual([]);
  });
});
