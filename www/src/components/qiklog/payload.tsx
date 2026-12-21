import { ChevronRight } from "lucide-react";
import { useMemo, useState } from "react";

import { tokenizeSql, type SqlTokenKind } from "@/lib/qiklog/tokenize";
import type { JsonValue, Payload } from "@/lib/qiklog/types";
import { cn } from "@/lib/utils";

const SQL_CLASS: Record<SqlTokenKind, string> = {
  keyword: "text-syn-keyword",
  string: "text-syn-string",
  number: "text-syn-number",
  param: "text-syn-number",
  comment: "text-subtle italic",
  ident: "text-foreground/90",
  plain: "text-muted-foreground",
};

const BLOCK = "rounded-md border bg-background/60 font-mono text-[12px] leading-5";

export function SqlBlock({ sql, rows, full }: { sql: string; rows?: number | undefined; full?: boolean | undefined }) {
  const tokens = useMemo(() => tokenizeSql(sql), [sql]);
  const lineCount = sql.split("\n").length;
  const [open, setOpen] = useState(false);
  const clamp = !full && !open && lineCount > 4;
  return (
    <div className={BLOCK}>
      <pre className={cn("overflow-x-auto px-3 py-2 whitespace-pre", clamp && "max-h-[5.5rem] overflow-y-hidden")}>
        <code>
          {tokens.map((token, index) => (
            <span key={index} className={SQL_CLASS[token.kind]}>
              {token.text}
            </span>
          ))}
        </code>
      </pre>
      {(rows !== undefined || (!full && lineCount > 4)) && (
        <div className="flex items-center justify-between gap-3 border-t px-3 py-1 font-sans text-[11px] text-subtle">
          <span>{rows !== undefined ? `${rows} ${rows === 1 ? "row" : "rows"}` : ""}</span>
          {!full && lineCount > 4 ? (
            <button
              type="button"
              onClick={() => setOpen((value) => !value)}
              aria-expanded={open}
              className="text-muted-foreground hover:text-foreground"
            >
              {open ? "Show less" : `Show all ${lineCount} lines`}
            </button>
          ) : null}
        </div>
      )}
    </div>
  );
}

function preview(value: JsonValue): string {
  if (value === null) return "null";
  if (typeof value === "string") return JSON.stringify(value);
  if (typeof value !== "object") return String(value);
  if (Array.isArray(value)) return `[${value.length}]`;
  return "{…}";
}

function summary(value: JsonValue[] | { [key: string]: JsonValue }): string {
  if (Array.isArray(value)) {
    const shown = value.slice(0, 3).map(preview).join(", ");
    return `[${shown}${value.length > 3 ? ", …" : ""}]`;
  }
  const entries = Object.entries(value);
  const shown = entries
    .slice(0, 3)
    .map(([key, entry]) => `${key}: ${preview(entry)}`)
    .join(", ");
  return `{ ${shown}${entries.length > 3 ? ", …" : ""} }`;
}

function Primitive({ value }: { value: string | number | boolean | null }) {
  if (typeof value === "string") return <span className="text-syn-string">{JSON.stringify(value)}</span>;
  if (typeof value === "number") return <span className="text-syn-number">{value}</span>;
  return <span className="text-syn-keyword">{String(value)}</span>;
}

function JsonNode({
  name,
  value,
  depth,
  openDepth,
}: {
  name?: string | undefined;
  value: JsonValue;
  depth: number;
  openDepth: number;
}) {
  const [open, setOpen] = useState(depth < openDepth);
  if (value === null || typeof value !== "object") {
    return (
      <div className="pl-4">
        {name !== undefined ? <span className="text-foreground/90">{name}: </span> : null}
        <Primitive value={value} />
      </div>
    );
  }
  const entries: [string, JsonValue][] = Array.isArray(value)
    ? value.map((entry, index) => [String(index), entry])
    : Object.entries(value);
  return (
    <div>
      <button
        type="button"
        onClick={() => setOpen((current) => !current)}
        aria-expanded={open}
        className="flex max-w-full items-start gap-1 text-left hover:text-foreground"
      >
        <ChevronRight className={cn("mt-1 size-3 shrink-0 text-subtle transition-transform", open && "rotate-90")} />
        <span className="min-w-0 truncate">
          {name !== undefined ? <span className="text-foreground/90">{name}: </span> : null}
          <span className="text-muted-foreground">
            {open ? (Array.isArray(value) ? `[${entries.length}]` : `{${entries.length}}`) : summary(value)}
          </span>
        </span>
      </button>
      {open ? (
        <div className="ml-1.5 border-l pl-2">
          {entries.map(([key, entry]) => (
            <JsonNode key={key} name={key} value={entry} depth={depth + 1} openDepth={openDepth} />
          ))}
        </div>
      ) : null}
    </div>
  );
}

export function JsonTree({ value, openDepth = 0 }: { value: JsonValue; openDepth?: number | undefined }) {
  return (
    <div className={cn(BLOCK, "overflow-x-auto px-2 py-1.5")}>
      <JsonNode value={value} depth={0} openDepth={openDepth} />
    </div>
  );
}

export function StackTrace({
  type,
  message,
  frames,
  full,
}: {
  type: string;
  message: string;
  frames: string[];
  full?: boolean | undefined;
}) {
  const [open, setOpen] = useState(false);
  const firstCount = 3;
  const shown = full || open ? frames : frames.slice(0, firstCount);
  const hidden = frames.length - firstCount;
  return (
    <div className={cn(BLOCK, "border-level-error/25 bg-level-error/5")}>
      <div className="px-3 pt-2 break-words">
        <span className="text-level-error">{type}</span>
        <span className="text-foreground/90">: {message}</span>
      </div>
      <ol className="overflow-x-auto px-3 pt-1 pb-2">
        {shown.map((frame, index) => {
          const framework = /^at (Microsoft|System)\./.test(frame);
          return (
            <li key={index} className={cn("whitespace-pre", framework ? "text-subtle" : "text-foreground/85")}>
              {"   "}
              {frame}
            </li>
          );
        })}
      </ol>
      {!full && hidden > 0 ? (
        <button
          type="button"
          onClick={() => setOpen((value) => !value)}
          aria-expanded={open}
          className="flex w-full items-center gap-1.5 border-t border-level-error/20 px-3 py-1 font-sans text-[11px] text-muted-foreground hover:text-foreground"
        >
          <ChevronRight className={cn("size-3 transition-transform", open && "rotate-90")} />
          {open ? "Fold stack trace" : `Show ${hidden} more frames`}
        </button>
      ) : null}
    </div>
  );
}

export function PayloadView({
  payload,
  full,
}: {
  payload: Payload;
  full?: boolean | undefined;
}) {
  if (payload.kind === "sql") return <SqlBlock sql={payload.sql} rows={payload.rows} full={full} />;
  if (payload.kind === "json") return <JsonTree value={payload.value} openDepth={full ? 3 : 0} />;
  return <StackTrace type={payload.type} message={payload.message} frames={payload.frames} full={full} />;
}

export function payloadText(payload: Payload): string {
  if (payload.kind === "sql") return payload.sql;
  if (payload.kind === "json") return JSON.stringify(payload.value, null, 2);
  return [`${payload.type}: ${payload.message}`, ...payload.frames.map((frame) => `   ${frame}`)].join("\n");
}
