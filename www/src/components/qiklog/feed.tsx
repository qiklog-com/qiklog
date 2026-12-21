import { ArrowDown, Check, OctagonAlert, Pause, Play, Send, TriangleAlert } from "lucide-react";
import { useCallback, useEffect, useLayoutEffect, useMemo, useRef, useState, type ReactNode } from "react";

import { CopyButton, LivePulse, LogoMark, Sparkline } from "./bits";
import { FilterBar } from "./filter-bar";
import { LogLineRow } from "./log-line";
import { RequestCard } from "./request-card";
import { useLogFeed } from "@/hooks/use-log-feed";
import { hashSeed, type Scenario } from "@/lib/qiklog/demo-source";
import { DEFAULT_FILTER, filterItems, groupLines, healthSummary } from "@/lib/qiklog/feed-logic";
import { linkUrl } from "@/lib/qiklog/snippets";
import type { LineDraft } from "@/lib/qiklog/demo-source";
import type { FeedFilter, LogLine } from "@/lib/qiklog/types";
import { cn } from "@/lib/utils";

export interface LiveFeedProps {
  linkId: string;
  scenario: Scenario;
  /** Start with lines that already happened. Off for a link that was just created. */
  history?: boolean | undefined;
  /** "compact" is the embeddable widget: no brand, no source toggles, no detail panel. */
  variant?: "full" | "compact" | undefined;
  filter?: FeedFilter | undefined;
  onFilterChange?: ((filter: FeedFilter) => void) | undefined;
  selectedLineId?: string | undefined;
  onSelectLine?: ((lineId: string | null) => void) | undefined;
  onFirstLine?: (() => void) | undefined;
  /** Extra controls at the right of the header. */
  headerSlot?: ReactNode;
  /** Shown under the very first line on a new link. */
  firstLineSlot?: ReactNode;
  brand?: ReactNode;
  /** Replaces the link address in the header, e.g. a session label. */
  label?: ReactNode;
  className?: string | undefined;
  /** Receives a way to add a visitor's own line. */
  onReady?: ((api: FeedApi) => void) | undefined;
  /** A line to mark as just landed. */
  highlightLineId?: string | undefined;
  /** Told when the feed is paused or resumed. */
  onPausedChange?: ((paused: boolean) => void) | undefined;
  /** Hide the filter chips (small demo panels). */
  hideFilters?: boolean | undefined;
}

export interface FeedApi {
  sendLine: (draft: LineDraft) => string;
  setPaused: (paused: boolean) => void;
}

export function usePrefersReducedMotion(): boolean {
  const [reduced, setReduced] = useState(false);
  useEffect(() => {
    const query = window.matchMedia("(prefers-reduced-motion: reduce)");
    setReduced(query.matches);
    const onChange = () => setReduced(query.matches);
    query.addEventListener("change", onChange);
    return () => query.removeEventListener("change", onChange);
  }, []);
  return reduced;
}

function useOnScreen(ref: React.RefObject<HTMLElement | null>): boolean {
  const [visible, setVisible] = useState(false);
  useEffect(() => {
    const element = ref.current;
    if (!element || typeof IntersectionObserver === "undefined") {
      setVisible(true);
      return;
    }
    const observer = new IntersectionObserver(([entry]) => setVisible(Boolean(entry?.isIntersecting)), { threshold: 0.05 });
    observer.observe(element);
    return () => observer.disconnect();
  }, [ref]);
  return visible;
}

const HEADER_BUTTON =
  "inline-flex h-7 shrink-0 items-center gap-1.5 rounded-md border px-2.5 text-xs font-medium transition-colors focus-visible:outline-hidden focus-visible:ring-2 focus-visible:ring-ring";

