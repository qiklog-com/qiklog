import { SnippetTabs } from "./snippet-tabs";
import { snippetsFor, type Snippet } from "@/lib/qiklog/snippets";

type Key = keyof ReturnType<typeof snippetsFor>;

/** SnippetTabs for Astro pages: pass the snippet names, get working samples for a link. */
export function Snippets({ ids, url = "https://qiklog.com/l/your-link", className }: { ids: Key[]; url?: string; className?: string }) {
  const all = snippetsFor(url);
  const list = ids.map((id) => all[id]) as [Snippet, ...Snippet[]];
  return <SnippetTabs snippets={list} url={url} className={className} />;
}
