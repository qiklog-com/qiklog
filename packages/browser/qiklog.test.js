const test = require("node:test");
const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const vm = require("node:vm");

const source = fs.readFileSync(path.join(__dirname, "qiklog.js"), "utf8");
const LINK = "https://qiklog.com/l/k7mq2x9d4fab";
const ULID = /^[0-7][0-9A-HJKMNP-TV-Z]{25}$/;

/** A page at https://shop.test with a recording fetch and XMLHttpRequest. */
function page({ dataset, respond = () => new Response("ok") } = {}) {
  const calls = [];
  const lines = [];

  class FakeXhr extends EventTarget {
    open(method, url) {
      Object.assign(this, { method, url, headers: {}, status: 0 });
    }
    setRequestHeader(name, value) {
      const key = name.toLowerCase();
      this.headers[key] = key in this.headers ? `${this.headers[key]}, ${value}` : value;
    }
    send(body) {
      calls.push({ url: this.url, method: this.method, headers: new Headers(this.headers), body });
    }
    finish(status, type = "load") {
      this.status = status;
      this.dispatchEvent(new Event(type));
      this.dispatchEvent(new Event("loadend"));
    }
  }

  // Node's Request needs absolute addresses. A browser resolves them against the page.
  class PageRequest extends Request {
    constructor(input, init) {
      super(typeof input === "string" ? new URL(input, "https://shop.test/") : input, init);
    }
  }

  const window = {
    fetch(input, init) {
      const request = new PageRequest(input, init);
      if (request.url.startsWith(LINK)) {
        lines.push({ url: new URL(request.url), headers: request.headers, text: init.body, init });
        return Promise.resolve(window.linkAnswer ?? new Response("{}", { status: 202 }));
      }
      calls.push({ url: request.url, method: request.method, headers: request.headers, request });
      return Promise.resolve().then(() => respond(request));
    },
    XMLHttpRequest: FakeXhr,
    Request: PageRequest, Headers, URL, crypto, performance,
    console: { warnings: [], warn(text) { this.warnings.push(text); } },
    location: { origin: "https://shop.test" },
    document: { baseURI: "https://shop.test/cart/", currentScript: dataset ? { dataset } : null },
  };
  const original = window.fetch;
  vm.runInContext(source, vm.createContext(window));
  const settle = () => new Promise((resolve) => setTimeout(resolve, 5));
  return { window, calls, lines, original, settle };
}

test("Given a traced page When fetch is called twice Then each request has its own ULID and one line", async () => {
  const { window, calls, lines, settle } = page({ dataset: { qiklog: LINK } });

  await window.fetch("/api/cart?token=secret#frag");
  await window.fetch("/api/cart");
  await settle();

  const ids = calls.map((call) => call.headers.get("x-correlation-id"));
  ids.forEach((id) => assert.match(id, ULID));
  assert.notEqual(ids[0], ids[1]);
  assert.equal(lines.length, 2);
  assert.match(lines[0].text, /^GET \/api\/cart 200 \d+ms$/);
  assert.equal(lines[0].url.searchParams.get("correlation"), ids[0]);
  assert.ok(!JSON.stringify([lines[0].text, lines[0].url.href]).includes("secret"));
});

test("Given a line to send When it goes to the link Then it needs no preflight and carries no credentials", async () => {
  const { window, lines, settle } = page({ dataset: { qiklog: LINK } });

  await window.fetch("/api/cart");
  await settle();

  assert.deepEqual([...lines[0].headers.keys()], ["content-type"]);
  assert.equal(lines[0].headers.get("content-type"), "text/plain");
  assert.equal(lines[0].init.credentials, "omit");
  assert.equal(lines[0].init.referrerPolicy, "no-referrer");
});

test("Given another origin When it is not listed Then the call is untouched, and when listed it is traced", async () => {
  const { window, calls, lines, settle } = page({
    dataset: { qiklog: LINK, origins: "https://api.shop.test, https://b.test" },
  });

  await window.fetch("https://payments.test/charge");
  await window.fetch("https://api.shop.test/orders?id=9");
  await settle();

  assert.equal(calls[0].headers.get("x-correlation-id"), null);
  assert.match(calls[1].headers.get("x-correlation-id"), ULID);
  assert.equal(lines.length, 1);
  assert.match(lines[0].text, /^GET https:\/\/api\.shop\.test\/orders 200 /);
});

test("Given the page's own headers, method and body When traced Then they are kept, for init and Request", async () => {
  const { window, calls } = page({ dataset: { qiklog: LINK } });
  const init = { method: "post", headers: { "x-app": "1" }, body: "hello" };

  await window.fetch("/a", init);
  await window.fetch(new window.Request("/b", { method: "PUT", headers: { "x-app": "2" }, body: "there" }));

  assert.deepEqual(init, { method: "post", headers: { "x-app": "1" }, body: "hello" });
  assert.equal(calls[0].method, "POST");
  assert.equal(calls[0].headers.get("x-app"), "1");
  assert.equal(await calls[0].request.text(), "hello");
  assert.equal(calls[1].method, "PUT");
  assert.equal(calls[1].headers.get("x-app"), "2");
  assert.equal(await calls[1].request.text(), "there");
  assert.match(calls[1].headers.get("x-correlation-id"), ULID);
});

