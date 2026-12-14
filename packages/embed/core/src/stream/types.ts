export type Level = 'trace' | 'debug' | 'info' | 'warning' | 'error' | 'critical';

export interface LogLine {
  level: Level;
  message: string;
  /** ISO 8601, UTC. */
  timestamp: string;
  /** The request the line belongs to (its CorrelationId property), when it has one. */
  correlationId?: string;
}

/**
 * - `connecting`: first load
 * - `live`: lines are pushed as they land
 * - `polling`: the push connection is down, lines are re-read every few seconds
 * - `offline`: the API cannot be reached, still trying
 * - `expired`, `missing`, `invalid`: the link cannot be shown. Final.
 */
export type StreamStatus =
  | 'connecting'
  | 'live'
  | 'polling'
  | 'offline'
  | 'expired'
  | 'missing'
  | 'invalid';
