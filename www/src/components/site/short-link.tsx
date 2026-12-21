import QRCode from "qrcode";
import { useEffect, useState, type FormEvent } from "react";

import { PreviewBadge } from "./preview-badge";
import { CopyButton } from "@/components/qiklog/bits";
import { cn } from "@/lib/utils";

/** Design preview of short link + QR. The QR is real (it encodes the destination shown); no redirect is created. */
const CLICKS = [
  { time: "14:41:07", device: "Mobile", region: "United Kingdom", referrer: "example.com" },
  { time: "14:39:52", device: "Desktop", region: "United States", referrer: "Direct / unknown" },
  { time: "14:38:15", device: "Mobile", region: "Germany", referrer: "Direct / unknown" },
  { time: "14:36:40", device: "Desktop", region: "United States", referrer: "news.example.org" },
];

function validUrl(value: string): URL | null {
  try {
    const url = new URL(value.trim());
    return url.protocol === "https:" || url.protocol === "http:" ? url : null;
  } catch {
    return null;
  }
}

export function ShortLink() {
  const [destination, setDestination] = useState("https://example.com");
  const [error, setError] = useState("");
  const [created, setCreated] = useState<URL | null>(null);
  const [svg, setSvg] = useState("");
  const [paused, setPaused] = useState(false);
  const [selected, setSelected] = useState<number | null>(null);

  useEffect(() => {
    if (!created) return;
    let cancelled = false;
    QRCode.toString(created.toString(), { type: "svg", margin: 1, errorCorrectionLevel: "M", color: { dark: "#0a0b0d", light: "#ffffff" } })
      .then((out) => {
        if (!cancelled) setSvg(out);
      })
      .catch(() => setSvg(""));
    return () => {
      cancelled = true;
    };
  }, [created]);

  const submit = (event: FormEvent) => {
    event.preventDefault();
    if (!destination.trim()) {
      setError("Enter a destination URL.");
      return;
    }
    const url = validUrl(destination);
    if (!url) {
      setError("Enter a full URL that starts with https:// or http://.");
      return;
    }
    setError("");
    setCreated(url);
  };

  return (
    <div>
      <div className="flex justify-end">
        <PreviewBadge />
      </div>
      <div className="mt-4 grid grid-cols-1 gap-6 lg:grid-cols-[minmax(0,5fr)_minmax(0,7fr)]">
        <div className="rounded-xl border bg-card p-6">
          <form onSubmit={submit} noValidate>
            <label htmlFor="destination" className="text-sm font-medium">
              Destination URL
            </label>
            <input
              id="destination"
              value={destination}
              onChange={(e) => {
                setDestination(e.target.value);
                if (error) setError("");
              }}
              inputMode="url"
              autoComplete="off"
              aria-invalid={error ? true : undefined}
              aria-describedby="destination-error"
              className="mt-2 h-11 w-full rounded-md border border-input bg-background px-3 font-mono text-sm"
            />
            <p id="destination-error" className="mt-1.5 min-h-5 text-xs text-level-error">
              {error}
            </p>
            <button type="submit" className="mt-1 inline-flex h-11 w-full items-center justify-center rounded-md bg-primary px-5 text-sm font-semibold text-primary-foreground hover:opacity-90">
              Create demo link
            </button>
          </form>

          {created ? (
            <div className="mt-6 border-t pt-6">
              <p className="text-sm font-medium">Short URL</p>
              <div className="mt-1.5 flex items-center gap-1 rounded-md border bg-background py-1 pr-1 pl-3">
                <code className="min-w-0 flex-1 truncate font-mono text-[13px]">&lt;returned short URL&gt;</code>
                <CopyButton value="<returned short URL>" label="Copy short URL" />
              </div>
              <div className="mt-5 flex items-start gap-4">
                <div className="size-32 shrink-0 overflow-hidden rounded-lg border bg-white p-1" aria-label={`QR code for ${created.toString()}`} role="img">
                  {svg ? <div className="size-full [&>svg]:size-full" dangerouslySetInnerHTML={{ __html: svg }} /> : null}
                </div>
                <div className="min-w-0 text-xs text-muted-foreground">
                  <p className="font-medium text-foreground">Sample QR → {created.host}</p>
                  <p className="mt-1">This QR opens the destination directly. A real one would point at the short URL, so each scan lands in the stream.</p>
                  <p className="mt-3">Click stream</p>
                  <code className="mt-1 block truncate font-mono text-foreground">&lt;returned click stream URL&gt;</code>
                </div>
              </div>
            </div>
          ) : null}
        </div>

        <div className="overflow-hidden rounded-xl border bg-surface">
          <header className="flex items-center gap-3 border-b px-4 py-3">
            <span className="font-mono text-sm">Clicks</span>
            <span className="flex items-center gap-1.5 text-xs">
              <span className={cn("size-2 rounded-full", created && !paused ? "bg-live" : "border border-subtle")} aria-hidden />
              {created ? (paused ? "Demo · Paused" : "Demo · Live") : "Waiting"}
            </span>
            <button
              type="button"
              onClick={() => setPaused((v) => !v)}
              disabled={!created}
              className="ml-auto inline-flex h-8 items-center rounded-md border px-2.5 text-xs font-medium text-muted-foreground hover:text-foreground disabled:opacity-50"
            >
              {paused ? "Resume" : "Pause"}
            </button>
          </header>
          {created ? (
            <div className="overflow-x-auto">
              <table className="w-full min-w-[34rem] text-left text-sm">
                <thead className="border-b text-xs text-subtle">
                  <tr>
                    <th className="px-4 py-2 font-normal">Time</th>
                    <th className="px-4 py-2 font-normal">Event</th>
                    <th className="px-4 py-2 font-normal">Device</th>
                    <th className="px-4 py-2 font-normal">Region</th>
                    <th className="px-4 py-2 font-normal">Referrer</th>
                  </tr>
                </thead>
                <tbody className="divide-y font-mono text-[12.5px]">
                  {CLICKS.map((click, index) => (
                    <tr
                      key={click.time}
                      onClick={() => setSelected(index)}
                      className={cn("cursor-pointer hover:bg-accent/50", selected === index && "bg-accent")}
                    >
                      <td className="px-4 py-2.5 text-subtle">{click.time}</td>
                      <td className="px-4 py-2.5 text-foreground">Redirect</td>
                      <td className="px-4 py-2.5 text-muted-foreground">{click.device}</td>
                      <td className="px-4 py-2.5 text-muted-foreground">{click.region}</td>
                      <td className="px-4 py-2.5 text-muted-foreground">{click.referrer}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          ) : (
            <div className="flex h-72 flex-col items-center justify-center gap-2 text-center">
              <p className="text-sm font-medium">Clicks will appear here</p>
              <p className="text-xs text-muted-foreground">Create a demo link to see sample redirects.</p>
            </div>
          )}
          <p className="border-t px-4 py-2.5 text-xs text-subtle">
            Regions are approximate and devices come from the user agent. A redirect is not always a QR scan.
          </p>
        </div>
      </div>
    </div>
  );
}
