import type { JsonValue, LogLine, Payload, PropertyValue } from "./types";

/*
 * Simulated traffic for the designed screens. Everything the screens need from a stream sits
 * behind LogSource, so a real streaming source can replace createDemoSource later.
 */

export const SCENARIOS = ["streaming", "error-burst", "paused", "empty"] as const;
export type Scenario = (typeof SCENARIOS)[number];

export function parseScenario(value: string | undefined, fallback: Scenario): Scenario {
  const found = SCENARIOS.find((scenario) => scenario === value);
  return found ?? fallback;
}

export type LineDraft = Omit<LogLine, "id" | "ts">;

export interface LogSource {
  subscribe(listener: (batch: LogLine[]) => void): () => void;
  pause(): void;
  resume(): void;
}

export interface DemoSource extends LogSource {
  /** Lines that "already happened" before the page opened. Call before resume(). */
  history(): LogLine[];
  /** Writes one line right now, as a POST to the link would. */
  send(draft: LineDraft): void;
}

type Rng = () => number;
type Timed = LineDraft & { offset: number };
type RequestKind = "ok" | "slow" | "notfound" | "error";

function mulberry32(seed: number): Rng {
  let state = seed >>> 0;
  return () => {
    state = (state + 0x6d2b79f5) >>> 0;
    let t = state;
    t = Math.imul(t ^ (t >>> 15), t | 1);
    t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

export function hashSeed(text: string): number {
  let hash = 2166136261;
  for (let i = 0; i < text.length; i += 1) {
    hash ^= text.charCodeAt(i);
    hash = Math.imul(hash, 16777619);
  }
  return hash >>> 0;
}

const int = (rng: Rng, min: number, max: number) => min + Math.floor(rng() * (max - min + 1));

function pick<T>(rng: Rng, list: readonly [T, ...T[]]): T {
  return list[Math.floor(rng() * list.length)] ?? list[0];
}

function hex(rng: Rng, length: number): string {
  let out = "";
  for (let i = 0; i < length; i += 1) out += Math.floor(rng() * 16).toString(16);
  return out;
}

interface Ctx {
  orderId: number;
  userId: number;
  term: string;
  count: number;
  total: string;
  sku: string;
}

interface Endpoint {
  method: string;
  path: (c: Ctx) => string;
  action: string;
  page: string;
  queries: (c: Ctx) => { sql: string; rows: number }[];
  result: (c: Ctx) => { message: string; properties: Record<string, PropertyValue>; json: JsonValue };
  missing: (c: Ctx) => string;
}

const ENDPOINTS: readonly [Endpoint, ...Endpoint[]] = [
  {
    method: "GET",
    path: (c) => `/api/orders/${c.orderId}`,
    action: "Shop.Api.Controllers.OrdersController.GetById (Shop.Api)",
    page: "/orders",
    queries: (c) => [
      {
        sql: `SELECT TOP(1) [o].[Id], [o].[CustomerId], [o].[Status], [o].[Total], [o].[PlacedAt]
FROM [Orders] AS [o]
WHERE [o].[Id] = @__id_0`,
        rows: 1,
      },
      {
        sql: `SELECT [i].[Id], [i].[Sku], [i].[Quantity], [i].[UnitPrice]
FROM [OrderItems] AS [i]
WHERE [i].[OrderId] = @__id_0
ORDER BY [i].[Id]`,
        rows: c.count,
      },
    ],
    result: (c) => ({
      message: `Loaded order ${c.orderId} with ${c.count} items`,
      properties: { OrderId: c.orderId, ItemCount: c.count, CustomerId: c.userId },
      json: {
        orderId: c.orderId,
        status: "shipped",
        total: Number(c.total),
        customer: { id: c.userId, tier: "plus" },
        items: [
          { sku: c.sku, quantity: 1, unitPrice: 49.5 },
          { sku: "CBL-USB-C-2M", quantity: 2, unitPrice: 12 },
        ],
      },
    }),
    missing: (c) => `Order ${c.orderId} was not found`,
  },
  {
    method: "GET",
    path: (c) => `/api/products?q=${c.term}`,
    action: "Shop.Api.Controllers.ProductsController.Search (Shop.Api)",
    page: "/search",
    queries: (c) => [
      {
        sql: `SELECT [p].[Id], [p].[Name], [p].[Price], [p].[Stock]
FROM [Products] AS [p]
WHERE [p].[IsActive] = 1 AND [p].[Name] LIKE @__term_0
ORDER BY [p].[Name]
OFFSET 0 ROWS FETCH NEXT 24 ROWS ONLY`,
        rows: c.count * 4,
      },
    ],
    result: (c) => ({
      message: `Search "${c.term}" returned ${c.count * 4} products`,
      properties: { Term: c.term, Results: c.count * 4, Page: 1 },
      json: {
        term: c.term,
        page: 1,
        results: c.count * 4,
        facets: { inStock: c.count * 3, onSale: c.count },
      },
    }),
    missing: (c) => `No products match "${c.term}"`,
  },
  {
    method: "POST",
    path: () => "/api/checkout",
    action: "Shop.Api.Controllers.CheckoutController.Submit (Shop.Api)",
    page: "/checkout",
    queries: (c) => [
      {
        sql: `INSERT INTO [Orders] ([CustomerId], [Status], [Total], [PlacedAt])
OUTPUT INSERTED.[Id]
VALUES (@p0, 'pending', @p1, @p2)`,
        rows: 1,
      },
      {
        sql: `UPDATE [Inventory] SET [Reserved] = [Reserved] + @p0
WHERE [Sku] = @p1 AND [Stock] - [Reserved] >= @p0`,
        rows: c.count,
      },
    ],
    result: (c) => ({
      message: `Order ${c.orderId} placed for $${c.total}`,
      properties: { OrderId: c.orderId, Total: Number(c.total), PaymentProvider: "stripe" },
      json: {
        orderId: c.orderId,
        total: Number(c.total),
        currency: "USD",
        payment: { provider: "stripe", status: "authorized", last4: "4242" },
      },
    }),
    missing: () => "Cart is empty or has expired",
  },
  {
    method: "PUT",
    path: () => "/api/cart/items",
    action: "Shop.Api.Controllers.CartController.UpsertItem (Shop.Api)",
    page: "/cart",
    queries: () => [
      {
        sql: `UPDATE [CartItems] SET [Quantity] = @p0, [UpdatedAt] = @p1
WHERE [CartId] = @p2 AND [Sku] = @p3`,
        rows: 1,
      },
    ],
    result: (c) => ({
      message: `Cart updated: ${c.sku} x${c.count}`,
      properties: { Sku: c.sku, Quantity: c.count, CartId: `cart_${c.userId}` },
      json: { cartId: `cart_${c.userId}`, sku: c.sku, quantity: c.count, subtotal: Number(c.total) },
    }),
    missing: (c) => `Sku ${c.sku} is not in the cart`,
  },
  {
    method: "GET",
    path: () => "/api/me",
    action: "Shop.Api.Controllers.AccountController.Me (Shop.Api)",
    page: "/account",
    queries: () => [
      {
        sql: `SELECT TOP(1) [u].[Id], [u].[Email], [u].[DisplayName], [u].[Tier]
FROM [Users] AS [u]
WHERE [u].[Id] = @__userId_0`,
        rows: 1,
      },
    ],
    result: (c) => ({
      message: `Resolved user ${c.userId}`,
      properties: { UserId: c.userId, Tier: "plus" },
      json: { id: c.userId, displayName: "Sam Rivera", tier: "plus", features: ["beta-search", "express"] },
    }),
    missing: (c) => `User ${c.userId} no longer exists`,
  },
];

const ASPNET_FRAMES = [
  "at Microsoft.AspNetCore.Mvc.Infrastructure.ControllerActionInvoker.InvokeActionMethodAsync()",
  "at Microsoft.AspNetCore.Mvc.Infrastructure.ControllerActionInvoker.InvokeNextActionFilterAsync()",
  "at Microsoft.AspNetCore.Mvc.Infrastructure.ResourceInvoker.InvokeFilterPipelineAsync()",
  "at Microsoft.AspNetCore.Routing.EndpointMiddleware.Invoke(HttpContext httpContext)",
  "at Microsoft.AspNetCore.Authorization.AuthorizationMiddleware.Invoke(HttpContext context)",
  "at Microsoft.AspNetCore.Diagnostics.ExceptionHandlerMiddlewareImpl.Invoke(HttpContext context)",
];

const EXCEPTIONS: readonly [Payload, ...Payload[]] = [
  {
    kind: "stack",
    type: "Microsoft.Data.SqlClient.SqlException",
    message:
      "Transaction (Process ID 64) was deadlocked on lock resources with another process and has been chosen as the deadlock victim. Rerun the transaction.",
    frames: [
      "at Microsoft.Data.SqlClient.SqlConnection.OnError(SqlException exception, Boolean breakConnection)",
      "at Microsoft.Data.SqlClient.TdsParser.ThrowExceptionAndWarning(TdsParserStateObject stateObj)",
      "at Microsoft.EntityFrameworkCore.Storage.RelationalCommand.ExecuteReaderAsync(RelationalCommandParameterObject parameterObject, CancellationToken cancellationToken)",
      "at Microsoft.EntityFrameworkCore.DbContext.SaveChangesAsync(Boolean acceptAllChangesOnSuccess, CancellationToken cancellationToken)",
      "at Shop.Api.Services.InventoryService.ReserveAsync(Int32 orderId, CancellationToken ct) in /src/Shop.Api/Services/InventoryService.cs:line 88",
      "at Shop.Api.Services.CheckoutService.SubmitAsync(CheckoutRequest request, CancellationToken ct) in /src/Shop.Api/Services/CheckoutService.cs:line 41",
      "at Shop.Api.Controllers.CheckoutController.Submit(CheckoutRequest request) in /src/Shop.Api/Controllers/CheckoutController.cs:line 27",
      ...ASPNET_FRAMES,
    ],
  },
  {
    kind: "stack",
    type: "System.NullReferenceException",
    message: "Object reference not set to an instance of an object.",
    frames: [
      "at Shop.Api.Pricing.DiscountCalculator.Apply(Order order, Coupon coupon) in /src/Shop.Api/Pricing/DiscountCalculator.cs:line 52",
      "at Shop.Api.Services.OrderService.BuildSummaryAsync(Int32 orderId, CancellationToken ct) in /src/Shop.Api/Services/OrderService.cs:line 117",
      "at Shop.Api.Controllers.OrdersController.GetById(Int32 id) in /src/Shop.Api/Controllers/OrdersController.cs:line 34",
      ...ASPNET_FRAMES,
    ],
  },
  {
    kind: "stack",
    type: "System.Net.Http.HttpRequestException",
    message: "Response status code does not indicate success: 503 (Service Unavailable).",
    frames: [
      "at System.Net.Http.HttpResponseMessage.EnsureSuccessStatusCode()",
      "at Shop.Api.Payments.PaymentsClient.AuthorizeAsync(PaymentRequest request, CancellationToken ct) in /src/Shop.Api/Payments/PaymentsClient.cs:line 63",
      "at Shop.Api.Services.CheckoutService.SubmitAsync(CheckoutRequest request, CancellationToken ct) in /src/Shop.Api/Services/CheckoutService.cs:line 58",
      "at Shop.Api.Controllers.CheckoutController.Submit(CheckoutRequest request) in /src/Shop.Api/Controllers/CheckoutController.cs:line 27",
      ...ASPNET_FRAMES,
    ],
  },
];

const AMBIENT: readonly [LineDraft, ...LineDraft[]] = [
  {
    level: "trace",
    source: "server",
    category: "Shop.Api.Outbox.OutboxDispatcher",
    message: "Outbox poll: 0 messages pending",
  },
  {
    level: "debug",
    source: "server",
    category: "Shop.Api.Caching.ProductCache",
    message: "Cache hit ratio 94.2% over the last 60s",
    properties: { Hits: 1284, Misses: 79 },
  },
  {
    level: "trace",
    source: "server",
    category: "Microsoft.Extensions.Diagnostics.HealthChecks",
    message: "Health check 'sql' completed after 3.1ms with status Healthy",
  },
  {
    level: "debug",
    source: "browser",
    category: "qiklog.browser",
    message: "route change: /orders -> /checkout",
    properties: { page: "/checkout" },
  },
  {
    level: "info",
    source: "server",
    category: "Shop.Api.Jobs.PriceSync",
    message: "Price sync finished: 412 products updated",
    properties: { Updated: 412, ElapsedMs: 1873 },
  },
];

const STATUS_TEXT: Record<number, string> = { 200: "OK", 201: "Created", 404: "Not Found", 500: "Internal Server Error" };

function buildRequest(rng: Rng, kind: RequestKind, exceptionIndex?: number): Timed[] {
  const ctx: Ctx = {
    orderId: int(rng, 4100, 5990),
    userId: int(rng, 1001, 1980),
    term: pick(rng, ["desk", "lamp", "monitor", "chair", "keyboard"]),
    count: int(rng, 1, 6),
    total: (int(rng, 1800, 42000) / 100).toFixed(2),
    sku: pick(rng, ["DSK-OAK-140", "LMP-ARC-01", "MON-27-4K", "CHR-ERG-BLK"]),
  };
  const endpoint = kind === "error" && exceptionIndex === 0 ? (ENDPOINTS[2] ?? ENDPOINTS[0]) : pick(rng, ENDPOINTS);
  const method = endpoint.method;
  const path = endpoint.path(ctx);
  const correlationId = hex(rng, 8);
  const traceId = hex(rng, 16);
  const lines: Timed[] = [];
  const add = (offset: number, draft: LineDraft) => lines.push({ ...draft, offset, correlationId });

  add(0, {
    level: "debug",
    source: "browser",
    category: "qiklog.browser",
    message: `fetch ${method} ${path}`,
    http: { method, path },
    properties: { page: endpoint.page, "x-correlation-id": correlationId },
  });

  const serverStart = int(rng, 6, 24);
  add(serverStart, {
    level: "info",
    source: "server",
    category: "Microsoft.AspNetCore.Hosting.Diagnostics",
    message: `Request starting HTTP/2 ${method} ${path}`,
    http: { method, path },
    properties: { TraceId: traceId, Protocol: "HTTP/2", Host: "api.shop.example" },
  });

  let t = serverStart + int(rng, 1, 4);
  add(t, {
    level: "debug",
    source: "server",
    category: "Microsoft.AspNetCore.Routing.EndpointMiddleware",
    message: `Executing endpoint '${endpoint.action}'`,
  });

  const queries = endpoint.queries(ctx);
  queries.forEach((query, index) => {
    const slow = kind === "slow" && index === 0;
    const duration = slow ? int(rng, 520, 1400) : int(rng, 2, 38);
    t += int(rng, 1, 6) + duration;
    add(t, {
      level: "info",
      source: "sql",
      category: "Microsoft.EntityFrameworkCore.Database.Command",
      message: `Executed DbCommand (${duration}ms)`,
      durationMs: duration,
      payload: { kind: "sql", sql: query.sql, rows: query.rows },
      properties: { CommandType: "Text", CommandTimeout: 30, Rows: query.rows, ElapsedMs: duration },
    });
    if (slow) {
      t += 1;
      add(t, {
        level: "warn",
        source: "server",
        category: "Shop.Api.Diagnostics.SlowQueryInterceptor",
        message: `Slow query: ${duration}ms is over the 500ms threshold`,
        properties: { ElapsedMs: duration, ThresholdMs: 500 },
      });
    }
  });

  let status = method === "POST" ? 201 : 200;
  if (kind === "error") {
    status = 500;
    t += int(rng, 4, 40);
    const exception = EXCEPTIONS[exceptionIndex ?? int(rng, 0, EXCEPTIONS.length - 1)] ?? EXCEPTIONS[0];
    add(t, {
      level: "error",
      source: "server",
      category: "Microsoft.AspNetCore.Diagnostics.ExceptionHandlerMiddleware",
      message: "An unhandled exception has occurred while executing the request.",
      payload: exception,
      properties: { TraceId: traceId, ExceptionType: exception.kind === "stack" ? exception.type : "" },
    });
  } else if (kind === "notfound") {
    status = 404;
    t += int(rng, 1, 4);
    add(t, {
      level: "warn",
      source: "server",
      category: endpoint.action.split(" ")[0] ?? "Shop.Api",
      message: endpoint.missing(ctx),
    });
  } else {
    const result = endpoint.result(ctx);
    t += int(rng, 1, 5);
    add(t, {
      level: "info",
      source: "server",
      category: endpoint.action.split(" ")[0] ?? "Shop.Api",
      message: result.message,
      properties: result.properties,
      payload: { kind: "json", value: result.json },
    });
  }

  t += int(rng, 1, 6);
  const serverMs = t - serverStart;
  add(t, {
    level: status >= 500 ? "error" : "info",
    source: "server",
    category: "Microsoft.AspNetCore.Hosting.Diagnostics",
    message: `Request finished HTTP/2 ${method} ${path} - ${status} ${serverMs}ms`,
    durationMs: serverMs,
    http: { status, durationMs: serverMs },
    properties: { StatusCode: status, ElapsedMs: serverMs, TraceId: traceId },
  });

  t += int(rng, 5, 22);
  const browserLine: LineDraft = {
    level: status >= 500 ? "error" : status >= 400 ? "warn" : "info",
    source: "browser",
    category: "qiklog.browser",
    message: `${status} ${STATUS_TEXT[status] ?? ""} in ${t}ms`,
    durationMs: t,
    http: { status, durationMs: t },
    properties: { page: endpoint.page, "x-correlation-id": correlationId },
  };
  if (status >= 500) {
    browserLine.payload = {
      kind: "json",
      value: {
        type: "https://tools.ietf.org/html/rfc9110#section-15.6.1",
        title: "An error occurred while processing your request.",
        status,
        traceId,
      },
    };
  }
  add(t, browserLine);
  return lines;
}

function normalKind(rng: Rng): RequestKind {
  const roll = rng();
  if (roll < 0.04) return "error";
  if (roll < 0.1) return "notfound";
  if (roll < 0.18) return "slow";
  return "ok";
}

/** One healthy request with a fixed clock, used for the trace story on the landing page. */
export function sampleRequest(baseTs: number): LogLine[] {
  const rng = mulberry32(20);
  let drafts = buildRequest(rng, "ok");
  for (let i = 0; i < 20 && drafts.filter((line) => line.source === "sql").length < 2; i += 1) {
    drafts = buildRequest(rng, "ok");
  }
  return drafts.map(({ offset, ...draft }, index) => ({ ...draft, id: `sample-${index}`, ts: baseTs + offset }));
}

export const TEST_LINE: LineDraft = {
  level: "info",
  source: "server",
  category: "http",
  message: "hello from my server",
  properties: { "content-type": "text/plain", "user-agent": "curl/8.7.1", bytes: 20 },
};

let liveSources = 0;

export function createDemoSource(options: { scenario: Scenario; seed: number }): DemoSource {
  const { scenario, seed } = options;
  const rng = mulberry32(seed);
  const listeners = new Set<(batch: LogLine[]) => void>();
  const queue: { due: number; draft: LineDraft }[] = [];
  liveSources += 1;
  const prefix = `l${liveSources}`;
  let sequence = 0;
  let timer: ReturnType<typeof setInterval> | undefined;
  let startedAt = 0;
  let nextAt = 0;

  const inBurst = (now: number) => scenario === "error-burst" && (now - startedAt) % 15_000 < 10_000;

  const emit = (batch: LogLine[]) => {
    if (batch.length === 0) return;
    for (const listener of listeners) listener(batch);
  };

  const schedule = (at: number) => {
    const burst = inBurst(at);
    if (!burst && rng() < 0.14) {
      queue.push({ due: at, draft: pick(rng, AMBIENT) });
      return;
    }
    const kind: RequestKind = burst && rng() < 0.72 ? "error" : normalKind(rng);
    const drafts = buildRequest(rng, kind, burst && kind === "error" ? 0 : undefined);
    for (const { offset, ...draft } of drafts) queue.push({ due: at + offset, draft });
  };

  const tick = () => {
    const now = Date.now();
    if (scenario !== "empty") {
      while (nextAt <= now) {
        schedule(nextAt);
        nextAt += inBurst(nextAt) ? int(rng, 160, 460) : int(rng, 500, 1700);
      }
    }
    const due = queue.filter((entry) => entry.due <= now).sort((a, b) => a.due - b.due);
    if (due.length === 0) return;
    for (const entry of due) queue.splice(queue.indexOf(entry), 1);
    emit(due.map((entry) => ({ ...entry.draft, id: `${prefix}-${(sequence += 1)}`, ts: entry.due })));
  };

  return {
    subscribe(listener) {
      listeners.add(listener);
      return () => listeners.delete(listener);
    },
    pause() {
      if (timer) clearInterval(timer);
      timer = undefined;
    },
    resume() {
      if (timer) return;
      const now = Date.now();
      if (startedAt === 0) startedAt = now;
      nextAt = Math.max(nextAt, now + 250);
      timer = setInterval(tick, 80);
    },
    history() {
      if (scenario === "empty") return [];
      const now = Date.now();
      const lines: LogLine[] = [];
      const count = 14;
      let at = now - 72_000;
      for (let i = 0; i < count; i += 1) {
        at += int(rng, 2200, 6400);
        const failing = scenario === "error-burst" && i >= count - 3;
        const drafts =
          rng() < 0.12 && !failing
            ? [{ ...pick(rng, AMBIENT), offset: 0 }]
            : buildRequest(rng, failing ? "error" : normalKind(rng), failing ? 0 : undefined);
        for (const { offset, ...draft } of drafts) {
          lines.push({ ...draft, id: `h${seed.toString(36)}-${lines.length}`, ts: Math.min(at + offset, now - 5000) });
        }
      }
      return lines.sort((a, b) => a.ts - b.ts);
    },
    send(draft) {
      emit([{ ...draft, id: `${prefix}-t${(sequence += 1)}`, ts: Date.now() }]);
    },
  };
}
