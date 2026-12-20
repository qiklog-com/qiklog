import { ArrowRight, Github, RotateCcw, Send } from "lucide-react";
import { useCallback, useEffect, useState } from "react";

import { CopyButton } from "@/components/qiklog/bits";
import { cn } from "@/lib/utils";

/**
 * The real free-link flow: POST {api}/l makes a link (24 hours, 500 lines), the page shows its
 * addresses and its live tail, and "Send a test line" posts 'it broke' to it. The API is called
 * directly, not through this site, so its per-address limit sees the visitor.
 */
interface Link {
  id: string;
  url: string;
  expiresAt: string;
}

const STORE_KEY = "qiklog-link";

function isLink(value: unknown): value is Link {
  const v = value as Partial<Link> | null;
  return Boolean(
    v && typeof v.id === "string" && /^[a-z0-9]{12}$/.test(v.id) && typeof v.url === "string" && /^https?:\/\//.test(v.url),
  );
}

type State = { kind: "idle" } | { kind: "pending" } | { kind: "error"; message: string; retry: boolean } | { kind: "ready"; link: Link };

const primary =
  "group inline-flex h-11 w-full items-center justify-center gap-2 rounded-md bg-primary px-5 text-sm font-semibold text-primary-foreground transition-opacity hover:opacity-90 disabled:opacity-60 focus-visible:outline-2 focus-visible:outline-offset-2";
const secondary =
  "inline-flex h-11 w-full items-center justify-center gap-2 rounded-md border px-5 text-sm font-medium text-foreground hover:bg-accent focus-visible:outline-2 focus-visible:outline-offset-2";

