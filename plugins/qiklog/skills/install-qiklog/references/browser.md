# Browser

One script tag. It adds an `x-correlation-id` header to the page's own `fetch` and
`XMLHttpRequest` calls, and sends one line per request to the link: method, path, status and
time. It never sends query strings, headers or bodies.

Check that the script is there before you add it. This should print `200`:

```bash
curl -sL -o /dev/null -w "%{http_code}\n" https://qiklog.com/browser/0.1/qiklog.js
```

## 1. Add the tag

It goes before the app's other scripts, so it sees their first requests. The link ends up in
the page's source, so add it in development only.

**Razor Pages, MVC, or a Blazor Web App** (`_Layout.cshtml` or `App.razor`):

In `_Layout.cshtml`, with these two lines at the top of the file:

```cshtml
@inject Microsoft.Extensions.Configuration.IConfiguration Configuration
@inject Microsoft.Extensions.Hosting.IHostEnvironment Env
```

```cshtml
@if (Env.IsDevelopment() && Configuration["QikLog:Link"] is { Length: > 0 } qikLogLink)
{
    <script src="https://qiklog.com/browser/0.1/qiklog.js" data-qiklog="@qikLogLink"></script>
}
```

`App.razor` takes the same two `@inject` lines and the same block. It needs
`@using Microsoft.Extensions.Hosting` for `IsDevelopment()`. In Blazor Server, clicks travel
over a WebSocket and not `fetch`, so only the page's own JavaScript requests are traced.

**A single-page app with its own build** (Vite, Angular, Next.js): load the script the same
way, only in development, with the link from the tool's local environment file. For Vite, in
`index.html`, with `VITE_QIKLOG_LINK` in `.env.development.local`:

```html
<script>
  if ("%VITE_QIKLOG_LINK%".startsWith("https://")) {
    document.write('<script src="https://qiklog.com/browser/0.1/qiklog.js" data-qiklog="%VITE_QIKLOG_LINK%"><\/script>');
  }
</script>
```

Check that git ignores that file.

**A static page**: add the tag by hand while debugging, and take it out before you commit.

```html
<script src="https://qiklog.com/browser/0.1/qiklog.js"
        data-qiklog="https://qiklog.com/l/k7mq2x9d4fab"></script>
```

To add the header and log nothing, leave `data-qiklog` empty.

## 2. If the API is on another origin

A different port counts as another origin. Name it on the tag, or its calls are left alone:

```html
data-origins="https://localhost:7001"
```

The API must then allow the header, or the browser blocks the calls. Add it to the CORS
policy the app has, and keep the headers that are already there:

```csharp
policy.WithHeaders("content-type", "x-correlation-id");
```

A policy with `AllowAnyHeader()` needs no change. Change the API before the page. Never list
an origin the person does not control.

## 3. If the site has a Content Security Policy

Add `https://qiklog.com` to `script-src` and `connect-src`. A policy that uses nonces needs
the nonce on the tag.

## Add a line by hand

```javascript
globalThis.qiklog?.log("cart was empty", { level: "warn" });
```

The `?.` keeps the page working when the script is not loaded.

## Check only this part

Open a page that calls the API. The request should carry `x-correlation-id` in the browser's
network panel, and the link should show a line such as `GET /api/cart 200 43ms`.
