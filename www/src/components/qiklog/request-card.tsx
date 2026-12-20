import { ChevronRight } from "lucide-react";
import { useMemo, useState } from "react";

import { CopyButton, Glow, RelativeTime } from "./bits";
import { LogLineRow } from "./log-line";
import { formatDuration, timelineSegments, type RequestGroup } from "@/lib/qiklog/feed-logic";
import { LEVEL_META, SOURCE_META } from "@/lib/qiklog/meta";
import { SOURCES, type LogLine } from "@/lib/qiklog/types";
import { cn } from "@/lib/utils";

/** Browser, server and SQL work in three thin lanes on one shared time axis. */
export function Timeline({ lines, size }: { lines: LogLine[]; size: "mini" | "full" }) {
  const { segments, totalMs } = useMemo(() => timelineSegments(lines), [lines]);
  const pending = segments.length === 0;

  if (size === "mini") {
    return (
      <div
        className="flex h-3.5 w-full min-w-16 flex-col justify-between"
        role="img"
        aria-label={pending ? "Request in flight" : `Timeline, ${formatDuration(totalMs)} in total`}
      >
        {SOURCES.map((source) => (
          <div key={source} className="relative h-[3px] overflow-hidden rounded-full bg-foreground/8">
            {pending ? (
              <span className="qk-shimmer absolute inset-0" />
            ) : (
              segments
                .filter((segment) => segment.source === source)
                .map((segment, index) => (
                  <span
                    key={index}
                    className={cn("absolute inset-y-0 rounded-full", SOURCE_META[source].bg)}
                    style={{
                      left: `${segment.start * 100}%`,
                      width: `${Math.max(2, (segment.end - segment.start) * 100)}%`,
                    }}
                  />
                ))
            )}
          </div>
        ))}
      </div>
    );
  }

  return (
    <div className="grid grid-cols-[auto_minmax(0,1fr)_auto] items-center gap-x-3 gap-y-1.5 text-[11px]">
      {SOURCES.map((source, lane) => {
        const own = segments.filter((segment) => segment.source === source);
        const ms = own.reduce((sum, segment) => sum + segment.ms, 0);
        return (
          <div key={source} className="contents">
            <span
              className={cn("qk-reveal font-mono tracking-wide uppercase", SOURCE_META[source].text)}
              style={{ animationDelay: `${lane * 110}ms` }}
            >
              {SOURCE_META[source].short}
            </span>
            <div
              className="qk-reveal relative h-1.5 overflow-hidden rounded-full bg-foreground/8"
              style={{ animationDelay: `${lane * 110}ms` }}
            >
              {pending ? <span className="qk-shimmer absolute inset-0" /> : null}
              {own.map((segment, index) => (
                <span
                  key={index}
                  className={cn("absolute inset-y-0 rounded-full", SOURCE_META[source].bg)}
                  style={{
                    left: `${segment.start * 100}%`,
                    width: `${Math.max(1.5, (segment.end - segment.start) * 100)}%`,
                  }}
                />
              ))}
            </div>
            <span className="text-right font-mono text-muted-foreground tabular-nums">
              {own.length > 0 ? formatDuration(ms) : "—"}
            </span>
          </div>
        );
      })}
    </div>
  );
}

function statusTone(status: number | undefined): string {
  if (status === undefined) return "text-subtle";
  if (status >= 500) return "text-level-error";
  if (status >= 400) return "text-level-warn";
  return "text-foreground/85";
}

