import { CopyButton } from "@/components/qiklog/bits";
import { cn } from "@/lib/utils";

/** A labelled code block with a copy button that copies exactly what is shown. */
export function CodeBlock({ code, label, note, className }: { code: string; label: string; note?: string; className?: string }) {
  return (
    <div className={cn("overflow-hidden rounded-lg border bg-card", className)}>
      <div className="flex items-center justify-between gap-2 border-b py-1 pr-1.5 pl-4">
        <span className="font-mono text-[11px] tracking-wide text-muted-foreground">{label}</span>
        <CopyButton value={code} label={`Copy ${label}`}>
          Copy
        </CopyButton>
      </div>
      <pre className="overflow-x-auto px-4 py-3.5 font-mono text-[12.5px] leading-6 text-foreground/90">
        <code>{code}</code>
      </pre>
      {note ? <p className="border-t px-4 py-2 text-xs text-muted-foreground">{note}</p> : null}
    </div>
  );
}
