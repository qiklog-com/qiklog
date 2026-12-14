import type { Level, LogLine } from './types';

/**
 * Request cards for the embed: the same rules as the web app's live tail
 * (src/QikLog.Web/Tail/TailGrouping.cs and LogSyntax.cs). Keep the two in step.
 */

export type Lane = 'browser' | 'server' | 'sql';

export interface RequestHeader {
  /** Method and path, such as `GET /api/cart/1`, or the first line's text. */
  title: string;
  /** The status code or outcome (`failed`, `aborted`), when known. */
  status?: string;
  durationMs?: number;
}

export type Item<T> = { kind: 'single'; row: T } | { kind: 'group'; trace: string; rows: T[] };

const EF_COMMAND = /^(?:Executed|Failed executing) DbCommand \((\d+)ms\)/;
const SQL_STATEMENT = /^(?:SELECT|INSERT|UPDATE|DELETE|MERGE|WITH)\s/i;
// The browser script's line: METHOD path status|failed|aborted Nms. Nothing else on the line.
const BROWSER_REQUEST = /^(GET|POST|PUT|PATCH|DELETE|HEAD|OPTIONS) (\S+) (\d{1,3}|failed|aborted) (\d+)ms$/;
const LEVEL_RANK: Record<Level, number> = { trace: 0, debug: 1, info: 2, warning: 3, error: 4, critical: 5 };

/** The ID, or undefined when it is not 1 to 64 characters from `A-Z a-z 0-9 . _ - :`. Same rule as the server. */
export function normalizeId(value: unknown): string | undefined {
  if (typeof value !== 'string') return undefined;
  const id = value.trim();
  return /^[A-Za-z0-9._:-]{1,64}$/.test(id) ? id : undefined;
}

/** Folds lines that share an ID into one group, placed where its first line arrived. */
export function buildItems<T>(rows: readonly T[], traceOf: (row: T) => string | undefined): Item<T>[] {
  const items: Item<T>[] = [];
  const groups = new Map<string, T[]>();
  for (const row of rows) {
    const trace = traceOf(row);
    if (!trace) {
      items.push({ kind: 'single', row });
      continue;
    }
    const group = groups.get(trace);
    if (group) {
      group.push(row);
      continue;
    }
    const list = [row];
    groups.set(trace, list);
    items.push({ kind: 'group', trace, rows: list });
  }
  return items;
}

export function firstLine(message: string): string {
  const nl = message.indexOf('\n');
  return (nl < 0 ? message : message.slice(0, nl)).replace(/\r$/, '');
}

export function laneOf(message: string): Lane {
  const text = message.trimStart();
  if (EF_COMMAND.test(text) || SQL_STATEMENT.test(text)) return 'sql';
  return BROWSER_REQUEST.test(text.trim()) ? 'browser' : 'server';
}

export function headerOf(lines: readonly LogLine[]): RequestHeader {
  for (const line of lines) {
    const m = BROWSER_REQUEST.exec(line.message.trim());
    if (m) return { title: `${m[1]} ${m[2]}`, status: m[3], durationMs: Number(m[4]) };
  }
  return { title: lines.length ? firstLine(lines[0].message) : '' };
}

export function isError(level: Level): boolean {
  return LEVEL_RANK[level] >= LEVEL_RANK.error;
}

/** True when any line is an error, or the request ended in 5xx or never finished. */
export function failed(lines: readonly LogLine[], header: RequestHeader): boolean {
  if (lines.some((line) => isError(line.level))) return true;
  const status = header.status;
  return status === 'failed' || (status !== undefined && /^\d+$/.test(status) && Number(status) >= 500);
}

/** How long a line says it took: `Executed DbCommand (31ms)` or a trailing `74ms`. */
export function durationOf(message: string): number | undefined {
  const line = firstLine(message);
  const m = EF_COMMAND.exec(line);
  if (m) return Number(m[1]);
  const b = BROWSER_REQUEST.exec(line.trim());
  return b ? Number(b[4]) : undefined;
}

/** When the request started: the earliest line, less any time it says it took. */
export function startOf(lines: readonly LogLine[]): number {
  return Math.min(...lines.map((line) => Date.parse(line.timestamp) - (durationOf(line.message) ?? 0)));
}

const LEVEL_TEXT: Record<Level, string> = {
  trace: 'TRACE',
  debug: 'DEBUG',
  info: 'INFO',
  warning: 'WARN',
  error: 'ERROR',
  critical: 'CRIT',
};

export function levelText(level: Level): string {
  return LEVEL_TEXT[level];
}

/** Plain text for the clipboard: a header line, then each line with time, level, lane and message. */
export function copyText(trace: string, lines: readonly LogLine[], time: (timestamp: string) => string): string {
  const header = headerOf(lines);
  let text = header.title;
  if (header.status) text += ` · ${header.status}`;
  if (header.durationMs !== undefined) text += ` · ${header.durationMs}ms`;
  text += ` · ${trace}\n`;
  for (const line of lines) {
    text += `${time(line.timestamp)} ${levelText(line.level).padEnd(5)} ${laneOf(line.message).padEnd(7)} ${line.message}\n`;
  }
  return text.replace(/\n+$/, '');
}

// ---- Highlighting. Tokens are rendered as text nodes, so log text is never parsed as HTML.

export type TextKind = 'plain' | 'sql' | 'stack';
export interface Token {
  text: string;
  cls?: 'kw' | 'str' | 'num' | 'var' | 'punct' | 'type' | 'url' | 'key';
}

