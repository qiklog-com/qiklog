import type { Level, LogLine } from './types';

const LEVELS: readonly Level[] = ['trace', 'debug', 'info', 'warning', 'error', 'critical'];

/** The read endpoint sends level names and the hub sends numbers, so take both. */
export function toLine(raw: unknown): LogLine | null {
  if (typeof raw !== 'object' || raw === null) return null;
  const { level, message, timestamp } = raw as Record<string, unknown>;
  if (typeof message !== 'string' || typeof timestamp !== 'string') return null;

  const name = typeof level === 'number' ? LEVELS[level] : LEVELS.find((l) => l === level);
  return { level: name ?? 'info', message, timestamp };
}

/**
 * The lines in `history` that come after the last one already shown.
 * Pushed lines carry more timestamp digits than stored ones, so compare milliseconds.
 */
export function newSince(shown: readonly LogLine[], history: readonly LogLine[]): LogLine[] {
  const last = shown.at(-1);
  if (!last) return [...history];

  const at = Date.parse(last.timestamp);
  const index = history.findLastIndex(
    (line) => line.message === last.message && line.level === last.level && Date.parse(line.timestamp) === at,
  );
  return history.slice(index + 1);
}
