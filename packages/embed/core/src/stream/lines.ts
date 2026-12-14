import { normalizeId } from './requests';
import type { Level, LogLine } from './types';

const LEVELS: readonly Level[] = ['trace', 'debug', 'info', 'warning', 'error', 'critical'];

/** The read endpoint sends level names and the hub sends numbers, so take both. */
export function toLine(raw: unknown): LogLine | null {
  if (typeof raw !== 'object' || raw === null) return null;
  const { level, message, timestamp, properties } = raw as Record<string, unknown>;
  if (typeof message !== 'string' || typeof timestamp !== 'string') return null;

  const name = typeof level === 'number' ? LEVELS[level] : LEVELS.find((l) => l === level);
  const line: LogLine = { level: name ?? 'info', message, timestamp };
  const correlationId = correlationOf(properties);
  if (correlationId) line.correlationId = correlationId;
  return line;
}

/** The CorrelationId property, matched without regard to case, as the server does. */
function correlationOf(properties: unknown): string | undefined {
  if (typeof properties !== 'object' || properties === null) return undefined;
  for (const [name, value] of Object.entries(properties)) {
    if (name.toLowerCase() === 'correlationid') return normalizeId(value);
  }
  return undefined;
}

export interface Row extends LogLine {
  /** Stays with the line for as long as it is on screen. */
  key: number;
}

/**
 * What to show after reading `history`, and which of those lines were not shown before.
 *
 * The server's order wins, because lines sent at the same moment can be pushed out of
 * order. Identical lines are matched one for one, so a repeated line is neither dropped
 * nor doubled. Pushed lines carry more timestamp digits than stored ones, so times are
 * compared in milliseconds.
 */
export function reconcile(
  shown: readonly Row[],
  history: readonly LogLine[],
  newKey: () => number,
): { rows: Row[]; added: Row[] } {
  const identity = (line: LogLine) => `${Date.parse(line.timestamp)} ${line.level} ${line.message}`;
  const known = new Map<string, Row[]>();
  for (const row of shown) {
    const id = identity(row);
    const same = known.get(id);
    if (same) same.push(row);
    else known.set(id, [row]);
  }

  const added: Row[] = [];
  const rows = history.map((line) => {
    const match = known.get(identity(line))?.shift();
    if (match) return match;
    const row = { ...line, key: newKey() };
    added.push(row);
    return row;
  });
  return { rows, added };
}