export function StartLink({ api, app, signUpUrl }: { api: string; app: string; signUpUrl: string }) {
  const [state, setState] = useState<State>({ kind: "idle" });
  const [githubOpen, setGithubOpen] = useState(false);
  const [status, setStatus] = useState("");
  const [sending, setSending] = useState(false);
  const [landed, setLanded] = useState(false);
  const [theme, setTheme] = useState<"dark" | "light">("dark");

  // Coming back within the day: pick up the same link instead of minting another.
  useEffect(() => {
    setTheme(document.documentElement.classList.contains("light") ? "light" : "dark");
    try {
      const saved = JSON.parse(window.localStorage.getItem(STORE_KEY) ?? "null");
      if (isLink(saved) && Date.parse(saved.expiresAt) > Date.now()) setState({ kind: "ready", link: saved });
    } catch {
      // Storage is optional.
    }
  }, []);

  // The tail frame reports each line it paints. The first one is the moment to mention accounts.
  useEffect(() => {
    const onMessage = (event: MessageEvent) => {
      if (event.data?.type === "qiklog-log") setLanded(true);
    };
    window.addEventListener("message", onMessage);
    return () => window.removeEventListener("message", onMessage);
  }, []);

  const create = useCallback(async () => {
    setState({ kind: "pending" });
    setStatus("");
    try {
      const res = await fetch(`${api}/l`, { method: "POST" });
      if (res.status === 429) {
        setState({ kind: "error", message: "Too many new links from this address. Try again next hour.", retry: false });
        return;
      }
      if (!res.ok) throw new Error("create failed");
      const created = await res.json();
      if (!isLink(created)) throw new Error("unexpected response");
      const link = { id: created.id, url: created.url, expiresAt: created.expiresAt };
      try {
        window.localStorage.setItem(STORE_KEY, JSON.stringify(link));
      } catch {
        // Storage is optional.
      }
      setLanded(false);
      setState({ kind: "ready", link });
    } catch {
      setState({ kind: "error", message: "Could not make a link right now. Try again in a minute.", retry: true });
    }
  }, [api]);

  const startOver = () => {
    try {
      window.localStorage.removeItem(STORE_KEY);
    } catch {
      // Storage is optional.
    }
    setStatus("");
    setLanded(false);
    setState({ kind: "idle" });
  };

  const sendTestLine = async (link: Link) => {
    setSending(true);
    try {
      const res = await fetch(link.url, { method: "POST", body: "it broke" });
      if (res.status === 402) setStatus("This link is full. Reading still works.");
      else if (res.status === 404 || res.status === 410) setStatus("This link has expired. Get a new one.");
      else if (!res.ok) setStatus("Could not send the line.");
      else setStatus("Sent. Now try it from your own code.");
    } catch {
      setStatus("Could not send the line.");
    } finally {
      window.setTimeout(() => setSending(false), 1000);
    }
  };

  if (state.kind === "ready") {
    const { link } = state;
    const fields = [
      { label: "Send lines to", value: link.url, hint: `curl ${link.url} -d "it broke"` },
      { label: "Watch in a browser", value: `${app}/l/${link.id}` },
      { label: "Read as plain text", value: `${link.url}/raw?last=50` },
    ];
    return (
      <div className="mx-auto w-full max-w-3xl">
        <div className="text-center">
          <h1 className="text-[2rem] leading-tight font-semibold tracking-tight sm:text-[2.5rem]">Your link is ready.</h1>
          <p className="mt-3 text-muted-foreground">
            It lasts 24 hours and holds 500 lines. Anyone with this link can read it, so do not log secrets.
          </p>
        </div>

        <div className="mt-10 space-y-3">
          {fields.map((field) => (
            <div key={field.label}>
              <p className="text-sm font-medium text-foreground">{field.label}</p>
              <div className="mt-1.5 flex items-center gap-1 rounded-md border bg-card py-1 pr-1 pl-3">
                <code className="min-w-0 flex-1 truncate font-mono text-[13px] text-foreground">{field.value}</code>
                <CopyButton value={field.value} label={`Copy: ${field.label}`}>
                  Copy
                </CopyButton>
              </div>
              {field.hint ? (
                <div className="mt-1.5 flex items-center gap-1 rounded-md border bg-background py-1 pr-1 pl-3">
                  <code className="min-w-0 flex-1 truncate font-mono text-[12px] text-muted-foreground">{field.hint}</code>
                  <CopyButton value={field.hint} label="Copy the curl command" />
                </div>
              ) : null}
            </div>
          ))}
        </div>

        <div className="mt-6 flex flex-wrap items-center gap-3">
          <button
            type="button"
            disabled={sending}
            onClick={() => void sendTestLine(link)}
            className="inline-flex h-10 items-center gap-2 rounded-md bg-primary px-4 text-sm font-semibold text-primary-foreground hover:opacity-90 disabled:opacity-60"
          >
            <Send className="size-4" />
            Send a test line
          </button>
          <a href={`${app}/l/${link.id}`} target="_blank" rel="noopener" className="inline-flex h-10 items-center rounded-md border px-4 text-sm font-medium hover:bg-accent">
            Open the tail in its own tab
          </a>
          <a href="/docs/quickstart/" className="inline-flex h-10 items-center px-2 text-sm text-muted-foreground hover:text-foreground">
            Quickstart
          </a>
          <button type="button" onClick={startOver} className="ml-auto inline-flex h-10 items-center gap-1.5 px-2 text-sm text-muted-foreground hover:text-foreground">
            <RotateCcw className="size-3.5" />
            New link
          </button>
        </div>
        <p className="mt-3 min-h-5 text-sm text-muted-foreground" aria-live="polite">
          {status}
        </p>

        <div className="mt-4 h-[26rem] overflow-hidden rounded-xl border bg-surface">
          <iframe title="Live tail for your log link" src={`${app}/embed/l/${link.id}?theme=${theme}`} className="h-full w-full" />
        </div>
        <p className={cn("mt-4 text-sm text-muted-foreground", !landed && "invisible")}>
          That is QikLog.{" "}
          <a href={signUpUrl} className="text-foreground underline decoration-subtle underline-offset-4 hover:decoration-foreground">
            Create a free account
          </a>{" "}
          for logs that stay private and do not expire.
        </p>
      </div>
    );
  }

  return (
    <div className="mx-auto w-full max-w-[440px]">
      <div className="text-center">
        <h1 className="text-[2rem] leading-tight font-semibold tracking-tight sm:text-[2.5rem]">Get a link. Start logging.</h1>
        <p className="mt-3 text-muted-foreground">No account needed to try it.</p>
      </div>

      <div className="mt-10 rounded-xl border bg-card p-6">
        <button type="button" onClick={() => void create()} disabled={state.kind === "pending"} className={primary}>
          {state.kind === "pending" ? "Making your link…" : "Get a link, free"}
          {state.kind === "pending" ? null : <ArrowRight className="size-4 transition-transform group-hover:translate-x-0.5" />}
        </button>
        <p className="mt-3 text-center text-xs text-subtle">24 hours · 500 lines</p>

        {state.kind === "error" ? (
          <div className="mt-4 rounded-md border border-level-error/30 bg-level-error/8 px-3 py-2.5 text-sm text-foreground" role="alert">
            {state.message}
            {state.retry ? (
              <button type="button" onClick={() => void create()} className="ml-2 font-medium underline underline-offset-4">
                Retry
              </button>
            ) : null}
          </div>
        ) : null}

        <div className="my-6 flex items-center gap-3 text-xs text-subtle">
          <span className="h-px flex-1 bg-border" />
          Or use your account
          <span className="h-px flex-1 bg-border" />
        </div>

        <a href={signUpUrl} className={secondary}>
          Create a free account
        </a>
        <button
          type="button"
          onClick={() => setGithubOpen((v) => !v)}
          aria-expanded={githubOpen}
          className={cn(secondary, "mt-2 text-muted-foreground")}
        >
          <Github className="size-4" />
          Continue with GitHub
        </button>
        {githubOpen ? (
          <p className="mt-3 rounded-md border border-dashed px-3 py-2.5 text-sm text-muted-foreground">
            GitHub sign-in is not available yet. Create an account with your email instead.
          </p>
        ) : null}
      </div>
    </div>
  );
}
