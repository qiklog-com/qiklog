import { useState } from "react";

import { RequestCard } from "./request-card";
import { sampleRequest } from "@/lib/qiklog/demo-source";
import { groupLines } from "@/lib/qiklog/feed-logic";

const SAMPLE = groupLines(sampleRequest(Date.UTC(2026, 11, 19, 14, 2, 11, 480)))[0];

/** One sample request, open, so the browser, server and SQL lines read as one story. */
export function TraceSample() {
  const [expanded, setExpanded] = useState(true);
  if (SAMPLE?.kind !== "request") return null;
  return (
    <ol className="@container min-w-0 self-start">
      <RequestCard group={SAMPLE} lines={SAMPLE.lines} expanded={expanded} onToggle={() => setExpanded((v) => !v)} staticTime />
    </ol>
  );
}
