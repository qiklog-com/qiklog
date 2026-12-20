import { Pause, Play } from "lucide-react";
import { useEffect, useRef, useState } from "react";

import { usePrefersReducedMotion } from "@/components/qiklog/feed";
import { cn } from "@/lib/utils";

const STEPS = [
  { title: "Request", body: "POST /v1/sessions", detail: "The agent asks for a private log session." },
  { title: "402 Payment Required", body: "$0.01 USDC", detail: "The answer names the price and where to pay." },
  { title: "Signed retry", body: "X-PAYMENT: <signed>", detail: "The agent's wallet signs, and it asks again." },
  { title: "Resource created", body: "201 Created", detail: "7 days, 2,000 lines. The session is the agent's." },
];

/** The 402 flow, one step at a time while it is on screen. Static numbered steps with reduced motion. */
export function X402Flow() {
  const reduced = usePrefersReducedMotion();
  const [active, setActive] = useState(0);
  const [playing, setPlaying] = useState(true);
  const [visible, setVisible] = useState(false);
  const ref = useRef<HTMLDivElement>(null);

  useEffect(() => {
    const element = ref.current;
    if (!element) return;
    const observer = new IntersectionObserver(([entry]) => setVisible(Boolean(entry?.isIntersecting)), { threshold: 0.3 });
    observer.observe(element);
    return () => observer.disconnect();
  }, []);

  const running = playing && visible && !reduced;
  useEffect(() => {
    if (!running) return;
    const timer = window.setInterval(() => {
      if (!document.hidden) setActive((step) => (step + 1) % STEPS.length);
    }, 1800);
    return () => window.clearInterval(timer);
  }, [running]);

  return (
    <div ref={ref}>
      <ol className="grid grid-cols-1 gap-3 md:grid-cols-4">
        {STEPS.map((step, index) => {
          const on = reduced || index === active;
          return (
            <li
              key={step.title}
              className={cn(
                "rounded-xl border bg-card p-5 transition-[opacity,border-color] duration-200",
                on ? "border-foreground/25 opacity-100" : "opacity-55",
              )}
              aria-current={!reduced && index === active ? "step" : undefined}
            >
              <span className="font-mono text-xs text-subtle">0{index + 1}</span>
              <p className="mt-2 text-[15px] font-semibold tracking-tight">{step.title}</p>
              <p className="mt-2 font-mono text-[12px] text-foreground/85">{step.body}</p>
              <p className="mt-2 text-sm leading-6 text-muted-foreground">{step.detail}</p>
            </li>
          );
        })}
      </ol>
      <div className="mt-4 flex items-center justify-between gap-3">
        <p className="text-xs text-muted-foreground">Illustrative protocol flow. Not a live payment.</p>
        {reduced ? null : (
          <button
            type="button"
            onClick={() => setPlaying((value) => !value)}
            className="inline-flex h-9 items-center gap-1.5 rounded-md border px-3 text-xs font-medium text-muted-foreground hover:text-foreground focus-visible:outline-2 focus-visible:outline-offset-2"
          >
            {playing ? <Pause className="size-3.5" /> : <Play className="size-3.5" />}
            {playing ? "Pause" : "Play"}
          </button>
        )}
      </div>
    </div>
  );
}
