import { Component, Element, Event, EventEmitter, Host, Prop, State, Watch, h } from '@stencil/core';
import { LinkStream } from '../../stream/link-stream';
import { parseLink } from '../../stream/link';
import { createSignalRPush } from '../../stream/signalr-push';
import type { Level, LogLine, StreamStatus } from '../../stream/types';

const MAX_LINES = 500;

const LEVEL_LABELS: Record<Level, string> = {
  trace: 'TRACE',
  debug: 'DEBUG',
  info: 'INFO',
  warning: 'WARN',
  error: 'ERROR',
  critical: 'CRIT',
};

const STATUS_LABELS: Record<StreamStatus, string> = {
  connecting: 'connecting',
  live: 'live',
  polling: 'updating',
  offline: 'offline, retrying',
  expired: 'expired',
  missing: 'not found',
  invalid: 'not found',
};

const EMPTY_TEXT: Partial<Record<StreamStatus, string>> = {
  connecting: 'Connecting...',
  offline: 'Cannot reach the log right now.',
  expired: 'This log link has expired.',
  missing: 'This log link does not exist.',
  invalid: 'This is not a log link.',
};

interface Row extends LogLine {
  key: number;
}

/**
 * A live tail of one QikLog log link.
 *
 * @part header - the bar with the label and the status
 * @part lines - the scrolling area
 * @part line - one log line
 */
@Component({
  tag: 'qiklog-tail',
  styleUrl: 'qiklog-tail.css',
  shadow: true,
})
export class QiklogTail {
  private stream?: LinkStream;
  private viewport?: HTMLElement;
  private nextKey = 0;
  private loaded = false;
  /** Follow new lines until the reader scrolls up, and again once they return to the bottom. */
  private following = true;

  @Element() el!: HTMLElement;

  /** The log link to show: the whole address, or just its id. */
  @Prop() link?: string;

  /** Where to read from. Only needed for a self-hosted API on a different address than the link. */
  @Prop() apiUrl?: string;

  /** The name shown in the header. */
  @Prop() label = 'log';

  /** How many lines to keep on screen, up to 500. */
  @Prop() maxLines = MAX_LINES;

  /** `dark`, `light`, or `auto` to follow the visitor's system. */
  @Prop({ reflect: true }) theme: 'dark' | 'light' | 'auto' = 'dark';

  @State() rows: Row[] = [];
  @State() status: StreamStatus = 'connecting';

  /** A line arrived while the page was open. Lines that were already there do not fire this. */
  @Event({ bubbles: false }) qiklogLine!: EventEmitter<LogLine>;

  /** The connection changed state. */
  @Event({ bubbles: false }) qiklogStatus!: EventEmitter<StreamStatus>;

  // React and friends set properties just after the element is attached, before watchers
  // run. Starting once the element has loaded means the first start sees them.
  componentDidLoad() {
    this.loaded = true;
    this.restart();
  }

  /** The element was moved or put back. The first attach is handled by componentDidLoad. */
  connectedCallback() {
    if (this.loaded) this.restart();
  }

  disconnectedCallback() {
    this.stream?.stop();
    this.stream = undefined;
  }

  @Watch('link')
  @Watch('apiUrl')
  @Watch('maxLines')
  restart() {
    if (!this.loaded || !this.el.isConnected) return;
    this.stream?.stop();
    this.stream = undefined;
    this.rows = [];
    this.following = true;

    const target = parseLink(this.link, this.apiUrl);
    if (!target) {
      this.setStatus('invalid');
      return;
    }

    const maxLines = Math.min(MAX_LINES, Math.max(1, Math.floor(Number(this.maxLines)) || MAX_LINES));
    const stream = new LinkStream({
      target,
      maxLines,
      createPush: createSignalRPush,
      onStatus: (status) => this.setStatus(status),
      onLines: (lines, live) => {
        const added = lines.map((line) => ({ ...line, key: this.nextKey++ }));
        this.rows = [...this.rows, ...added].slice(-maxLines);
        if (live) lines.forEach((line) => this.qiklogLine.emit(line));
      },
    });
    this.stream = stream;
    void stream.start();
  }

  componentDidRender() {
    if (this.following && this.viewport) this.viewport.scrollTop = this.viewport.scrollHeight;
  }

  private setStatus(status: StreamStatus) {
    this.status = status;
    this.qiklogStatus.emit(status);
  }

  private onScroll = () => {
    const view = this.viewport;
    if (view) this.following = view.scrollHeight - view.scrollTop - view.clientHeight < 24;
  };

  render() {
    return (
      <Host>
        <div class="header" part="header">
          <span class="label">{this.label}</span>
          <span class="status" data-status={this.status} role="status">
            {STATUS_LABELS[this.status]}
          </span>
        </div>
        <div
          class="lines"
          part="lines"
          role="log"
          aria-label={this.label}
          tabindex="0"
          ref={(el) => (this.viewport = el)}
          onScroll={this.onScroll}
        >
          {this.rows.length === 0 && <p class="empty">{EMPTY_TEXT[this.status] ?? 'Waiting for the first line...'}</p>}
          {this.rows.map((row) => (
            <div class="line" part="line" key={row.key} data-level={row.level}>
              <time dateTime={row.timestamp}>{clock(row.timestamp)}</time>
              <span class="level">{LEVEL_LABELS[row.level]}</span>
              <span class="message">{row.message}</span>
            </div>
          ))}
        </div>
      </Host>
    );
  }
}

/** The visitor's local time, to the millisecond. */
function clock(timestamp: string): string {
  const date = new Date(timestamp);
  if (Number.isNaN(date.getTime())) return '';
  const pad = (value: number, size = 2) => String(value).padStart(size, '0');
  return `${pad(date.getHours())}:${pad(date.getMinutes())}:${pad(date.getSeconds())}.${pad(date.getMilliseconds(), 3)}`;
}
