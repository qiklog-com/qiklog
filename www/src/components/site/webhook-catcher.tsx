import { Pause, Play, RotateCw, Search } from "lucide-react";
import { useMemo, useState } from "react";

import { PreviewBadge } from "./preview-badge";
import { Tabs } from "./ui";
import { CopyButton } from "@/components/qiklog/bits";
import { cn } from "@/lib/utils";

/** Design preview of the webhook catcher. Every value is sample data; nothing is received or sent. */
type ViewState = "received" | "waiting" | "paused" | "expired" | "quota" | "local-down";

const EVENTS = [
  {
    id: "evt_sample_3",
    time: "14:32:09",
    name: "checkout.session.completed",
    status: 200,
    headers: {
      "content-type": "application/json; charset=utf-8",
      "user-agent": "Stripe/1.0 (+https://stripe.com/docs/webhooks)",
      "stripe-signature": "t=••••••,v1=••••••••••••",
      "content-length": "1184",
    },
    body: { id: "evt_sample_3", type: "checkout.session.completed", data: { object: { id: "cs_test_sample", amount_total: 3555, currency: "usd", status: "complete" } } },
  },
  {
    id: "evt_sample_2",
    time: "14:31:52",
    name: "payment_intent.succeeded",
    status: 200,
    headers: { "content-type": "application/json; charset=utf-8", "user-agent": "Stripe/1.0", "stripe-signature": "t=••••••,v1=••••••••••••" },
    body: { id: "evt_sample_2", type: "payment_intent.succeeded", data: { object: { id: "pi_sample", amount: 3555 } } },
  },
  {
    id: "evt_sample_1",
    time: "14:31:40",
    name: "customer.created",
    status: 200,
    headers: { "content-type": "application/json; charset=utf-8", "user-agent": "Stripe/1.0", "stripe-signature": "t=••••••,v1=••••••••••••" },
    body: { id: "evt_sample_1", type: "customer.created", data: { object: { id: "cus_sample", email: "dev@example.com" } } },
  },
];

const STATES: { value: ViewState; label: string }[] = [
  { value: "received", label: "Received" },
  { value: "waiting", label: "Waiting" },
  { value: "paused", label: "Paused" },
  { value: "expired", label: "Expired" },
  { value: "quota", label: "Quota reached" },
  { value: "local-down", label: "Local target down" },
];

