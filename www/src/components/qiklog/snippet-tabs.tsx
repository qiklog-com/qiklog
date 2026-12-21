import { useState } from "react";

import { CopyButton } from "./bits";
import type { Snippet } from "@/lib/qiklog/snippets";
import { cn } from "@/lib/utils";

/** Code samples tabbed by language, with the link itself picked out. */
export function SnippetTabs({
  snippets,
  url,
  className,
}: {
  snippets: [Snippet, ...Snippet[]];
  url: string;
  className?: string | undefined;
}) {
  const [active, setActive] = useState(snippets[0].id);
  const current = snippets.find((snippet) => snippet.id === active) ?? snippets[0];

  return (
    <div className={cn("overflow-hidden rounded-lg border bg-card", className)}>
      <div className="flex items-center justify-between gap-2 border-b pr-2">
        <div className="qk-no-scrollbar flex min-w-0 overflow-x-auto" role="tablist" aria-label="Language">
          {snippets.map((snippet) => (
            <button
              key={snippet.id}
              type="button"
              role="tab"
              aria-selected={snippet.id === current.id}
              onClick={() => setActive(snippet.id)}
              className={cn(
                "shrink-0 border-b-2 px-3.5 py-2.5 text-xs font-medium transition-colors focus-visible:outline-hidden focus-visible:ring-2 focus-visible:ring-ring focus-visible:ring-inset",
                snippet.id === current.id
                  ? "border-foreground text-foreground"
                  : "border-transparent text-muted-foreground hover:text-foreground",
              )}
            >
              {snippet.label}
            </button>
          ))}
        </div>
        <CopyButton value={current.code} label={`Copy ${current.label} snippet`}>
          Copy
        </CopyButton>
      </div>
      <pre role="tabpanel" className="overflow-x-auto px-4 py-3.5 font-mono text-[12.5px] leading-6 text-muted-foreground">
        <code>
          {current.code.split("\n").map((row, index) => {
            const comment = /^\s*(\/\/|<!--|#)/.test(row);
            const parts = row.split(url);
            return (
              <span key={index} className={cn("block", comment && "text-subtle")}>
                {parts.map((part, partIndex) => (
                  <span key={partIndex}>
                    {partIndex > 0 ? <span className="text-foreground">{url}</span> : null}
                    {part}
                  </span>
                ))}
                {row === "" ? "\n" : null}
              </span>
            );
          })}
        </code>
      </pre>
    </div>
  );
}
