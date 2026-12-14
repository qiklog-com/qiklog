import { Component, Element, Event, EventEmitter, Host, Prop, State, Watch, h } from '@stencil/core';
import { LinkStream } from '../../stream/link-stream';
import type { Row } from '../../stream/lines';
import { parseLink } from '../../stream/link';
import { createSignalRPush } from '../../stream/signalr-push';
import {
  buildItems,
  copyText,
  failed,
  foldLabel,
  headerOf,
  highlight,
  isError,
  kindOf,
  laneOf,
  levelText,
  startOf,
  type Token,
} from '../../stream/requests';
import type { LogLine, StreamStatus } from '../../stream/types';
import { Icon } from './icons';

const MAX_LINES = 500;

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

/**
 * A live tail of one QikLog log link.
 *
 * @part header - the bar with the label and the status
 * @part lines - the scrolling area
 * @part line - one log line
 * @part request - one request's card: the lines that share a correlation ID
 */
@Component({
  tag: 'qiklog-tail',
  styleUrl: 'qiklog-tail.css',
  shadow: true,
})
export class QiklogTail {
  private stream?: LinkStream;
  private viewport?: HTMLElement;
  private loaded = false;
  /** Follow new lines until the reader scrolls up, and again once they return to the bottom. */
  private following = true;
  private lastScrollTop = 0;
  private lastShownKey = -1;
  private resized?: ResizeObserver;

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

  /** Fold lines that share a correlation ID into request cards. Set `group-requests="false"` for flat lines. */
  @Prop() groupRequests = true;

  @State() rows: Row[] = [];
  @State() status: StreamStatus = 'connecting';
  /** Cards and message folds the reader opened or closed by hand, by request ID or row key. */
  @State() toggled: Record<string, boolean> = {};
  /** The request whose text was just copied, for the check mark. */
  @State() copied?: string;

  /** A line arrived while the page was open. Lines that were already there do not fire this. */
  @Event({ bubbles: false }) qiklogLine!: EventEmitter<LogLine>;

  /** The connection changed state. */
  @Event({ bubbles: false }) qiklogStatus!: EventEmitter<StreamStatus>;

  // React and friends set properties just after the element is attached, before watchers
  // run. Starting once the element has loaded means the first start sees them.
  componentDidLoad() {
    this.loaded = true;
    this.watchSize();
    this.restart();
  }

  /** The element was moved or put back. The first attach is handled by componentDidLoad. */
  connectedCallback() {
    if (!this.loaded) return;
    this.watchSize();
    this.restart();
  }

