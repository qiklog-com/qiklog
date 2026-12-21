import { Check, Copy } from "lucide-react";
import { useState, useSyncExternalStore, type ReactNode } from "react";

import { formatExact, formatRelative } from "@/lib/qiklog/feed-logic";
import { cn } from "@/lib/utils";

export function LogoMark({ className }: { className?: string | undefined }) {
  return (
    <svg viewBox="0 0 32 32" className={cn("size-6", className)} aria-hidden>
      <rect width="32" height="32" rx="8" className="fill-card" />
      <rect x="7" y="8" width="18" height="3.5" rx="1.75" className="fill-subtle/60" />
      <rect x="7" y="14.25" width="13" height="3.5" rx="1.75" className="fill-muted-foreground" />
      <rect x="7" y="20.5" width="9" height="3.5" rx="1.75" className="fill-live" />
    </svg>
  );
}

export function Logo({ className }: { className?: string | undefined }) {
  return (
    <a href="/" className={cn("inline-flex items-center gap-2 font-semibold tracking-tight", className)}>
      <LogoMark />
      <span>QikLog</span>
    </a>
  );
}

export function CopyButton({
  value,
  label,
  className,
  children,
}: {
  value: string;
  label: string;
  className?: string | undefined;
  children?: ReactNode;
}) {
  const [state, setState] = useState<"idle" | "copied" | "failed">("idle");
  const copied = state === "copied";
  const copy = async () => {
    try {
      await navigator.clipboard.writeText(value);
      setState("copied");
    } catch {
      // Say so rather than pretend: the person can still select the text.
      setState("failed");
    }
    window.setTimeout(() => setState("idle"), 1600);
  };
  return (
    <button
      type="button"
      onClick={(event) => {
        event.stopPropagation();
        void copy();
      }}
      aria-label={label}
      title={label}
      className={cn(
        "inline-flex shrink-0 items-center gap-1.5 rounded-md px-1.5 py-1 text-xs text-muted-foreground transition-colors hover:bg-accent hover:text-foreground focus-visible:outline-hidden focus-visible:ring-2 focus-visible:ring-ring",
        className,
      )}
    >
      {copied ? <Check className="size-3.5" /> : <Copy className="size-3.5" />}
      {children ? (
        <span className="inline-grid">
          <span className="invisible col-start-1 row-start-1" aria-hidden>Copied</span>
          <span className="col-start-1 row-start-1">{state === "copied" ? "Copied" : state === "failed" ? "Select it" : children}</span>
        </span>
      ) : null}
      <span className="sr-only" aria-live="polite">{state === "copied" ? "Copied" : state === "failed" ? "Copy failed. Select the text and copy it." : ""}</span>
    </button>
  );
}

export function LivePulse({ active, className }: { active: boolean; className?: string | undefined }) {
  return (
    <span className={cn("relative inline-flex size-2 shrink-0", className)} aria-hidden>
      {active ? <span className="qk-ping absolute inset-0 rounded-full bg-live" /> : null}
      <span className={cn("relative size-2 rounded-full", active ? "bg-live" : "border border-subtle")} />
    </span>
  );
}

export function Sparkline({ values, className }: { values: number[]; className?: string | undefined }) {
  const width = 76;
  const height = 22;
  const max = Math.max(6, ...values);
  const step = values.length > 1 ? width / (values.length - 1) : width;
  const points = values.map((value, index) => `${(index * step).toFixed(1)},${(height - 2 - (value / max) * (height - 4)).toFixed(1)}`);
  const line = points.join(" ");
  return (
    <svg
      viewBox={`0 0 ${width} ${height}`}
      className={cn("h-[22px] w-[76px] text-muted-foreground", className)}
      role="img"
      aria-label="Lines per second over the last 30 seconds"
    >
      <polygon points={`0,${height} ${line} ${width},${height}`} fill="currentColor" opacity="0.14" />
      <polyline points={line} fill="none" stroke="currentColor" strokeWidth="1.25" strokeLinejoin="round" />
    </svg>
  );
}

let now = 0;
let ticker: ReturnType<typeof setInterval> | undefined;
const watchers = new Set<() => void>();

function watch(callback: () => void) {
  watchers.add(callback);
  if (!ticker) {
    now = Date.now();
    ticker = setInterval(() => {
      now = Date.now();
      for (const watcher of watchers) watcher();
    }, 1000);
  }
  return () => {
    watchers.delete(callback);
    if (watchers.size === 0 && ticker) {
      clearInterval(ticker);
      ticker = undefined;
    }
  };
}

function readNow() {
  if (now === 0) now = Date.now();
  return now;
}

/** One shared clock, so every "2s ago" on the page ticks together. */
export function useNow(): number {
  return useSyncExternalStore(watch, readNow, () => 0);
}

export function RelativeTime({ ts, className }: { ts: number; className?: string | undefined }) {
  const current = useNow();
  return (
    <time dateTime={new Date(ts).toISOString()} title={formatExact(ts)} className={className}>
      {formatRelative(ts, Math.max(current, ts))}
    </time>
  );
}

/** Fades a fresh arrival; picks up mid-fade when a line is shown again a moment later. */
export function Glow({ ts }: { ts: number }) {
  const [age] = useState(() => Date.now() - ts);
  if (age > 4500) return null;
  return <span aria-hidden className="qk-glow" style={{ animationDelay: `-${Math.max(0, age)}ms` }} />;
}
