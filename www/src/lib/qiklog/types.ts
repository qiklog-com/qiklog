export const LEVELS = ["trace", "debug", "info", "warn", "error"] as const;
export type Level = (typeof LEVELS)[number];

export const SOURCES = ["browser", "server", "sql"] as const;
export type Source = (typeof SOURCES)[number];

export type PropertyValue = string | number | boolean | null;
export type JsonValue = string | number | boolean | null | JsonValue[] | { [key: string]: JsonValue };

export type Payload =
  | { kind: "sql"; sql: string; rows?: number }
  | { kind: "json"; value: JsonValue }
  | { kind: "stack"; type: string; message: string; frames: string[] };

export interface HttpInfo {
  method?: string;
  path?: string;
  status?: number;
  durationMs?: number;
}

export interface LogLine {
  id: string;
  /** Epoch milliseconds at which the line was written. */
  ts: number;
  level: Level;
  source: Source;
  message: string;
  category?: string;
  /** Value of the x-correlation-id header that ties one request together. */
  correlationId?: string;
  /** How long the work this line reports took; the span ends at `ts`. */
  durationMs?: number;
  http?: HttpInfo;
  properties?: Record<string, PropertyValue>;
  payload?: Payload;
}

export interface FeedFilter {
  levels: Level[];
  sources: Source[];
  query: string;
  correlationId?: string;
}