export function LiveFeed(props: LiveFeedProps) {
  const { linkId, scenario, variant = "full", onFirstLine, onSelectLine } = props;
  const compact = variant === "compact";
  const [localFilter, setLocalFilter] = useState<FeedFilter>(DEFAULT_FILTER);
  const filter = props.filter ?? localFilter;
  const setFilter = props.onFilterChange ?? setLocalFilter;

  const rootRef = useRef<HTMLDivElement>(null);
  const onScreen = useOnScreen(rootRef);
  const [reducedAtStart] = useState(() =>
    typeof window !== "undefined" && window.matchMedia?.("(prefers-reduced-motion: reduce)").matches,
  );
  const feed = useLogFeed({
    scenario,
    seed: hashSeed(linkId),
    history: props.history,
    active: onScreen,
    startPaused: reducedAtStart,
  });
  const { onReady, onPausedChange } = props;
  useEffect(() => {
    onPausedChange?.(feed.paused);
  }, [onPausedChange, feed.paused]);
  useEffect(() => {
    onReady?.({ sendLine: feed.sendLine, setPaused: feed.setPaused });
  }, [onReady, feed.sendLine, feed.setPaused]);
  const items = useMemo(() => filterItems(groupLines(feed.lines), filter), [feed.lines, filter]);
  // feed.rate changes once a second, which keeps the one-minute health window moving.
  const health = useMemo(() => healthSummary(feed.lines, Date.now()), [feed.lines, feed.rate]);
  const recent = feed.rate.slice(-4, -1);
  const perSecond = recent.reduce((sum, value) => sum + value, 0) / Math.max(1, recent.length);

  const [expanded, setExpanded] = useState<Set<string>>(() => new Set());
  const scrollRef = useRef<HTMLDivElement>(null);
  const atBottomRef = useRef(true);
  const [atBottom, setAtBottom] = useState(true);
  const receivedRef = useRef(feed.received);
  receivedRef.current = feed.received;
  const [seen, setSeen] = useState(0);

  const leaveBottom = useCallback(() => {
    if (!atBottomRef.current) return;
    atBottomRef.current = false;
    setAtBottom(false);
    setSeen(receivedRef.current);
  }, []);

  useLayoutEffect(() => {
    const element = scrollRef.current;
    if (element && atBottomRef.current) element.scrollTop = element.scrollHeight;
  }, [items]);

  useEffect(() => {
    if (feed.firstLineId) onFirstLine?.();
  }, [feed.firstLineId, onFirstLine]);

  const handleScroll = () => {
    const element = scrollRef.current;
    if (!element) return;
    const bottom = element.scrollHeight - element.scrollTop - element.clientHeight < 48;
    if (bottom === atBottomRef.current) return;
    atBottomRef.current = bottom;
    setAtBottom(bottom);
    setSeen(receivedRef.current);
  };

  const jumpToLatest = () => {
    atBottomRef.current = true;
    setAtBottom(true);
    if (feed.paused) feed.setPaused(false);
    const element = scrollRef.current;
    if (element) element.scrollTop = element.scrollHeight;
  };

  const toggleRequest = (correlationId: string) => {
    setExpanded((current) => {
      const next = new Set(current);
      if (next.has(correlationId)) next.delete(correlationId);
      else {
        next.add(correlationId);
        // Opening a request means you are reading: stop chasing the newest line.
        leaveBottom();
      }
      return next;
    });
  };

  const openLine = onSelectLine && !compact ? (line: LogLine) => onSelectLine(line.id) : undefined;

  const waiting = feed.paused ? feed.buffered : atBottom ? 0 : Math.max(0, feed.received - seen);
  const following = !feed.paused && atBottom;
  const empty = feed.ready && feed.lines.length === 0;

  return (
    <div ref={rootRef} className={cn("@container flex h-full min-h-0 flex-col bg-surface text-foreground", props.className)}>
      <header className="flex items-center gap-3 border-b px-3 py-2">
        <div className="flex min-w-0 flex-1 items-center gap-2.5">
          {props.brand ?? <LogoMark className="size-5 shrink-0" />}
          <span className="flex min-w-0 items-center gap-0.5">
            {props.label ?? (
              <span className="truncate font-mono text-xs text-muted-foreground">
                <span className="hidden @xl:inline">qiklog.com/l/</span>
                <span className="text-foreground">{linkId}</span>
              </span>
            )}
            {!compact ? <CopyButton value={linkUrl(linkId)} label="Copy link" /> : null}
          </span>
        </div>

        <div className="flex shrink-0 items-center gap-3">
          <span className="flex items-center gap-1.5 text-xs font-medium" data-testid="live-state">
            <LivePulse active={!feed.paused} />
            <span className={feed.paused ? "text-muted-foreground" : "text-foreground"}>
              {feed.paused ? "Paused" : "Live"}
            </span>
          </span>
          <span className="hidden items-center gap-2 @md:flex" title="Lines per second, last 30 seconds">
            <Sparkline values={feed.rate} />
            <span className="w-11 font-mono text-[11px] text-muted-foreground tabular-nums">
              {perSecond.toFixed(1)}/s
            </span>
          </span>
          <span
            data-testid="health"
            title="Errors and warnings in the last minute"
            className={cn(
              "hidden h-7 items-center gap-1.5 rounded-md border px-2 text-xs font-medium @sm:inline-flex",
              health.status === "error" && "border-level-error/35 bg-level-error/10 text-level-error",
              health.status === "warn" && "border-level-warn/30 bg-level-warn/10 text-level-warn",
              (health.status === "healthy" || health.status === "idle") && "text-muted-foreground",
            )}
          >
            {health.status === "error" ? (
              <>
                <OctagonAlert className="size-3.5" />
                {health.errors}
                <span className="hidden @2xl:inline">{health.errors === 1 ? "error" : "errors"} · 1m</span>
              </>
            ) : health.status === "warn" ? (
              <>
                <TriangleAlert className="size-3.5" />
                {health.warns}
                <span className="hidden @2xl:inline">{health.warns === 1 ? "warning" : "warnings"} · 1m</span>
              </>
            ) : (
              <>
                <Check className="size-3.5" />
                <span className="hidden @2xl:inline">{health.status === "idle" ? "Quiet" : "Healthy"}</span>
              </>
            )}
          </span>
          {props.headerSlot}
          {feed.paused ? (
            <button type="button" onClick={jumpToLatest} className={cn(HEADER_BUTTON, "border-live/40 bg-live/10 text-live-readable")}>
              <Play className="size-3.5" />
              Resume
            </button>
          ) : following ? (
            <button
              type="button"
              onClick={() => feed.setPaused(true)}
              className={cn(HEADER_BUTTON, "text-muted-foreground hover:text-foreground")}
            >
              <Pause className="size-3.5" />
              Pause
            </button>
          ) : (
            <button type="button" onClick={jumpToLatest} className={cn(HEADER_BUTTON, "border-live/40 bg-live/10 text-live-readable")}>
              <ArrowDown className="size-3.5" />
              Follow
            </button>
          )}
        </div>
      </header>

      {props.hideFilters ? null : <FilterBar filter={filter} onChange={setFilter} compact={compact} />}

      <div className="relative min-h-0 flex-1">
        <div ref={scrollRef} onScroll={handleScroll} className="h-full overflow-y-auto overscroll-contain">
          {empty ? (
            <EmptyState linkId={linkId} onSend={feed.sendTestLine} />
          ) : items.length === 0 && feed.lines.length > 0 ? (
            <div className="flex h-full flex-col items-center justify-center gap-3 px-6 text-center">
              <p className="text-sm text-muted-foreground">No lines match these filters.</p>
              <button
                type="button"
                onClick={() => setFilter(DEFAULT_FILTER)}
                className={cn(HEADER_BUTTON, "text-foreground hover:bg-accent")}
              >
                Clear filters
              </button>
            </div>
          ) : (
            <ol className="flex flex-col gap-1.5 p-3" aria-label="Log lines">
              {items.map((item) =>
                item.kind === "request" ? (
                  <RequestCard
                    key={item.key}
                    group={item}
                    lines={item.visibleLines}
                    expanded={expanded.has(item.correlationId) || filter.correlationId === item.correlationId}
                    onToggle={() => toggleRequest(item.correlationId)}
                    onOpenLine={openLine}
                  />
                ) : (
                  <li key={item.key} className="qk-slide-in overflow-hidden rounded-lg">
                    <LogLineRow
                      line={item.line}
                      onOpen={openLine}
                      time="relative"
                      first={item.line.id === feed.firstLineId}
                      landed={item.line.id === props.highlightLineId}
                    />
                  </li>
                ),
              )}
              {feed.firstLineId && scenario === "empty" && props.firstLineSlot ? (
                <li className="qk-slide-in mt-2">{props.firstLineSlot}</li>
              ) : null}
            </ol>
          )}
        </div>

        {waiting > 0 ? (
          <button
            type="button"
            onClick={jumpToLatest}
            data-testid="new-lines"
            className="qk-slide-in absolute bottom-4 left-1/2 inline-flex h-8 -translate-x-1/2 items-center gap-2 rounded-full border border-live/40 bg-card px-3.5 text-xs font-medium whitespace-nowrap text-foreground shadow-lg shadow-background/60 hover:bg-accent focus-visible:outline-hidden focus-visible:ring-2 focus-visible:ring-ring"
          >
            <LivePulse active />
            {waiting} new {waiting === 1 ? "line" : "lines"}
            <ArrowDown className="size-3.5 text-muted-foreground" />
          </button>
        ) : null}
      </div>

    </div>
  );
}

