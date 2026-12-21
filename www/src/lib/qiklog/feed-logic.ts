import { LEVELS, SOURCES, type FeedFilter, type Level, type LogLine, type Source } from "./types";

const RANK: Record<Level, number> = { trace: 0, debug: 1, info: 2, warn: 3, error: 4 };

export const DEFAULT_FILTER: FeedFilter = { levels: [...LEVELS], sources: [...SOURCES], query: "" };

export interface RequestGroup {
  kind: "request";
  key: string;
  correlationId: string;
  lines: LogLine[];
  method: string | undefined;
  path: string | undefined;
  status: number | undefined;
  durationMs: number | undefined;
  startTs: number;
  lastTs: number;
  level: Level;
  errorCount: number;
  warnCount: number;
}

export interface SingleLine {
  kind: "line";
  key: string;
  line: LogLine;
}

export type FeedItem = RequestGroup | SingleLine;
export type VisibleItem = (RequestGroup & { visibleLines: LogLine[] }) | SingleLine;

/** Lines that share a correlation id become one request, in order of first appearance. */
export function groupLines(lines: LogLine[]): FeedItem[] {
  const items: FeedItem[] = [];
  const byId = new Map<string, RequestGroup>();
  for (const line of lines) {
    const id = line.correlationId;
    if (!id) {
      items.push({ kind: "line", key: line.id, line });
      continue;
    }
    let group = byId.get(id);
    if (!group) {
      group = {
        kind: "request",
        key: `req-${id}`,
        correlationId: id,
        lines: [],
        method: undefined,
        path: undefined,
        status: undefined,
        durationMs: undefined,
        startTs: line.ts,
        lastTs: line.ts,
        level: line.level,
        errorCount: 0,
        warnCount: 0,
      };
      byId.set(id, group);
      items.push(group);
    }
    group.lines.push(line);
    group.startTs = Math.min(group.startTs, line.ts);
    group.lastTs = Math.max(group.lastTs, line.ts);
    if (RANK[line.level] > RANK[group.level]) group.level = line.level;
    if (line.level === "error") group.errorCount += 1;
    if (line.level === "warn") group.warnCount += 1;
    const http = line.http;
    if (http) {
      group.method ??= http.method;
      group.path ??= http.path;
      if (http.status !== undefined) group.status = http.status;
      if (http.durationMs !== undefined) {
        group.durationMs = Math.max(group.durationMs ?? 0, http.durationMs);
      }
    }
  }
  return items;
}

function lineText(line: LogLine): string {
  const parts = [line.message, line.category ?? "", line.correlationId ?? ""];
  const payload = line.payload;
  if (payload?.kind === "sql") parts.push(payload.sql);
  if (payload?.kind === "json") parts.push(JSON.stringify(payload.value));
  if (payload?.kind === "stack") parts.push(payload.type, payload.message, ...payload.frames);
  return parts.join("\n").toLowerCase();
}

/** Keeps the lines that pass every filter; a request stays while at least one of its lines does. */
export function filterItems(items: FeedItem[], filter: FeedFilter): VisibleItem[] {
  const query = filter.query.trim().toLowerCase();
  const passes = (line: LogLine, skipQuery: boolean) =>
    filter.levels.includes(line.level) &&
    filter.sources.includes(line.source) &&
    (skipQuery || query === "" || lineText(line).includes(query));

  const out: VisibleItem[] = [];
  for (const item of items) {
    if (item.kind === "line") {
      if (filter.correlationId) continue;
      if (passes(item.line, false)) out.push(item);
      continue;
    }
    if (filter.correlationId && item.correlationId !== filter.correlationId) continue;
    const head = `${item.method ?? ""} ${item.path ?? ""} ${item.status ?? ""}`.toLowerCase();
    const headMatches = query !== "" && head.includes(query);
    const visibleLines = item.lines.filter((line) => passes(line, headMatches));
    if (visibleLines.length > 0) out.push({ ...item, visibleLines });
  }
  return out;
}

export interface TimelineSegment {
  source: Source;
  /** Fractions of the whole request, from 0 to 1. */
  start: number;
  end: number;
  ms: number;
}

/** Each line with a duration is a span that ends when the line was written. */
export function timelineSegments(lines: LogLine[]): { totalMs: number; segments: TimelineSegment[] } {
  const spans = lines
    .filter((line) => (line.durationMs ?? 0) > 0)
    .map((line) => ({ source: line.source, start: line.ts - (line.durationMs ?? 0), end: line.ts }));
  if (spans.length === 0) return { totalMs: 0, segments: [] };
  const min = Math.min(...spans.map((span) => span.start));
  const max = Math.max(...spans.map((span) => span.end));
  const total = Math.max(1, max - min);
  return {
    totalMs: max - min,
    segments: spans.map((span) => ({
      source: span.source,
      start: (span.start - min) / total,
      end: (span.end - min) / total,
      ms: span.end - span.start,
    })),
  };
}

/** Lines per second for the last `buckets` seconds; the last entry is the most recent second. */
export function linesPerSecond(timestamps: number[], now: number, buckets: number): number[] {
  const out = Array.from({ length: buckets }, () => 0);
  for (const ts of timestamps) {
    const age = now - ts;
    if (age < 0) continue;
    const index = buckets - 1 - Math.floor(age / 1000);
    if (index >= 0 && index < buckets) out[index] = (out[index] ?? 0) + 1;
  }
  return out;
}

export type HealthStatus = "idle" | "healthy" | "warn" | "error";

export function healthSummary(
  lines: LogLine[],
  now: number,
  windowMs = 60_000,
): { status: HealthStatus; errors: number; warns: number } {
  let errors = 0;
  let warns = 0;
  let recent = 0;
  for (const line of lines) {
    if (now - line.ts > windowMs) continue;
    recent += 1;
    if (line.level === "error") errors += 1;
    if (line.level === "warn") warns += 1;
  }
  const status: HealthStatus =
    errors > 0 ? "error" : warns > 0 ? "warn" : recent > 0 ? "healthy" : "idle";
  return { status, errors, warns };
}

export function formatRelative(ts: number, now: number): string {
  const seconds = Math.floor((now - ts) / 1000);
  if (seconds < 2) return "now";
  if (seconds < 60) return `${seconds}s ago`;
  const minutes = Math.floor(seconds / 60);
  if (minutes < 60) return `${minutes}m ago`;
  const hours = Math.floor(minutes / 60);
  if (hours < 24) return `${hours}h ago`;
  return `${Math.floor(hours / 24)}d ago`;
}

export function formatDuration(ms: number): string {
  if (ms < 1000) return `${Math.round(ms)}ms`;
  return `${(ms / 1000).toFixed(2)}s`;
}

export function formatExact(ts: number): string {
  const date = new Date(ts);
  const pad = (value: number, size = 2) => String(value).padStart(size, "0");
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())} ${pad(date.getHours())}:${pad(date.getMinutes())}:${pad(date.getSeconds())}.${pad(date.getMilliseconds(), 3)}`;
}
