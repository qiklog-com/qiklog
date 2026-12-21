import { Check, RotateCcw, Send } from "lucide-react";
import { useCallback, useEffect, useRef, useState, type FormEvent } from "react";

import { LiveFeed, type FeedApi } from "./feed";
import type { Level } from "@/lib/qiklog/types";
import { cn } from "@/lib/utils";

const LEVEL_CHOICES: { value: Level; label: string }[] = [
  { value: "info", label: "INFO" },
  { value: "warn", label: "WARN" },
  { value: "error", label: "ERROR" },
];

const INITIAL_MESSAGE = "Hello from QikLog";
const MAX_LENGTH = 120;

/**
 * "Send a line. Watch it land." All local: the line goes into this page's demo feed and nowhere
 * else. Nothing is sent to a server, stored, or counted.
 */
export function TryItDemo() {
  const [message, setMessage] = useState(INITIAL_MESSAGE);
  const [level, setLevel] = useState<Level>("info");
  const [error, setError] = useState("");
  const [sent, setSent] = useState(0);
  const [confirmation, setConfirmation] = useState("");
  const [landedId, setLandedId] = useState<string | undefined>();
  const [feedKey, setFeedKey] = useState(0);
  const [paused, setPaused] = useState(false);
  const apiRef = useRef<FeedApi | null>(null);
  const panelRef = useRef<HTMLDivElement>(null);
  const sendRef = useRef<HTMLButtonElement>(null);
  const feedRef = useRef<HTMLDivElement>(null);
  const traceRef = useRef<HTMLSpanElement>(null);
  const animationRef = useRef<Animation | null>(null);

  const onReady = useCallback((api: FeedApi) => {
    apiRef.current = api;
  }, []);

  const cancelTrace = () => {
    animationRef.current?.cancel();
    animationRef.current = null;
  };

  useEffect(() => {
    const onVisibility = () => {
      if (document.hidden) cancelTrace();
    };
    const motion = window.matchMedia("(prefers-reduced-motion: reduce)");
    const onMotion = () => cancelTrace();
    document.addEventListener("visibilitychange", onVisibility);
    motion.addEventListener("change", onMotion);
    return () => {
      document.removeEventListener("visibilitychange", onVisibility);
      motion.removeEventListener("change", onMotion);
    };
  }, []);

  /** A short neutral light that travels from Send to the feed, inside this panel, desktop only. */
  const playTrace = () => {
    const panel = panelRef.current;
    const from = sendRef.current;
    const to = feedRef.current;
    const dot = traceRef.current;
    if (!panel || !from || !to || !dot || paused) return;
    if (window.matchMedia("(prefers-reduced-motion: reduce)").matches) return;
    if (!window.matchMedia("(min-width: 1024px)").matches) return;
    const box = panel.getBoundingClientRect();
    const a = from.getBoundingClientRect();
    const b = to.getBoundingClientRect();
    const x0 = a.right - box.left - 8;
    const y0 = a.top + a.height / 2 - box.top;
    const x1 = b.left - box.left + 24;
    const y1 = b.bottom - box.top - 48;
    cancelTrace();
    animationRef.current = dot.animate(
      [
        { transform: `translate(${x0}px, ${y0}px) scaleX(0.4)`, opacity: 0 },
        { opacity: 0.9, offset: 0.2 },
        { transform: `translate(${x1}px, ${y1}px) scaleX(1)`, opacity: 0 },
      ],
      { duration: 420, easing: "cubic-bezier(0.3, 0.7, 0.2, 1)" },
    );
  };

  const submit = (event: FormEvent) => {
    event.preventDefault();
    const text = message.trim();
    if (!text) {
      setError("Write a message first.");
      return;
    }
    setError("");
    const id = apiRef.current?.sendLine({
      level,
      source: "server",
      category: "demo",
      message: text.slice(0, MAX_LENGTH),
    });
    if (!id) return;
    setLandedId(id);
    setSent((count) => count + 1);
    setConfirmation(sent === 0 ? "Your first demo line landed" : "Your demo line landed");
    playTrace();
  };

  const reset = () => {
    cancelTrace();
    setMessage(INITIAL_MESSAGE);
    setLevel("info");
    setError("");
    setSent(0);
    setConfirmation("");
    setLandedId(undefined);
    setPaused(false);
    setFeedKey((key) => key + 1);
  };

  const steps = [
    { label: "Demo ready", done: true },
    { label: "Line sent", done: sent > 0 },
    { label: "Line landed", done: sent > 0 },
  ];

  return (
    <div ref={panelRef} className="relative grid gap-6 lg:grid-cols-[minmax(0,5fr)_minmax(0,7fr)] lg:gap-8">
      <span
        ref={traceRef}
        aria-hidden
        className="pointer-events-none absolute top-0 left-0 z-10 h-[3px] w-14 origin-left rounded-full opacity-0"
        style={{ background: "linear-gradient(90deg, transparent, color-mix(in oklab, var(--foreground) 85%, transparent))" }}
      />

      <form onSubmit={submit} className="flex flex-col rounded-xl border bg-card p-5 sm:p-6" noValidate>
        <div className="flex items-center justify-between gap-3">
          <p className="font-mono text-[11px] tracking-widest text-subtle uppercase">Local demo</p>
          <button
            type="button"
            onClick={reset}
            className="inline-flex h-9 items-center gap-1.5 rounded-md px-2.5 text-xs font-medium text-muted-foreground hover:bg-accent hover:text-foreground focus-visible:outline-2 focus-visible:outline-offset-2"
          >
            <RotateCcw className="size-3.5" />
            Reset demo
          </button>
        </div>

        <label htmlFor="demo-message" className="mt-5 text-sm font-medium text-foreground">
          Message
        </label>
        <input
          id="demo-message"
          value={message}
          maxLength={MAX_LENGTH}
          onChange={(event) => {
            setMessage(event.target.value);
            if (error) setError("");
          }}
          aria-invalid={error ? true : undefined}
          aria-describedby={error ? "demo-message-error" : undefined}
          autoComplete="off"
          spellCheck={false}
          className="mt-2 h-11 w-full rounded-md border border-input bg-background px-3 font-mono text-sm text-foreground focus-visible:outline-2 focus-visible:outline-offset-1 focus-visible:outline-ring"
        />
        <p id="demo-message-error" className="mt-1.5 min-h-5 text-xs text-level-error">
          {error}
        </p>

        <fieldset className="mt-2">
          <legend className="text-sm font-medium text-foreground">Level</legend>
          <div className="mt-2 grid grid-cols-3 gap-1 rounded-lg border bg-background p-1">
            {LEVEL_CHOICES.map((choice) => (
              <label
                key={choice.value}
                className={cn(
                  "flex h-9 cursor-pointer items-center justify-center rounded-md font-mono text-xs font-medium transition-colors has-[:focus-visible]:outline-2 has-[:focus-visible]:outline-ring",
                  level === choice.value ? "bg-accent text-foreground" : "text-muted-foreground hover:text-foreground",
                )}
              >
                <input
                  type="radio"
                  name="demo-level"
                  value={choice.value}
                  checked={level === choice.value}
                  onChange={() => setLevel(choice.value)}
                  className="sr-only"
                />
                {choice.label}
              </label>
            ))}
          </div>
        </fieldset>

        <button
          ref={sendRef}
          type="submit"
          className="mt-5 inline-flex h-11 items-center justify-center gap-2 rounded-md bg-primary px-5 text-sm font-semibold text-primary-foreground transition-opacity hover:opacity-90 focus-visible:outline-2 focus-visible:outline-offset-2"
        >
          <Send className="size-4" />
          Send demo line
        </button>

        <ol className="mt-6 space-y-2" aria-label="Demo progress">
          {steps.map((step) => (
            <li key={step.label} className="flex items-center gap-2.5 text-sm">
              <span
                className={cn(
                  "inline-flex size-5 items-center justify-center rounded-full border transition-colors",
                  step.done ? "border-transparent bg-foreground text-background" : "text-transparent",
                )}
                aria-hidden
              >
                <Check className="size-3" />
              </span>
              <span className={step.done ? "text-foreground" : "text-muted-foreground"}>{step.label}</span>
              <span className="sr-only">{step.done ? "(done)" : "(not yet)"}</span>
            </li>
          ))}
        </ol>

        {/* Space is reserved so the message never pushes the button or the feed around. */}
        <div className="mt-6 flex min-h-[5.5rem] flex-col justify-end border-t pt-4">
          <p className="min-h-6 text-sm font-medium text-live-readable" aria-live="polite">
            {confirmation}
          </p>
          <div className={cn("mt-2 flex flex-wrap items-center gap-x-4 gap-y-2", !confirmation && "invisible")}>
            <a
              href="/start/"
              tabIndex={confirmation ? undefined : -1}
              className="text-sm font-medium text-foreground underline decoration-subtle underline-offset-4 hover:decoration-foreground"
            >
              Get a link, free
            </a>
            <span className="text-xs text-muted-foreground">and send a real one.</span>
          </div>
        </div>
      </form>

      <div ref={feedRef} className="flex flex-col">
        <div className="h-[30rem] overflow-hidden rounded-xl border">
          <LiveFeed
            key={feedKey}
            linkId="try-it"
            scenario="streaming"
            variant="compact"
            hideFilters
            onReady={onReady}
            highlightLineId={landedId}
            onPausedChange={setPaused}
            label={
              <span className="flex min-w-0 items-center gap-2">
                <span className="truncate font-mono text-xs text-foreground">try-it-now</span>
                <span className="shrink-0 rounded border px-1.5 py-px font-mono text-[10px] tracking-wide text-muted-foreground uppercase">
                  Demo
                </span>
              </span>
            }
          />
        </div>
        <p className="mt-3 text-xs text-muted-foreground">
          Sample traffic plus your lines. Nothing leaves this page.
        </p>
      </div>
    </div>
  );
}
