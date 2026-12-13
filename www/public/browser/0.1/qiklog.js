/*!
 * QikLog for the browser. Adds an x-correlation-id header (a ULID) to the page's own
 * requests and logs each one to a log link, so browser, server and database lines can be
 * read together. Docs: https://qiklog.com/docs/tracing/
 */
(function (root) {
  "use strict";

  const HEADER = "x-correlation-id";
  const ALPHABET = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";
  const VALID_ID = /^[A-Za-z0-9._-]{1,64}$/;
  const MAX_LINE = 2048;

  let running = null;

  /** 48 bits of time, then 80 random bits, as 26 sortable characters. */
  function ulid(now = Date.now()) {
    let time = "";
    for (let i = 0; i < 10; i++) {
      time = ALPHABET[now % 32] + time;
      now = Math.floor(now / 32);
    }
    // 256 is a multiple of 32, so the low five bits of each byte are evenly spread.
    let random = "";
    for (const byte of root.crypto.getRandomValues(new Uint8Array(16))) random += ALPHABET[byte & 31];
    return time + random;
  }

  /**
   * @param {{ link?: string, origins?: string[] }} [options]
   *   link: the log link to send lines to. Leave it out to only add the header.
   *   origins: other origins that should get the header, e.g. "https://api.example.com".
   * @returns {() => void} puts fetch and XMLHttpRequest back.
   */
  function start({ link, origins = [] } = {}) {
    if (running) running.stop();

    const pageFetch = root.fetch;
    const { open, send, setRequestHeader } = root.XMLHttpRequest.prototype;
    const linkUrl = link ? new URL(link) : null;
    if (linkUrl) linkUrl.search = linkUrl.hash = "";
    const traced = new Set([root.location.origin, ...origins.map((origin) => new URL(origin).origin)]);
    let sending = linkUrl !== null;

    /** The parsed address when the request should be traced, otherwise null. */
    function target(address) {
      const url = new URL(address, root.document.baseURI);
      if (!traced.has(url.origin)) return null;
      const toLink = linkUrl && url.origin === linkUrl.origin && url.pathname.startsWith(linkUrl.pathname);
      return toLink ? null : url;
    }

    function write(level, message, correlationId) {
      if (!sending) return;
      const url = new URL(linkUrl);
      url.searchParams.set("level", level);
      if (VALID_ID.test(correlationId ?? "")) url.searchParams.set("correlation", correlationId);
      // Plain text and no custom header: the browser sends this without a preflight.
      pageFetch
        .call(root, url.href, {
          method: "POST",
          headers: { "Content-Type": "text/plain" },
          body: String(message).replace(/\s*\n\s*/g, " ").slice(0, MAX_LINE),
          credentials: "omit",
          referrerPolicy: "no-referrer",
          keepalive: true,
        })
        .then((response) => {
          if (![402, 404, 410].includes(response.status)) return;
          if (sending) root.console.warn("QikLog: this log link is full or gone, so logging has stopped.");
          sending = false;
        })
        .catch(() => {});
    }

    function finished(request, status, outcome) {
      const took = Math.round(root.performance.now() - request.startedAt);
      const level = outcome === "failed" || status >= 500 ? "error" : status >= 400 ? "warn" : "info";
      write(level, `${request.method} ${request.path} ${outcome ?? status} ${took}ms`, request.id);
    }

    function begin(method, url, existingId) {
      // The path only. Query strings often hold tokens, and anyone with the link can read it.
      const path = traced.size > 1 && url.origin !== root.location.origin ? url.origin + url.pathname : url.pathname;
      return { method: method.toUpperCase(), path, id: existingId || ulid(), startedAt: root.performance.now() };
    }

    function tracedFetch(input, init) {
      let request = null;
      let args = [input, init];
      try {
        const isRequest = input instanceof root.Request;
        const url = target(isRequest ? input.url : input);
        if (url) {
          // Same rule fetch uses: headers in init replace the ones on the Request.
          const copy = isRequest && !init?.headers;
          // Copying a Request, not passing new init, keeps its referrer and policy.
          const outgoing = copy ? new root.Request(input) : input;
          const headers = copy ? outgoing.headers : new root.Headers(init?.headers);
          const traceable = begin(init?.method ?? (isRequest ? input.method : "GET"), url, headers.get(HEADER));
          headers.set(HEADER, traceable.id);
          args = copy ? [outgoing, init] : [input, { ...init, headers }];
          request = traceable;
        }
      } catch {
        // Not something we understand. Let the real fetch decide, with what the page passed.
      }

      const result = pageFetch.apply(root, args);
      if (!request) return result;
      // Hand back this promise, not result, so a failure the page never handles is still
      // reported to the page as an unhandled rejection.
      return result.then(
        (response) => {
          finished(request, response.status);
          return response;
        },
        (error) => {
          finished(request, 0, error?.name === "AbortError" ? "aborted" : "failed");
          throw error;
        },
      );
    }

    const calls = new WeakMap();

    function tracedOpen(method, address) {
      calls.delete(this);
      const result = open.apply(this, arguments);
      try {
        const url = target(address);
        if (url) calls.set(this, { method: String(method), url, existingId: null });
      } catch {
        // open() accepted an address we could not parse. Leave the call alone.
      }
      return result;
    }

    function tracedSetRequestHeader(name, value) {
      const result = setRequestHeader.apply(this, arguments);
      const call = calls.get(this);
      if (call && String(name).toLowerCase() === HEADER) call.existingId = String(value);
      return result;
    }

    function tracedSend() {
      const call = calls.get(this);
      if (!call) return send.apply(this, arguments);

      calls.delete(this);
      const request = begin(call.method, call.url, call.existingId);
      if (!call.existingId) setRequestHeader.call(this, HEADER, request.id);
      let outcome;
      const note = (event) => (outcome = event.type === "abort" ? "aborted" : "failed");
      const done = () => {
        for (const type of ["abort", "error", "timeout"]) this.removeEventListener(type, note);
        finished(request, this.status, outcome);
      };
      for (const type of ["abort", "error", "timeout"]) this.addEventListener(type, note);
      this.addEventListener("loadend", done, { once: true });
      return send.apply(this, arguments);
    }

    root.fetch = tracedFetch;
    Object.assign(root.XMLHttpRequest.prototype, {
      open: tracedOpen,
      send: tracedSend,
      setRequestHeader: tracedSetRequestHeader,
    });

    function stop() {
      sending = false;
      // Another script may have wrapped these after us. Only undo our own layer.
      if (root.fetch === tracedFetch) root.fetch = pageFetch;
      const xhr = root.XMLHttpRequest.prototype;
      if (xhr.open === tracedOpen) xhr.open = open;
      if (xhr.send === tracedSend) xhr.send = send;
      if (xhr.setRequestHeader === tracedSetRequestHeader) xhr.setRequestHeader = setRequestHeader;
      if (running?.stop === stop) running = null;
    }

    running = { stop, write };
    return stop;
  }

  /** Sends your own line. Pass a correlationId to file it under one request. */
  function log(message, { level = "info", correlationId } = {}) {
    running?.write(level, message, correlationId);
  }

  root.qiklog = { start, log, ulid };

  // <script src=".../qiklog.js" data-qiklog="https://qiklog.com/l/..." data-origins="https://api.example.com">
  const tag = root.document.currentScript;
  if (tag && tag.dataset.qiklog !== undefined) {
    start({
      link: tag.dataset.qiklog.trim() || undefined,
      origins: (tag.dataset.origins ?? "").split(/[\s,]+/).filter(Boolean),
    });
  }
})(globalThis);