test("Given a request that already has an ID When traced Then that ID is kept and logged", async () => {
  const { window, calls, lines, settle } = page({ dataset: { qiklog: LINK } });

  await window.fetch("/a", { headers: { "X-Correlation-Id": "order-42" } });
  const xhr = new window.XMLHttpRequest();
  xhr.open("GET", "/b");
  xhr.setRequestHeader("X-Correlation-ID", "order-43");
  xhr.send();
  xhr.finish(200);
  await settle();

  assert.deepEqual(calls.map((call) => call.headers.get("x-correlation-id")), ["order-42", "order-43"]);
  assert.deepEqual(lines.map((line) => line.url.searchParams.get("correlation")), ["order-42", "order-43"]);
});

test("Given failures When requests end Then the page sees the same error and the level matches", async () => {
  const failure = new TypeError("Failed to fetch");
  const answers = [() => new Response("", { status: 404 }), () => new Response("", { status: 503 }), () => { throw failure; }];
  const { window, lines, settle } = page({ dataset: { qiklog: LINK }, respond: () => answers.shift()() });

  await window.fetch("/missing");
  await window.fetch("/down");
  await assert.rejects(window.fetch("/offline"), (error) => error === failure);
  await settle();

  assert.deepEqual(lines.map((line) => line.url.searchParams.get("level")), ["warn", "error", "error"]);
  assert.match(lines[2].text, /^GET \/offline failed \d+ms$/);
});

test("Given XMLHttpRequest When it is used and reused Then each send has a fresh ID and one line", async () => {
  const { window, calls, lines, settle } = page({ dataset: { qiklog: LINK } });
  const xhr = new window.XMLHttpRequest();

  xhr.open("post", "/api/pay?card=1");
  xhr.send("body");
  xhr.finish(500);
  xhr.open("GET", "/api/slow");
  xhr.send();
  xhr.finish(0, "abort");
  await settle();

  const ids = calls.map((call) => call.headers.get("x-correlation-id"));
  ids.forEach((id) => assert.match(id, ULID));
  assert.notEqual(ids[0], ids[1]);
  assert.equal(calls[0].body, "body");
  assert.equal(lines.length, 2);
  assert.match(lines[0].text, /^POST \/api\/pay 500 /);
  assert.match(lines[1].text, /^GET \/api\/slow aborted /);
});

test("Given a full or expired link When a line is refused Then sending stops and the header stays", async () => {
  const { window, calls, lines, settle } = page({ dataset: { qiklog: LINK } });
  window.linkAnswer = { status: 410 };

  await window.fetch("/a");
  await settle();
  await window.fetch("/b");
  await settle();

  assert.equal(lines.length, 1);
  assert.equal(window.console.warnings.length, 1);
  assert.match(calls[1].headers.get("x-correlation-id"), ULID);
});

test("Given no link When the script loads Then it only adds the header", async () => {
  const { window, calls, lines, settle } = page({ dataset: { qiklog: "" } });

  await window.fetch("/a");
  window.qiklog.log("nobody hears this");
  await settle();

  assert.match(calls[0].headers.get("x-correlation-id"), ULID);
  assert.equal(lines.length, 0);
});

test("Given the script in a bundle When it loads Then nothing changes until start, and stop undoes it", async () => {
  const { window, calls, lines, original, settle } = page();
  assert.equal(window.fetch, original);

  const stop = window.qiklog.start({ link: LINK });
  window.qiklog.log("cart was empty\nreally", { level: "warn", correlationId: "order-42" });
  stop();
  await window.fetch("https://shop.test/a");
  await settle();

  assert.equal(window.fetch, original);
  assert.equal(calls[0].headers.get("x-correlation-id"), null);
  assert.equal(lines.length, 1);
  assert.equal(lines[0].text, "cart was empty really");
  assert.equal(lines[0].url.searchParams.get("level"), "warn");
  assert.equal(lines[0].url.searchParams.get("correlation"), "order-42");
});

test("Given two times When ULIDs are made Then they sort by time", () => {
  const { window } = page();
  assert.equal(window.qiklog.ulid(1469918176385).slice(0, 10), "01ARYZ6S41"); // from the ULID spec
  assert.ok(window.qiklog.ulid(1000) < window.qiklog.ulid(2000));
});

test("Given the copy qiklog.com serves When compared Then it matches this source", () => {
  const served = path.join(__dirname, "../../www/public/browser/0.1/qiklog.js");
  assert.equal(fs.readFileSync(served, "utf8"), source);
});