const SQL_KEYWORDS = new Set(
  (
    'SELECT FROM WHERE AND OR NOT NULL IS IN AS ON JOIN LEFT RIGHT INNER OUTER CROSS APPLY FULL ORDER BY GROUP HAVING ' +
    'LIMIT OFFSET FETCH NEXT ROWS ONLY TOP DISTINCT INSERT INTO VALUES UPDATE SET DELETE MERGE USING MATCHED RETURNING ' +
    'OUTPUT INSERTED DELETED WITH UNION ALL EXISTS CASE WHEN THEN ELSE END ASC DESC LIKE BETWEEN CAST COUNT COALESCE ' +
    'BEGIN COMMIT ROLLBACK CREATE TABLE ALTER DROP INDEX PRIMARY KEY FOREIGN REFERENCES DEFAULT TRUE FALSE'
  ).split(' '),
);

export function kindOf(message: string): TextKind {
  if (/^\s+at \S/m.test(message)) return 'stack';
  const text = message.trimStart();
  return /^(?:Executed|Failed executing) DbCommand/.test(text) || SQL_STATEMENT.test(text) ? 'sql' : 'plain';
}

export function highlight(text: string, kind: TextKind): Token[] {
  if (kind === 'sql') return highlightSql(text);
  if (kind === 'stack') return highlightStack(text);
  return [{ text }];
}

const isLetter = (c: string) => /[A-Za-z]/.test(c);
const isDigit = (c: string) => c >= '0' && c <= '9';
const isWord = (c: string) => /[A-Za-z0-9_]/.test(c);

export function highlightSql(sql: string): Token[] {
  const out: Token[] = [];
  const plain = (text: string) => {
    const last = out[out.length - 1];
    if (last && !last.cls) last.text += text;
    else out.push({ text });
  };
  let i = 0;
  while (i < sql.length) {
    const c = sql[i];
    if (c === "'" || c === '"' || c === '`' || (c === '[' && /^\[[\w ]+\]/.test(sql.slice(i)))) {
      const end = readQuoted(sql, i, c === '[' ? ']' : c);
      out.push({ text: sql.slice(i, end), cls: c === "'" ? 'str' : 'key' });
      i = end;
      continue;
    }
    if (c === '-' && sql[i + 1] === '-') {
      let end = sql.indexOf('\n', i);
      if (end < 0) end = sql.length;
      out.push({ text: sql.slice(i, end), cls: 'punct' });
      i = end;
      continue;
    }
    if ((c === '@' || c === ':' || c === '$') && i + 1 < sql.length && isWord(sql[i + 1])) {
      let end = i + 1;
      while (end < sql.length && isWord(sql[end])) end++;
      out.push({ text: sql.slice(i, end), cls: 'var' });
      i = end;
      continue;
    }
    if (isLetter(c) || c === '_') {
      let end = i + 1;
      while (end < sql.length && isWord(sql[end])) end++;
      const word = sql.slice(i, end);
      if (SQL_KEYWORDS.has(word.toUpperCase())) out.push({ text: word, cls: 'kw' });
      else plain(word);
      i = end;
      continue;
    }
    if (isDigit(c)) {
      let end = i + 1;
      while (end < sql.length && (isDigit(sql[end]) || sql[end] === '.')) end++;
      out.push({ text: sql.slice(i, end), cls: 'num' });
      i = end;
      continue;
    }
    if ('(),;.=<>*+'.includes(c)) out.push({ text: c, cls: 'punct' });
    else plain(c);
    i++;
  }
  return out;
}

function readQuoted(text: string, i: number, close: string): number {
  let j = i + 1;
  while (j < text.length) {
    if (text[j] === close) {
      // SQL escapes a quote by doubling it.
      if (text[j + 1] === close && close !== ']') {
        j += 2;
        continue;
      }
      return j + 1;
    }
    j++;
  }
  return text.length;
}

const FRAME = /^(\s+)at (.+?)(?: in (.+):line (\d+))?$/;
const EXCEPTION = /^(\s*(?:---> )?)([A-Za-z_][\w.`]*(?:Exception|Error))((?::.*)?)$/;

export function highlightStack(text: string): Token[] {
  const out: Token[] = [];
  text.split('\n').forEach((raw, n) => {
    if (n > 0) out.push({ text: '\n' });
    const line = raw.replace(/\r$/, '');
    const frame = FRAME.exec(line);
    if (frame) {
      out.push({ text: frame[1] }, { text: 'at', cls: 'kw' }, { text: ' ' }, { text: frame[2], cls: 'type' });
      if (frame[3] !== undefined) {
        out.push(
          { text: ' ' },
          { text: 'in', cls: 'kw' },
          { text: ' ' },
          { text: frame[3], cls: 'url' },
          { text: ':line', cls: 'punct' },
          { text: ' ' },
          { text: frame[4], cls: 'num' },
        );
      }
      return;
    }
    const exception = EXCEPTION.exec(line);
    if (exception) {
      out.push({ text: exception[1] }, { text: exception[2], cls: 'type' }, { text: exception[3] });
      return;
    }
    out.push({ text: line });
  });
  return out.filter((token) => token.text.length > 0);
}

/** What the fold button says about the hidden part. */
export function foldLabel(rest: string, kind: TextKind): string {
  if (kind === 'sql') return 'SQL';
  if (kind === 'stack') {
    const frames = rest.split('\n').filter((line) => line.trimStart().startsWith('at ')).length;
    return `stack trace, ${frames} frames`;
  }
  const lines = rest.split('\n').length;
  return lines === 1 ? '1 more line' : `${lines} more lines`;
}
