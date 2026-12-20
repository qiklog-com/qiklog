import { useCallback, useEffect, useRef, useState } from "react";

import { createDemoSource, TEST_LINE, type DemoSource, type LineDraft, type Scenario } from "@/lib/qiklog/demo-source";
import { linesPerSecond } from "@/lib/qiklog/feed-logic";
import type { LogLine } from "@/lib/qiklog/types";

/** Oldest lines drop off beyond this, so a fast stream never slows the page down. */
export const MAX_LINES = 600;
export const RATE_BUCKETS = 30;

const trim = (lines: LogLine[]) => (lines.length > MAX_LINES ? lines.slice(lines.length - MAX_LINES) : lines);

export function useLogFeed(options: {
  scenario: Scenario;
  seed: number;
  history?: boolean | undefined;
  /** False while the feed is off screen: the demo stops making lines until it is seen again. */
  active?: boolean | undefined;
  /** Start paused, with manual controls only (reduced motion). */
  startPaused?: boolean | undefined;
}) {
  const { scenario, seed } = options;
  const active = options.active ?? true;
  const activeRef = useRef(active);
  activeRef.current = active;
  const startPausedRef = useRef(options.startPaused ?? false);
  const [lines, setLines] = useState<LogLine[]>([]);
  const [ready, setReady] = useState(false);
  const [paused, setPausedState] = useState(scenario === "paused");
  const [buffered, setBuffered] = useState(0);
  const [received, setReceived] = useState(0);
  const [rate, setRate] = useState<number[]>(() => Array.from({ length: RATE_BUCKETS }, () => 0));
  const [firstLineId, setFirstLineId] = useState<string | null>(null);

  const pausedRef = useRef(paused);
  const bufferRef = useRef<LogLine[]>([]);
  const stampsRef = useRef<number[]>([]);
  const countRef = useRef(0);
  const sourceRef = useRef<DemoSource | null>(null);
  const historyRef = useRef(options.history ?? true);
  historyRef.current = options.history ?? true;

  useEffect(() => {
    const source = createDemoSource({ scenario, seed });
    sourceRef.current = source;
    const startPaused = scenario === "paused" || startPausedRef.current;
    pausedRef.current = startPaused;
    setPausedState(startPaused);
    bufferRef.current = [];
    setBuffered(0);

    if (historyRef.current) {
      const past = source.history();
      countRef.current = past.length;
      stampsRef.current = past.map((line) => line.ts);
      setLines(past);
      setRate(linesPerSecond(stampsRef.current, Date.now(), RATE_BUCKETS));
    }
    setReady(true);

    const unsubscribe = source.subscribe((batch) => {
      for (const line of batch) stampsRef.current.push(line.ts);
      setReceived((value) => value + batch.length);
      if (pausedRef.current) {
        bufferRef.current.push(...batch);
        setBuffered(bufferRef.current.length);
        return;
      }
      const first = batch[0];
      if (countRef.current === 0 && scenario === "empty" && first) setFirstLineId(first.id);
      countRef.current += batch.length;
      setLines((previous) => trim([...previous, ...batch]));
    });
    if (activeRef.current && !document.hidden && !startPaused) source.resume();

    const timer = setInterval(() => {
      const now = Date.now();
      stampsRef.current = stampsRef.current.filter((ts) => now - ts < (RATE_BUCKETS + 2) * 1000);
      setRate(linesPerSecond(stampsRef.current, now, RATE_BUCKETS));
    }, 1000);

    const onVisibility = () =>
      document.hidden || !activeRef.current || pausedRef.current ? source.pause() : source.resume();
    document.addEventListener("visibilitychange", onVisibility);

    return () => {
      unsubscribe();
      source.pause();
      clearInterval(timer);
      document.removeEventListener("visibilitychange", onVisibility);
    };
  }, [scenario, seed]);

  // Off screen or paused: the demo makes no lines, so nothing moves that nobody is watching.
  useEffect(() => {
    const source = sourceRef.current;
    if (!source) return;
    if (active && !paused && !document.hidden) source.resume();
    else source.pause();
  }, [active, paused]);

  const setPaused = useCallback((next: boolean) => {
    pausedRef.current = next;
    setPausedState(next);
    if (!next && bufferRef.current.length > 0) {
      const waiting = bufferRef.current;
      bufferRef.current = [];
      countRef.current += waiting.length;
      setBuffered(0);
      setLines((previous) => trim([...previous, ...waiting]));
    }
  }, []);

  const sendTestLine = useCallback(() => {
    sourceRef.current?.send(TEST_LINE);
  }, []);

  /** Adds one line now, even while paused: a visitor's own line always lands. Returns its id. */
  const sendLine = useCallback((draft: LineDraft): string => {
    const line: LogLine = { ...draft, id: `you-${Date.now().toString(36)}-${Math.random().toString(36).slice(2, 6)}`, ts: Date.now() };
    countRef.current += 1;
    setLines((previous) => trim([...previous, line]));
    return line.id;
  }, []);

  return { lines, ready, paused, setPaused, buffered, received, rate, firstLineId, sendTestLine, sendLine };
}
