import { Check, Minus } from "lucide-react";
import { useEffect, useState } from "react";

import { Accordion, Tabs } from "./ui";
import { cn } from "@/lib/utils";

type Path = "human" | "x402";
type Cycle = "monthly" | "yearly";

const btnPrimary =
  "inline-flex h-11 w-full items-center justify-center rounded-md bg-primary px-5 text-sm font-semibold text-primary-foreground transition-opacity hover:opacity-90 focus-visible:outline-2 focus-visible:outline-offset-2";
const btnSecondary =
  "inline-flex h-11 w-full items-center justify-center rounded-md border px-5 text-sm font-medium text-foreground hover:bg-accent focus-visible:outline-2 focus-visible:outline-offset-2";
const tbd = "rounded border px-1.5 py-px font-mono text-[10px] tracking-wide text-muted-foreground uppercase";

/**
 * Pricing. Free and Pro are the live plans (checkout runs in the dashboard). Team, yearly prices
 * and x402 are not offered yet, and say so.
 */
export function Pricing({ signUpUrl, billingUrl }: { signUpUrl: string; billingUrl: string }) {
  const [path, setPath] = useState<Path>("human");
  const [cycle, setCycle] = useState<Cycle>("monthly");

  // Keep the tab in the address, so a link to the x402 table opens it.
  useEffect(() => {
    if (window.location.hash === "#x402") setPath("x402");
  }, []);
  const choosePath = (next: Path) => {
    setPath(next);
    history.replaceState(null, "", next === "x402" ? "#x402" : window.location.pathname);
  };

  return (
    <div>
      <div className="flex flex-col items-center gap-3">
        <Tabs
          label="Pricing path"
          value={path}
          onChange={choosePath}
          tabs={[
            { value: "human", label: "Human plans" },
            { value: "x402", label: "x402 pay-per-use" },
          ]}
        />
        <p className="text-sm text-muted-foreground">Using AI? You can still use a human plan.</p>
      </div>

      <div role="tabpanel" className="mt-12">
        {path === "human" ? (
          <HumanPlans cycle={cycle} setCycle={setCycle} signUpUrl={signUpUrl} billingUrl={billingUrl} />
        ) : (
          <X402 />
        )}
      </div>

      <section className="mx-auto mt-24 max-w-3xl" aria-labelledby="faq">
        <h2 id="faq" className="text-[1.75rem] font-semibold tracking-tight">Questions</h2>
        <div className="mt-6">
          <Accordion
            items={[
              {
                q: "Do I need an account to try QikLog?",
                a: "No. A free log link needs no account. It lasts 24 hours and holds up to 500 lines. Create a free account when you want logs that stay private and do not expire.",
              },
              {
                q: "If I use AI, do I have to pay with x402?",
                a: "No. People use the plans whether or not they use AI. x402 is a separate pay-per-use path for programs that pay for themselves, and it is not live yet.",
              },
              {
                q: "What happens when I go over my monthly lines?",
                a: "New lines are paused until next month or until you upgrade. Your existing logs always stay readable.",
              },
              {
                q: "Can I pay yearly?",
                a: "Not yet. Pro is billed monthly and you can cancel anytime from Billing; Pro lasts to the end of the month you paid for.",
              },
              {
                q: "What happens when a free link expires?",
                a: (
                  <>
                    After 24 hours the link answers <code className="font-mono text-foreground">410 Gone</code>. A link that is full answers{" "}
                    <code className="font-mono text-foreground">402</code> to new lines, and reading still works. See{" "}
                    <a href="/docs/log-links/#limits" className="text-foreground underline underline-offset-4">
                      log link limits
                    </a>
                    .
                  </>
                ),
              },
            ]}
          />
        </div>
      </section>
    </div>
  );
}

