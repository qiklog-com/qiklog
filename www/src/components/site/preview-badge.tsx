export function PreviewBadge({ children = "Preview · sample data" }: { children?: string }) {
  return (
    <span className="rounded border border-warning/40 px-1.5 py-0.5 font-mono text-[10.5px] tracking-wide text-warning uppercase">
      {children}
    </span>
  );
}