export function RequestCard({
  group,
  lines,
  expanded,
  onToggle,
  onOpenLine,
  staticTime,
}: {
  group: RequestGroup;
  /** The lines to list when expanded; fewer than group.lines while a filter is on. */
  lines: LogLine[];
  expanded: boolean;
  onToggle: () => void;
  onOpenLine?: ((line: LogLine) => void) | undefined;
  /** For samples outside a live feed: no "ago" times and no arrival motion. */
  staticTime?: boolean | undefined;
}) {
  const [fresh] = useState(() => !staticTime && Date.now() - group.startTs < 900);
  const last = group.lines[group.lines.length - 1];
  const headline =
    group.level === "error" || group.level === "warn"
      ? group.lines.find((line) => line.level === group.level && line.payload?.kind === "stack") ??
        group.lines.find((line) => line.level === group.level)
      : undefined;
  const HeadlineIcon = headline ? LEVEL_META[headline.level].icon : undefined;
  const hiddenCount = group.lines.length - lines.length;

  return (
    <li
      data-request={group.correlationId}
      className={cn(
        "relative overflow-hidden rounded-lg border bg-card",
        fresh && "qk-slide-in",
        group.level === "error" && "border-level-error/30",
        group.level === "warn" && "border-level-warn/20",
      )}
    >
      {last && !staticTime ? <Glow key={last.id} ts={group.lastTs} /> : null}
      {group.level === "error" ? <span aria-hidden className="absolute inset-y-0 left-0 w-0.5 bg-level-error" /> : null}
      <button
        type="button"
        onClick={onToggle}
        aria-expanded={expanded}
        className="relative grid w-full grid-cols-[auto_minmax(0,1fr)_auto] items-center gap-x-2.5 gap-y-1.5 px-3 py-2 text-left hover:bg-foreground/[0.025] focus-visible:outline-hidden focus-visible:ring-2 focus-visible:ring-ring focus-visible:ring-inset @xl:grid-cols-[auto_minmax(0,1fr)_2.25rem_4rem_8rem_4.25rem]"
      >
        <span className="flex items-center gap-2">
          <ChevronRight className={cn("size-3.5 text-subtle transition-transform", expanded && "rotate-90")} />
          <span className="w-9 font-mono text-[11px] font-semibold tracking-wide text-muted-foreground">
            {group.method ?? "—"}
          </span>
        </span>
        <span className="truncate font-mono text-[12.5px] text-foreground">{group.path ?? group.correlationId}</span>
        <span className="text-right text-[11px] whitespace-nowrap text-subtle tabular-nums @xl:order-last">
          {staticTime ? (
            <span className="font-mono">{group.lines.length} lines</span>
          ) : (
            <RelativeTime ts={group.lastTs} />
          )}
        </span>
        <span className="col-span-3 flex items-center gap-3 pl-[1.375rem] @xl:contents">
          <span className={cn("font-mono text-[12px] font-medium tabular-nums", statusTone(group.status))}>
            {group.status ?? "···"}
          </span>
          <span className="font-mono text-[12px] text-muted-foreground tabular-nums @xl:text-right">
            {group.durationMs !== undefined ? formatDuration(group.durationMs) : ""}
          </span>
          <span className="min-w-0 flex-1">
            <Timeline lines={group.lines} size="mini" />
          </span>
        </span>
      </button>

      {!expanded && headline && HeadlineIcon ? (
        <div className="relative flex items-center gap-2 px-3 pb-2 pl-[2.375rem]">
          <HeadlineIcon className={cn("size-3.5 shrink-0", LEVEL_META[headline.level].text)} />
          <span className="truncate font-mono text-[12px] text-muted-foreground">
            {headline.payload?.kind === "stack" ? `${headline.payload.type}: ${headline.payload.message}` : headline.message}
          </span>
        </div>
      ) : null}

      {expanded ? (
        <div className="relative border-t">
          <div className="border-b bg-background/40 px-3 py-2.5">
            <Timeline lines={group.lines} size="full" />
          </div>
          <div className="divide-y divide-border/60">
            {lines.map((line) => (
              <LogLineRow key={line.id} line={line} onOpen={onOpenLine} time="offset" baseTs={group.startTs} />
            ))}
          </div>
          <div className="flex items-center justify-between gap-3 border-t bg-background/40 px-3 py-1.5 text-[11px] text-subtle">
            <span className="flex min-w-0 items-center gap-1.5">
              <span className="shrink-0">x-correlation-id</span>
              <span className="truncate font-mono text-muted-foreground">{group.correlationId}</span>
              <CopyButton value={group.correlationId} label="Copy correlation id" />
            </span>
            {hiddenCount > 0 ? <span className="shrink-0">{hiddenCount} hidden by filters</span> : null}
          </div>
        </div>
      ) : null}
    </li>
  );
}
