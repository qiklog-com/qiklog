# QikLog embed

`<qiklog-tail>` shows a log link, live, on any page. How to use it: `www/src/content/docs/embed.md`.
Why it works the way it does: `docs/specs/embed-component.md`.

| Folder | Package | What it is |
| --- | --- | --- |
| `core` | `@qiklog/embed` | The component, written in Stencil |
| `react` | `@qiklog/embed-react` | Generated wrapper |
| `vue` | `@qiklog/embed-vue` | Generated wrapper |
| `angular` | `@qiklog/embed-angular` | Generated wrapper (Angular 22 and later) |

Nothing is on npm yet. The packages are `private` so they cannot be published by accident.

```bash
npm ci
npm test        # stream and link parsing
npm run build   # the component, then every wrapper
```

After a change to `core/src`, run `make embed` and commit `www/public/embed/`. That is the copy
qiklog.com serves, and CI checks it against the source.
