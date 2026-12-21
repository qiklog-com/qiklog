import {
  Bug,
  Database,
  Ellipsis,
  Globe,
  Info,
  OctagonAlert,
  Server,
  TriangleAlert,
  type LucideIcon,
} from "lucide-react";

import type { Level, Source } from "./types";

export const LEVEL_META: Record<Level, { label: string; icon: LucideIcon; text: string; chip: string }> = {
  trace: {
    label: "Trace",
    icon: Ellipsis,
    text: "text-level-trace",
    chip: "border-level-trace/30 bg-level-trace/10 text-level-trace",
  },
  debug: {
    label: "Debug",
    icon: Bug,
    text: "text-level-debug",
    chip: "border-level-debug/30 bg-level-debug/10 text-level-debug",
  },
  info: {
    label: "Info",
    icon: Info,
    text: "text-level-info",
    chip: "border-level-info/30 bg-level-info/10 text-level-info",
  },
  warn: {
    label: "Warn",
    icon: TriangleAlert,
    text: "text-level-warn",
    chip: "border-level-warn/30 bg-level-warn/10 text-level-warn",
  },
  error: {
    label: "Error",
    icon: OctagonAlert,
    text: "text-level-error",
    chip: "border-level-error/35 bg-level-error/10 text-level-error",
  },
};

export const SOURCE_META: Record<
  Source,
  { label: string; short: string; icon: LucideIcon; text: string; bg: string; chip: string }
> = {
  browser: {
    label: "Browser",
    short: "browser",
    icon: Globe,
    text: "text-src-browser",
    bg: "bg-src-browser",
    chip: "border-src-browser/30 bg-src-browser/10 text-src-browser",
  },
  server: {
    label: "Server",
    short: "server",
    icon: Server,
    text: "text-src-server",
    bg: "bg-src-server",
    chip: "border-src-server/30 bg-src-server/10 text-src-server",
  },
  sql: {
    label: "SQL",
    short: "sql",
    icon: Database,
    text: "text-src-sql",
    bg: "bg-src-sql",
    chip: "border-src-sql/30 bg-src-sql/10 text-src-sql",
  },
};
