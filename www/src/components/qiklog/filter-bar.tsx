import { Search, X } from "lucide-react";
import { useEffect, useRef, useState } from "react";

import { LEVEL_META, SOURCE_META } from "@/lib/qiklog/meta";
import { LEVELS, SOURCES, type FeedFilter } from "@/lib/qiklog/types";
import { cn } from "@/lib/utils";

const CHIP =
  "inline-flex h-7 shrink-0 items-center gap-1.5 rounded-full border px-2.5 text-xs font-medium transition-colors focus-visible:outline-hidden focus-visible:ring-2 focus-visible:ring-ring";
const CHIP_OFF = "border-border bg-transparent text-subtle hover:text-muted-foreground";

function toggle<T>(list: T[], value: T): T[] {
  return list.includes(value) ? list.filter((entry) => entry !== value) : [...list, value];
}

export function FilterBar({
  filter,
  onChange,
  compact,
}: {
  filter: FeedFilter;
  onChange: (filter: FeedFilter) => void;
  compact?: boolean | undefined;
}) {
  const [text, setText] = useState(filter.query);
  const [searchOpen, setSearchOpen] = useState(false);
  const focused = useRef(false);

  useEffect(() => {
    if (!focused.current) setText(filter.query);
  }, [filter.query]);

  const setQuery = (query: string) => {
    setText(query);
    onChange({ ...filter, query });
  };

  const clearRequest = () => {
    const { correlationId: _removed, ...rest } = filter;
    onChange(rest);
  };

  const searchField = (className: string) => (
    <label className={cn("relative items-center", className)}>
      <Search className="pointer-events-none absolute left-2.5 size-3.5 text-subtle" />
      <span className="sr-only">Search lines</span>
      <input
        type="search"
        value={text}
        onChange={(event) => setQuery(event.target.value)}
        onFocus={() => (focused.current = true)}
        onBlur={() => (focused.current = false)}
        placeholder="Search lines, SQL, paths"
        className="h-7 w-full rounded-md border border-input bg-background/60 pr-2 pl-8 text-xs text-foreground placeholder:text-subtle focus-visible:outline-hidden focus-visible:ring-2 focus-visible:ring-ring"
      />
    </label>
  );

  return (
    <div className="border-b bg-surface/95 backdrop-blur-sm">
      <div className="flex items-center gap-2 px-3 py-2">
        <div className="qk-no-scrollbar flex min-w-0 flex-1 items-center gap-1.5 overflow-x-auto">
          {filter.correlationId ? (
            <button
              type="button"
              onClick={clearRequest}
              className={cn(CHIP, "border-foreground/25 bg-foreground/10 text-foreground")}
              aria-label="Stop showing only this request"
            >
              Request <span className="font-mono">{filter.correlationId}</span>
              <X className="size-3" />
            </button>
          ) : null}
          <div className="flex items-center gap-1.5" role="group" aria-label="Levels">
            {LEVELS.map((level) => {
              const meta = LEVEL_META[level];
              const on = filter.levels.includes(level);
              const Icon = meta.icon;
              return (
                <button
                  key={level}
                  type="button"
                  aria-pressed={on}
                  onClick={() => onChange({ ...filter, levels: toggle(filter.levels, level) })}
                  className={cn(CHIP, on ? meta.chip : CHIP_OFF)}
                >
                  <Icon className="size-3.5" />
                  {meta.label}
                </button>
              );
            })}
          </div>
          {!compact ? (
            <>
              <span aria-hidden className="mx-1 h-4 w-px shrink-0 bg-border" />
              <div className="flex items-center gap-1.5" role="group" aria-label="Sources">
                {SOURCES.map((source) => {
                  const meta = SOURCE_META[source];
                  const on = filter.sources.includes(source);
                  const Icon = meta.icon;
                  return (
                    <button
                      key={source}
                      type="button"
                      aria-pressed={on}
                      onClick={() => onChange({ ...filter, sources: toggle(filter.sources, source) })}
                      className={cn(CHIP, on ? meta.chip : CHIP_OFF)}
                    >
                      <Icon className="size-3.5" />
                      {meta.label}
                    </button>
                  );
                })}
              </div>
            </>
          ) : null}
        </div>
        {searchField("hidden w-56 shrink-0 @3xl:flex")}
        <button
          type="button"
          onClick={() => setSearchOpen((value) => !value)}
          aria-expanded={searchOpen}
          aria-label="Search lines"
          className={cn(
            "inline-flex size-7 shrink-0 items-center justify-center rounded-md border text-muted-foreground hover:text-foreground @3xl:hidden",
            (searchOpen || text !== "") && "border-foreground/25 text-foreground",
          )}
        >
          <Search className="size-3.5" />
        </button>
      </div>
      {searchOpen ? <div className="px-3 pb-2 @3xl:hidden">{searchField("flex w-full")}</div> : null}
    </div>
  );
}