function HumanPlans({
  cycle,
  setCycle,
  signUpUrl,
  billingUrl,
}: {
  cycle: Cycle;
  setCycle: (cycle: Cycle) => void;
  signUpUrl: string;
  billingUrl: string;
}) {
  const yearly = cycle === "yearly";
  const plans = [
    {
      name: "Free",
      price: "$0",
      per: yearly ? "/year" : "/month",
      blurb: "Try the link-to-live workflow, then keep your logs.",
      features: ["10,000 log lines a month", "Live tail in the browser", "API keys, CLI, Serilog sink"],
      cta: { label: "Create a free account", href: signUpUrl, primary: false },
    },
    {
      name: "Pro",
      recommended: true,
      price: yearly ? null : "$9",
      per: "/month",
      blurb: "For your regular debugging workflow.",
      features: ["500,000 log lines a month", "Everything in Free", "Cancel anytime from Billing"],
      cta: { label: "Upgrade to Pro", href: billingUrl, primary: true },
    },
    {
      name: "Team",
      price: null,
      per: "",
      blurb: "For teams debugging together.",
      features: ["Entitlements to be announced"],
      cta: null,
    },
  ];

  return (
    <div>
      <div className="flex justify-center">
        <Tabs
          size="sm"
          label="Billing period"
          value={cycle}
          onChange={setCycle}
          tabs={[
            { value: "monthly", label: "Monthly" },
            { value: "yearly", label: "Yearly" },
          ]}
        />
      </div>

      <div className="mt-8 grid grid-cols-1 gap-4 lg:grid-cols-3">
        {plans.map((plan) => (
          <article
            key={plan.name}
            className={cn("flex flex-col rounded-xl border bg-card p-6", plan.recommended && "border-foreground/30 ring-1 ring-foreground/10")}
          >
            <div className="flex items-center justify-between gap-2">
              <h2 className="text-lg font-semibold tracking-tight">{plan.name}</h2>
              {plan.recommended ? (
                <span className="rounded-full border px-2.5 py-0.5 text-xs font-medium text-foreground">Recommended</span>
              ) : null}
            </div>
            <p className="mt-4 flex items-baseline gap-1">
              {plan.price ? (
                <>
                  <span className="text-4xl font-semibold tracking-tight">{plan.price}</span>
                  <span className="text-sm text-muted-foreground">{plan.per}</span>
                </>
              ) : (
                <span className="text-2xl font-semibold tracking-tight text-muted-foreground">
                  {yearly && plan.name === "Pro" ? "Yearly price TBD" : "Price TBD"}
                </span>
              )}
            </p>
            <p className="mt-2 text-sm leading-6 text-muted-foreground">{plan.blurb}</p>
            <ul className="mt-6 flex-1 space-y-2.5">
              {plan.features.map((feature) => (
                <li key={feature} className="flex gap-2.5 text-sm text-foreground/90">
                  <Check className="mt-0.5 size-4 shrink-0 text-muted-foreground" />
                  {feature}
                </li>
              ))}
            </ul>
            <div className="mt-8">
              {plan.cta && !(yearly && plan.name === "Pro") ? (
                <a href={plan.cta.href} className={plan.cta.primary ? btnPrimary : btnSecondary}>
                  {plan.cta.label}
                </a>
              ) : (
                <p className="flex h-11 items-center justify-center rounded-md border border-dashed text-sm text-muted-foreground">
                  {plan.name === "Team" ? "Not available yet" : "Monthly billing only for now"}
                </p>
              )}
            </div>
          </article>
        ))}
      </div>

      <p className="mt-6 text-center text-sm text-muted-foreground">
        No account? A free log link lasts 24 hours and holds 500 lines.{" "}
        <a href="/start/" className="text-foreground underline decoration-subtle underline-offset-4 hover:decoration-foreground">
          Get a link, free
        </a>
      </p>

      <section className="mt-20" aria-labelledby="compare">
        <h2 id="compare" className="text-[1.75rem] font-semibold tracking-tight">Compare plans</h2>
        <div className="mt-6 overflow-x-auto rounded-xl border" role="region" aria-label="Plan comparison" tabIndex={0}>
          <table className="w-full min-w-[40rem] text-sm">
            <thead>
              <tr className="border-b bg-card text-left">
                <th className="px-5 py-3 font-medium text-muted-foreground" scope="col"></th>
                <th className="px-5 py-3 font-semibold" scope="col">Free link</th>
                <th className="px-5 py-3 font-semibold" scope="col">Free</th>
                <th className="px-5 py-3 font-semibold" scope="col">Pro</th>
                <th className="px-5 py-3 font-semibold" scope="col">Team</th>
              </tr>
            </thead>
            <tbody className="divide-y">
              {COMPARE.map((row) => (
                <tr key={row.label}>
                  <th scope="row" className="px-5 py-3 text-left font-normal text-muted-foreground">{row.label}</th>
                  {row.values.map((value, index) => (
                    <td key={index} className="px-5 py-3 text-foreground/90">
                      {value === true ? (
                        <Check className="size-4" aria-label="Included" />
                      ) : value === false ? (
                        <Minus className="size-4 text-subtle" aria-label="Not included" />
                      ) : value === "TBD" ? (
                        <span className={tbd}>TBD</span>
                      ) : (
                        value
                      )}
                    </td>
                  ))}
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </section>

      <section className="mt-12 flex flex-col items-start justify-between gap-4 rounded-xl border bg-card p-6 sm:flex-row sm:items-center">
        <div>
          <h2 className="text-lg font-semibold tracking-tight">Enterprise</h2>
          <p className="mt-1 text-sm text-muted-foreground">Contact us about larger volumes and how you need to run QikLog.</p>
        </div>
        <p className="text-sm text-muted-foreground">Contact details to follow</p>
      </section>
    </div>
  );
}

const COMPARE: { label: string; values: (string | boolean)[] }[] = [
  { label: "Account", values: ["Not needed", "Free account", "Paid account", "TBD"] },
  { label: "Retention", values: ["24 hours", "Does not expire", "Does not expire", "TBD"] },
  { label: "Lines", values: ["500 per link", "10,000 a month", "500,000 a month", "TBD"] },
  { label: "Privacy", values: ["Unlisted link", "Private, API keys", "Private, API keys", "TBD"] },
  { label: "Live tail and request cards", values: [true, true, true, true] },
  { label: "Plain-text reads for coding agents", values: [true, true, true, true] },
  { label: "Team access", values: [false, false, false, "TBD"] },
  { label: "Support", values: ["Docs", "Docs", "TBD", "TBD"] },
];

function X402() {
  const rows = [
    { resource: "Free anonymous link", cost: "Free", included: "24 hours; 500 lines; no account or x402" },
    { resource: "Private log session", cost: "$0.01 USDC / session", included: "7 days; 2,000 lines" },
    { resource: "Session top-up", cost: "$0.01 USDC / top-up", included: "+2,000 lines; +7 days" },
    { resource: "Webhook sink", cost: "$0.005 USDC / sink", included: "60-minute default TTL; up to 24h; 100 requests" },
    { resource: "Short link + QR", cost: "$0.005 USDC / bundle", included: "Short URL, QR and click/scan log stream" },
  ];
  return (
    <div className="mx-auto max-w-4xl">
      <div className="flex flex-wrap items-center gap-3">
        <h2 className="text-[1.75rem] font-semibold tracking-tight">Provision a resource. Pay for that use.</h2>
        <span className="rounded border border-warning/40 px-2 py-0.5 font-mono text-[11px] tracking-wide text-warning uppercase">
          Planned · not live
        </span>
      </div>
      <p className="mt-3 max-w-2xl text-[15px] leading-7 text-muted-foreground">
        For programs and agents that pay per request over HTTP 402, in USDC. No subscription, no monthly switch. These are the planned
        prices; nothing here can be bought yet.
      </p>
      <div className="mt-8 overflow-x-auto rounded-xl border" role="region" aria-label="x402 prices" tabIndex={0}>
        <table className="w-full min-w-[36rem] text-sm">
          <thead>
            <tr className="border-b bg-card text-left">
              <th scope="col" className="px-5 py-3 font-semibold">Resource</th>
              <th scope="col" className="px-5 py-3 font-semibold">Cost</th>
              <th scope="col" className="px-5 py-3 font-semibold">Included</th>
            </tr>
          </thead>
          <tbody className="divide-y">
            {rows.map((row) => (
              <tr key={row.resource}>
                <th scope="row" className="px-5 py-3.5 text-left font-medium">{row.resource}</th>
                <td className="px-5 py-3.5 font-mono text-[13px] whitespace-nowrap text-foreground">{row.cost}</td>
                <td className="px-5 py-3.5 text-muted-foreground">{row.included}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      <div className="mt-6 flex flex-wrap items-center justify-between gap-4">
        <p className="text-sm text-muted-foreground">Network: Base primary. Solana secondary. Both planned.</p>
        <a href="/agents/#x402" className="inline-flex h-10 items-center rounded-md border px-4 text-sm font-medium hover:bg-accent">
          Read how x402 will work
        </a>
      </div>
    </div>
  );
}
