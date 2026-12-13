import { reconcile, toLine, type Row } from './lines';
import type { LinkTarget } from './link';
import type { LogLine, StreamStatus } from './types';

/** The push side of a link. Kept small so tests can stand in for SignalR. */
export interface Push {
  /** Resolves once subscribed. Rejects when the connection cannot be made. */
  open(onLine: (raw: unknown) => void, onClosed: () => void): Promise<void>;
  close(): void;
}

export interface StreamOptions {
  target: LinkTarget;
  maxLines: number;
  /** Everything to show, oldest first, and the lines that arrived since the first load. */
  onRows(rows: Row[], arrived: LogLine[]): void;
  onStatus(status: StreamStatus): void;
  createPush(target: LinkTarget): Push;
  fetch?: typeof fetch;
  pollMs?: number;
  /** Pause before reconnecting after a live connection drops, plus up to twice that at random. */
  reconnectMs?: number;
  /** How many polls pass before the push connection is tried again. */
  pollsPerReconnect?: number;
}

const MAX_RETRY_MS = 30_000;

/**
 * Follows one log link: reads what is there, then listens for more.
 *
 * Every read replaces what is shown with what the server stored, so nothing is lost or
 * doubled when a line lands while history is loading or while the connection is down. If push is unavailable it re-reads on a timer.
 */
export class LinkStream {
  private shown: Row[] = [];
  private nextKey = 0;
  private push?: Push;
  private syncing?: Promise<void>;
  private again = false;
  private loaded = false;
  private status?: StreamStatus;
  private readonly abort = new AbortController();

  constructor(private readonly options: StreamOptions) {}

  async start(): Promise<void> {
    this.setStatus('connecting');
    await this.sync();

    const { pollMs = 5_000, reconnectMs = 1_000, pollsPerReconnect = 6 } = this.options;
    while (!this.stopped) {
      // A dropped connection is usually a blip or a deploy, so go straight back.
      // The random part keeps every viewer from returning in the same instant.
      while (await this.follow()) {
        this.setStatus('connecting');
        await this.wait(reconnectMs * (1 + 2 * Math.random()));
      }
      for (let i = 0; i < pollsPerReconnect && !this.stopped; i++) {
        this.setStatus('polling');
        await this.wait(pollMs);
        if (!globalThis.document?.hidden) await this.sync();
      }
    }
  }

  stop(): void {
    this.abort.abort();
    this.push?.close();
  }

  private get stopped(): boolean {
    return this.abort.signal.aborted;
  }

  /** Runs one push connection until it drops. False when it never went live. */
  private async follow(): Promise<boolean> {
    if (this.stopped) return false;
    const push = this.options.createPush(this.options.target);
    this.push = push;

    let closed: () => void = () => {};
    const dropped = new Promise<void>((resolve) => (closed = resolve));
    try {
      await push.open((raw) => this.receive(raw), closed);
      // Anything that landed between the last read and the subscription.
      await this.sync();
      if (this.stopped) return false;
      this.setStatus('live');
      await dropped;
      return !this.stopped;
    } catch {
      // No push from this network or this server. The caller polls instead.
      return false;
    } finally {
      push.close();
    }
  }

  private receive(raw: unknown): void {
    // Closing the connection is not instant, so a line can still come in after stop().
    if (this.stopped) return;
    // A read is running and may or may not include this line. Read once more after it.
    if (this.syncing) {
      this.again = true;
      return;
    }
    const line = toLine(raw);
    if (line) this.show([...this.shown, { ...line, key: this.nextKey++ }], [line]);
  }

  private sync(): Promise<void> {
    if (this.stopped) return Promise.resolve();
    if (this.syncing) {
      this.again = true;
      return this.syncing;
    }
    // Deferred so that `syncing` is set before the first read begins.
    this.syncing = Promise.resolve()
      .then(() => this.readUntilCurrent())
      .finally(() => (this.syncing = undefined));
    return this.syncing;
  }

  private async readUntilCurrent(): Promise<void> {
    let retryMs = 1_000;
    do {
      this.again = false;
      const history = await this.read();
      if (this.stopped) return;
      if (history) {
        const { rows, added } = reconcile(this.shown, history, () => this.nextKey++);
        this.show(rows, this.loaded ? added : []);
        this.loaded = true;
        retryMs = 1_000;
      } else {
        this.setStatus('offline');
        await this.wait(retryMs);
        retryMs = Math.min(retryMs * 2, MAX_RETRY_MS);
        this.again = true;
      }
    } while (this.again && !this.stopped);
  }

  /** The stored lines, or null when the server could not answer. Ends the stream on 404 and 410. */
  private async read(): Promise<LogLine[] | null> {
    const { target, maxLines } = this.options;
    try {
      const request = this.options.fetch ?? fetch;
      const response = await request(`${target.api}/l/${target.id}/lines?limit=${maxLines}`, {
        cache: 'no-store',
        credentials: 'omit',
        signal: this.abort.signal,
      });
      if (response.status === 404 || response.status === 410) {
        this.setStatus(response.status === 410 ? 'expired' : 'missing');
        this.stop();
        return null;
      }
      if (!response.ok) return null;

      const body: unknown = await response.json();
      return Array.isArray(body) ? body.map(toLine).filter((line) => line !== null) : null;
    } catch {
      return null;
    }
  }

  private show(rows: Row[], arrived: LogLine[]): void {
    this.shown = rows.slice(-this.options.maxLines);
    this.options.onRows(this.shown, arrived);
  }

  private setStatus(status: StreamStatus): void {
    if (this.stopped || status === this.status) return;
    this.status = status;
    this.options.onStatus(status);
  }

  private wait(ms: number): Promise<void> {
    return new Promise((resolve) => {
      if (this.stopped) return resolve();
      const done = () => {
        clearTimeout(timer);
        this.abort.signal.removeEventListener('abort', done);
        resolve();
      };
      const timer = setTimeout(done, ms);
      this.abort.signal.addEventListener('abort', done);
    });
  }
}