export function WebhookCatcher() {
  const [view, setView] = useState<ViewState>("received");
  const [selected, setSelected] = useState(EVENTS[0]!.id);
  const [tab, setTab] = useState<"headers" | "body">("body");
  const [query, setQuery] = useState("");
  const [paused, setPaused] = useState(false);
  const isPaused = paused || view === "paused";
  const events = view === "waiting" ? [] : EVENTS.filter((event) => event.name.includes(query.trim().toLowerCase()));
  const event = events.find((e) => e.id === selected) ?? events[0];
  const headersText = useMemo(
    () => (event ? Object.entries(event.headers).map(([k, v]) => `${k}: ${v}`).join("\n") : ""),
    [event],
  );
  const bodyText = event ? JSON.stringify(event.body, null, 2) : "";

  return (
    <div>
      <div className="flex flex-wrap items-center justify-between gap-3">
        <label className="flex items-center gap-2 text-xs text-muted-foreground">
          Preview state
          <select
            value={view}
            onChange={(e) => setView(e.target.value as ViewState)}
            className="h-9 rounded-md border border-input bg-card px-2 text-xs text-foreground"
          >
            {STATES.map((s) => (
              <option key={s.value} value={s.value}>
                {s.label}
              </option>
            ))}
          </select>
        </label>
        <PreviewBadge />
      </div>

      <div className="mt-4 overflow-hidden rounded-xl border bg-surface">
        <header className="flex flex-wrap items-center gap-3 border-b px-4 py-3">
          <a href="/" className="text-xs text-muted-foreground hover:text-foreground">
            ← Back
          </a>
          <span className="font-mono text-sm text-foreground">stripe-webhook-test</span>
          <span className="ml-auto flex items-center gap-3 text-xs">
            <span className="flex items-center gap-1.5">
              <span className={cn("size-2 rounded-full", view === "expired" ? "border border-subtle" : isPaused ? "bg-subtle" : "bg-live")} aria-hidden />
              <span className="text-foreground">{view === "expired" ? "Expired" : isPaused ? "Demo · Paused" : "Demo · Live"}</span>
            </span>
            <span className="font-mono text-muted-foreground">{view === "expired" ? "0:00 remaining" : "59:42 remaining"}</span>
          </span>
        </header>

        <div className="flex flex-wrap items-center gap-3 border-b px-4 py-3">
          <div className="flex min-w-0 flex-1 items-center gap-1 rounded-md border bg-background py-1 pr-1 pl-3">
            <span className="shrink-0 text-xs text-subtle">POST to</span>
            <code className="min-w-0 flex-1 truncate font-mono text-[12.5px] text-foreground">&lt;returned webhook URL&gt;</code>
            <CopyButton value="<returned webhook URL>" label="Copy webhook URL" />
          </div>
          <span className={cn("font-mono text-xs", view === "quota" ? "text-level-warn" : "text-muted-foreground")}>
            {view === "quota" ? "100 / 100 requests" : "3 / 100 requests"}
          </span>
        </div>

        {view === "expired" || view === "quota" ? (
          <div className="border-b bg-level-warn/8 px-4 py-2.5 text-sm text-foreground">
            {view === "expired"
              ? "This sink has expired. Callbacks sent to it now are refused."
              : "This sink has received its 100 requests. New callbacks are refused; the ones here stay readable."}
          </div>
        ) : null}

        <div className="grid min-h-[30rem] md:grid-cols-[minmax(0,2fr)_minmax(0,3fr)]">
          <div className="border-b md:border-r md:border-b-0">
            <div className="flex items-center gap-2 border-b px-3 py-2">
              <label className="relative flex-1">
                <span className="sr-only">Filter events</span>
                <Search className="pointer-events-none absolute top-1/2 left-2.5 size-3.5 -translate-y-1/2 text-subtle" />
                <input
                  value={query}
                  onChange={(e) => setQuery(e.target.value)}
                  placeholder="Filter by event"
                  className="h-8 w-full rounded-md border border-input bg-background pr-2 pl-8 text-xs text-foreground placeholder:text-subtle"
                />
              </label>
              <button
                type="button"
                onClick={() => setPaused((v) => !v)}
                className="inline-flex h-8 items-center gap-1.5 rounded-md border px-2.5 text-xs font-medium text-muted-foreground hover:text-foreground"
              >
                {isPaused ? <Play className="size-3.5" /> : <Pause className="size-3.5" />}
                {isPaused ? "Resume" : "Pause"}
              </button>
            </div>
            {events.length === 0 ? (
              <div className="flex h-64 flex-col items-center justify-center gap-2 px-6 text-center">
                <p className="text-sm font-medium text-foreground">{view === "waiting" ? "Send a callback to this URL" : "No events match"}</p>
                <p className="text-xs text-muted-foreground">{view === "waiting" ? "Each request shows up here the moment it arrives." : "Clear the filter to see every event."}</p>
              </div>
            ) : (
              <ul className="p-2" aria-label="Received callbacks">
                {events.map((e) => (
                  <li key={e.id}>
                    <button
                      type="button"
                      onClick={() => setSelected(e.id)}
                      aria-pressed={event?.id === e.id}
                      className={cn(
                        "grid w-full grid-cols-[auto_minmax(0,1fr)_auto] items-center gap-2.5 rounded-lg px-3 py-2.5 text-left hover:bg-accent/60",
                        event?.id === e.id && "bg-accent",
                      )}
                    >
                      <span className="rounded border border-level-info/30 bg-level-info/10 px-1.5 font-mono text-[10.5px] text-level-info">WEBHOOK POST</span>
                      <span className="truncate font-mono text-[12px] text-foreground">{e.name}</span>
                      <span className="font-mono text-[11px] text-subtle">{e.time}</span>
                    </button>
                  </li>
                ))}
              </ul>
            )}
          </div>

          <div className="min-w-0">
            {event ? (
              <div className="p-4">
                <div className="flex flex-wrap items-center gap-x-4 gap-y-1 font-mono text-[12px]">
                  <span className="text-muted-foreground">POST</span>
                  <span className="text-foreground">/wh/&lt;sink_id&gt;</span>
                  <span className="text-foreground/85">200</span>
                  <span className="text-subtle">2026-12-19 {event.time}</span>
                </div>
                <div className="mt-4 flex items-center justify-between gap-2">
                  <Tabs
                    size="sm"
                    label="Request detail"
                    value={tab}
                    onChange={setTab}
                    tabs={[
                      { value: "headers", label: "Headers" },
                      { value: "body", label: "Body" },
                    ]}
                  />
                  <CopyButton value={tab === "headers" ? headersText : bodyText} label={`Copy ${tab}`}>
                    Copy
                  </CopyButton>
                </div>
                <pre className="mt-3 max-h-64 overflow-auto rounded-lg border bg-background px-3 py-2.5 font-mono text-[12px] leading-6 text-foreground/90" role="tabpanel">
                  {tab === "headers" ? headersText : bodyText}
                </pre>
                <div className="mt-4 grid grid-cols-1 gap-2 sm:grid-cols-2">
                  <div className="rounded-lg border px-3 py-2 text-xs">
                    <p className="text-subtle">Sink answered</p>
                    <p className="mt-0.5 font-mono text-foreground">Sample response: 200 OK</p>
                  </div>
                  <div className={cn("rounded-lg border px-3 py-2 text-xs", view === "local-down" && "border-level-error/30")}>
                    <p className="text-subtle">Your localhost answered</p>
                    <p className={cn("mt-0.5 font-mono", view === "local-down" ? "text-level-error" : "text-foreground")}>
                      {view === "local-down" ? "Local target unavailable: connection refused" : "Local response: 200 OK"}
                    </p>
                  </div>
                </div>
                <button
                  type="button"
                  disabled
                  title="Replay is not built. This is a design preview."
                  className="mt-4 inline-flex h-9 cursor-not-allowed items-center gap-1.5 rounded-md border border-dashed px-3 text-xs text-subtle"
                >
                  <RotateCw className="size-3.5" />
                  Replay · demo only
                </button>
              </div>
            ) : (
              <div className="flex h-full min-h-48 items-center justify-center text-sm text-muted-foreground">Select a callback to see it.</div>
            )}
          </div>
        </div>

        <div className="border-t px-4 py-3">
          <p className="text-xs text-subtle">Forward to localhost</p>
          <pre className="mt-1.5 overflow-x-auto font-mono text-[12px] leading-6 text-muted-foreground">
            {`npx @qiklog/mcp listen --sink <sink_id> --token <read_token> --forward http://localhost:3000/api/webhooks/stripe`}
          </pre>
        </div>
      </div>
    </div>
  );
}
