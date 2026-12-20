import { Glow, RelativeTime } from "./bits";
import { PayloadView } from "./payload";
import { formatExact } from "@/lib/qiklog/feed-logic";
import { LEVEL_META, SOURCE_META } from "@/lib/qiklog/meta";
import type { Level, LogLine } from "@/lib/qiklog/types";
import { cn } from "@/lib/utils";

const MESSAGE_TONE: Record<Level, string> = {
  trace: "text-muted-foreground",
  debug: "text-muted-foreground",
  info: "text-foreground/90",
  warn: "text-foreground",
  error: "text-foreground",
};

export function LogLineRow({
  line,
  onOpen,
  time,
  baseTs,
  first,
  landed,
}: {
  line: LogLine;
  onOpen?: ((line: LogLine) => void) | undefined;
  /** "relative" shows "2s ago", "offset" shows time since the request began, "none" hides it. */
  time: "relative" | "offset" | "none";
  baseTs?: number | undefined;
  first?: boolean | undefined;
  /** A visitor's own line that just arrived: one soft highlight. */
  landed?: boolean | undefined;
}) {
  const level = LEVEL_META[line.level];
  const source = SOURCE_META[line.source];
  const Icon = level.icon;
  const message = cn("min-w-0 font-mono text-[12.5px] leading-5 break-words", MESSAGE_TONE[line.level]);

  return (
    <div
      data-line-id={line.id}
      className={cn(
        "relative grid grid-cols-[auto_minmax(0,1fr)_auto] items-start gap-x-2.5 px-3 py-1.5",
        line.level === "error" && "bg-level-error/6",
        first && "qk-first",
        landed && "qk-landed",
      )}
    >
      <Glow key={line.id} ts={line.ts} />
      {line.level === "error" ? <span aria-hidden className="absolute inset-y-0 left-0 w-0.5 bg-level-error/70" /> : null}
      <span className={cn("relative mt-[3px]", level.text)} title={level.label}>
        <Icon className="size-3.5" />
        <span className="sr-only">{level.label}</span>
      </span>
      <div className="relative min-w-0">
        <div className="flex min-w-0 items-baseline gap-2">
          <span className={cn("shrink-0 font-mono text-[10.5px] tracking-wide uppercase", source.text)}>
            {source.short}
          </span>
          {onOpen ? (
            <button
              type="button"
              onClick={() => onOpen(line)}
              className={cn(
                message,
                "rounded-sm text-left decoration-subtle underline-offset-4 hover:underline focus-visible:outline-hidden focus-visible:ring-2 focus-visible:ring-ring",
              )}
            >
              {line.message}
            </button>
          ) : (
            <span className={message}>{line.message}</span>
          )}
        </div>
        {line.payload ? (
          <div className="mt-1.5 mb-0.5">
            <PayloadView payload={line.payload} />
          </div>
        ) : null}
      </div>
      {time === "relative" ? (
        <RelativeTime ts={line.ts} className="relative pt-0.5 text-[11px] whitespace-nowrap text-subtle tabular-nums" />
      ) : time === "offset" ? (
        <span
          className="relative pt-0.5 font-mono text-[11px] whitespace-nowrap text-subtle tabular-nums"
          title={formatExact(line.ts)}
          suppressHydrationWarning
        >
          +{Math.max(0, Math.round(line.ts - (baseTs ?? line.ts)))}ms
        </span>
      ) : null}
    </div>
  );
}
