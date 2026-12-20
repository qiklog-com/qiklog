import { LiveFeed } from "./feed";

/** The opening product shot: a real feed component running on clearly labelled sample traffic. */
export function HeroFeed({ height = "h-[26.5rem]" }: { height?: string }) {
  return (
    <div className={`${height} overflow-hidden rounded-xl border shadow-2xl shadow-background`}>
      <LiveFeed
        linkId="checkout-debug"
        scenario="streaming"
        variant="compact"
        label={
          <span className="flex min-w-0 items-center gap-2">
            <span className="truncate font-mono text-xs text-foreground">checkout-debug</span>
            <span className="shrink-0 rounded border px-1.5 py-px font-mono text-[10px] tracking-wide text-muted-foreground uppercase">
              Demo
            </span>
          </span>
        }
      />
    </div>
  );
}
