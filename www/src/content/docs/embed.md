---
title: Embed a log
description: Show a log link, live, on your own page with one HTML tag.
order: 12
---

Put a live log on any page you control: a status page, an internal tool, a demo.

```html
<script type="module" src="https://www.qiklog.com/embed/v0/qiklog-embed.esm.js"></script>

<qiklog-tail link="https://qiklog.com/l/k7mq2x9d4fab" label="deploy"></qiklog-tail>
```

Use your own [log link](/docs/log-links/) in place of the example. The lines already in it show first, then new ones appear as they land.

## Before you publish a page

The link is in your page's source, so **everyone who can open the page has it**. They can read every line, and they can send lines too.

- Do not embed a link that receives secrets or customer data.
- A log link lasts 24 hours and holds 500 lines. After that the component says the link has expired.

## Options

| Attribute | What it does | Default |
|-----------|--------------|---------|
| `link` | The log link, or just its id | required |
| `label` | The name in the header | `log` |
| `theme` | `dark`, `light`, or `auto` to follow the visitor's system | `dark` |
| `max-lines` | Lines to keep on screen, up to 500 | `500` |
| `group-requests` | Fold lines that share a correlation ID into one card per request, as the [live tail](/docs/tracing/) does. Set to `false` for plain lines | `true` |
| `api-url` | Where to read from, only needed when the API is not at the link's address | `https://api.qiklog.com` for qiklog.com links, otherwise the link's own address |

## Styling

The component is 20rem tall and as wide as its container. Change it like any element:

```css
qiklog-tail {
  height: 30rem;
  --qiklog-background: #101418;
  --qiklog-font-size: 0.8rem;
}
```

Properties: `--qiklog-background`, `--qiklog-color`, `--qiklog-muted`, `--qiklog-border`, `--qiklog-radius`, `--qiklog-font`, `--qiklog-font-size`, one color per level: `--qiklog-debug`, `--qiklog-info`, `--qiklog-warning`, `--qiklog-error`, and for request cards: `--qiklog-card`, `--qiklog-card-failed`, `--qiklog-card-failed-border`, `--qiklog-detail`, `--qiklog-lane-browser`, `--qiklog-lane-server`, `--qiklog-lane-sql`.

## Events

| Event | `event.detail` |
|-------|----------------|
| `qiklogLine` | `{ level, message, timestamp }` for each line that arrives while the page is open |
| `qiklogStatus` | `connecting`, `live`, `polling`, `offline`, `expired`, `missing` or `invalid` |

```javascript
document.querySelector("qiklog-tail").addEventListener("qiklogLine", (event) => {
  if (event.detail.level === "error") document.title = "Something broke";
});
```

## React, Vue and Angular

The tag works in all three today: load the script in your page, then use `<qiklog-tail>` in a template. Vue and Angular need to be told it is a custom element (`compilerOptions.isCustomElement` in Vue, `CUSTOM_ELEMENTS_SCHEMA` in Angular). In React 18 and older, listen for events with `addEventListener` on a ref.

Typed components for each framework are written but not on npm yet.

## Content Security Policy

If your site sends a CSP header, allow the script and the API:

```text
script-src https://www.qiklog.com;
connect-src https://api.qiklog.com wss://api.qiklog.com;
```

No `style-src` change is needed. If yours blocks inline styles, the browser console mentions one blocked style and the component still looks right.

## Next steps

- [Log links](/docs/log-links/): make one and send lines to it
- [Live tail](/docs/live-tail/): the full page view