function EmptyState({ linkId, onSend }: { linkId: string; onSend: () => void }) {
  const command = `curl ${linkUrl(linkId)} -d "hello from my server"`;
  return (
    <div className="flex h-full min-h-64 flex-col items-center justify-center gap-5 px-6 py-10 text-center">
      <div className="relative h-px w-40 overflow-hidden rounded-full bg-border" aria-hidden>
        <span className="qk-scan absolute inset-y-0 left-0 w-1/3 bg-live" />
      </div>
      <div className="space-y-1.5">
        <p className="text-sm font-medium text-foreground">Listening for the first line</p>
        <p className="mx-auto max-w-xs text-xs leading-5 text-muted-foreground">
          Send anything to this link and it shows up here the moment it arrives.
        </p>
      </div>
      <div className="flex max-w-full items-center gap-1 rounded-md border bg-background/60 py-1 pr-1 pl-3">
        <code className="truncate font-mono text-[11.5px] text-muted-foreground">{command}</code>
        <CopyButton value={command} label="Copy curl command" />
      </div>
      <button
        type="button"
        onClick={onSend}
        className="inline-flex h-8 items-center gap-2 rounded-md bg-primary px-3.5 text-xs font-semibold text-primary-foreground transition-opacity hover:opacity-90 focus-visible:outline-hidden focus-visible:ring-2 focus-visible:ring-ring"
      >
        <Send className="size-3.5" />
        Send a test line
      </button>
    </div>
  );
}