  disconnectedCallback() {
    this.resized?.disconnect();
    this.resized = undefined;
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
    this.toggled = {};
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
      onRows: (rows, arrived) => {
        this.rows = rows;
        arrived.forEach(({ level, message, timestamp }) => this.qiklogLine.emit({ level, message, timestamp }));
      },
    });
    this.stream = stream;
    void stream.start();
  }

  /** Follow only when lines arrive, so opening a card or a fold does not jump the view. */
  componentDidRender() {
    const newest = this.rows.length ? this.rows[this.rows.length - 1].key : -1;
    if (newest === this.lastShownKey) return;
    this.lastShownKey = newest;
    if (this.following && this.viewport) this.viewport.scrollTop = this.viewport.scrollHeight;
  }

  // Lines that load while the log is hidden, such as in a closed tab, have no height to
  // scroll. Catch up when it is shown or resized, unless the reader has scrolled up.
  private watchSize() {
    if (!this.viewport || typeof ResizeObserver === 'undefined') return;
    this.resized?.disconnect();
    this.resized = new ResizeObserver(() => {
      const view = this.viewport;
      if (view && view.clientHeight > 0 && this.following) view.scrollTop = view.scrollHeight;
    });
    this.resized.observe(this.viewport);
  }

  private setStatus(status: StreamStatus) {
    this.status = status;
    this.qiklogStatus.emit(status);
  }

  // Only scrolling up pauses following, and scrolling back down near the bottom resumes it,
  // so a line that lands while the reader scrolls down cannot leave following stuck off.
  private onScroll = () => {
    const view = this.viewport;
    if (!view) return;
    const top = view.scrollTop;
    const gap = view.scrollHeight - top - view.clientHeight;
    if (top < this.lastScrollTop - 1 && gap > 24) this.following = false;
    else if (top > this.lastScrollTop && gap < view.clientHeight / 2) this.following = true;
    this.lastScrollTop = top;
  };

  private isOpen(key: string, byDefault: boolean): boolean {
    return this.toggled[key] ?? byDefault;
  }

  private toggle(key: string, byDefault: boolean) {
    this.toggled = { ...this.toggled, [key]: !this.isOpen(key, byDefault) };
  }

  private async copy(trace: string, text: string) {
    try {
      await navigator.clipboard.writeText(text);
      this.copied = trace;
      setTimeout(() => {
        if (this.copied === trace) this.copied = undefined;
      }, 1500);
    } catch {
      // No clipboard access (an iframe without permission): nothing to show.
    }
  }

  private renderTokens(tokens: Token[]) {
    return tokens.map((token) => (token.cls ? <span class={`tok-${token.cls}`}>{token.text}</span> : token.text));
  }

  /** The message's first line, highlighted. Further lines fold under a toggle that starts open for errors. */
  private renderMessage(row: Row) {
    const kind = kindOf(row.message);
    const nl = row.message.indexOf('\n');
    const first = (nl < 0 ? row.message : row.message.slice(0, nl)).replace(/\r$/, '');
    const rest = nl < 0 ? '' : row.message.slice(nl + 1).trimEnd();
    const key = `m${row.key}`;
    const open = rest ? this.isOpen(key, isError(row.level)) : false;
    return (
      <span class="message">
        {this.renderTokens(highlight(first, kind))}
        {rest && (
          <button type="button" class="fold" aria-expanded={open ? 'true' : 'false'} onClick={() => this.toggle(key, isError(row.level))}>
            <Icon name={open ? 'chevronDown' : 'chevronRight'} class="chev" />
            {foldLabel(rest, kind)}
          </button>
        )}
        {open && (
          <pre class="detail" data-kind={kind}>
            {this.renderTokens(highlight(rest, kind))}
          </pre>
        )}
      </span>
    );
  }

  private renderLevel(row: Row) {
    return (
      <span class="level" title={levelText(row.level)}>
        <Icon name={row.level} />
        <span class="sr">{levelText(row.level)}</span>
      </span>
    );
  }

  private renderLine(row: Row) {
    return (
      <div class="line" part="line" key={row.key} data-level={row.level}>
        <time dateTime={row.timestamp}>{clock(row.timestamp)}</time>
        {this.renderLevel(row)}
        {this.renderMessage(row)}
      </div>
    );
  }

  private renderRequest(trace: string, rows: Row[], newest: boolean) {
    const header = headerOf(rows);
    const bad = failed(rows, header);
    const open = this.isOpen(`r${trace}`, bad || newest);
    const start = startOf(rows);
    const errors = rows.filter((row) => isError(row.level)).length;
    const warnings = rows.filter((row) => row.level === 'warning').length;
    let summary = rows.length === 1 ? '1 line' : `${rows.length} lines`;
    if (errors) summary += errors === 1 ? ' · 1 error' : ` · ${errors} errors`;
    if (warnings) summary += warnings === 1 ? ' · 1 warning' : ` · ${warnings} warnings`;
    return (
      <section class="request" part="request" key={`r${trace}`} data-failed={bad ? 'true' : 'false'} data-trace={trace}>
        <div class="request-head">
          <button type="button" class="request-toggle" aria-expanded={open ? 'true' : 'false'} onClick={() => this.toggle(`r${trace}`, bad || newest)}>
            <Icon name={open ? 'chevronDown' : 'chevronRight'} class="chev" />
            <time dateTime={new Date(start).toISOString()}>{clock(new Date(start).toISOString())}</time>
            <span class="request-title">{header.title}</span>
            {header.status && <span class="request-status">{header.status}</span>}
            {header.durationMs !== undefined && <span class="request-dur">{header.durationMs}ms</span>}
            <span class="request-summary">{summary}</span>
          </button>
          <button
            type="button"
            class="request-copy"
            title="Copy this request"
            aria-label={`Copy request ${trace}`}
            data-copied={this.copied === trace ? '' : undefined}
            onClick={() => void this.copy(trace, copyText(trace, rows, clock))}
          >
            <Icon name={this.copied === trace ? 'check' : 'copy'} />
          </button>
        </div>
        {open && (
          <div class="request-lines">
            {rows.map((row) => (
              <div class="line" part="line" key={row.key} data-level={row.level}>
                <span class="offset">+{Math.max(0, Date.parse(row.timestamp) - start)}ms</span>
                <span class="lane" data-lane={laneOf(row.message)} title={laneOf(row.message)}>
                  <Icon name={laneOf(row.message)} />
                  <span class="sr">{laneOf(row.message)}</span>
                </span>
                {this.renderLevel(row)}
                {this.renderMessage(row)}
              </div>
            ))}
          </div>
        )}
      </section>
    );
  }

  private renderRows() {
    if (!this.groupRequests) return this.rows.map((row) => this.renderLine(row));
    const items = buildItems(this.rows, (row) => row.correlationId);
    const newest = [...items].reverse().find((item) => item.kind === 'group');
    return items.map((item) =>
      item.kind === 'group' ? this.renderRequest(item.trace, item.rows, item === newest) : this.renderLine(item.row),
    );
  }

  render() {
    return (
      <Host>
        <div class="frame">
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
            {this.renderRows()}
          </div>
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
