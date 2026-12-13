# Human gates

Where a person must look before the work moves on. The AI proposes. Jamey decides.

1. **Scope.** Any change to SPEC.md, the non-goals or the slice order needs Jamey's yes. So does taking anything out of the parking lot.
2. **Each slice.** Jamey reads the slice's spec before code starts, and the diff before it merges. The AI never merges.
3. **Tenant isolation.** Any change to who can read a line gets its own PR, the reviewer agent, and Jamey's own read.
4. **Money.** Stripe live mode, prices, plan limits and refunds are Jamey's. So is anything that adds more than $20 a month.
5. **Customer data.** The first production run of any job that deletes lines, and any change to retention, needs a yes with the row counts shown first.
6. **Production.** DNS, cloud resource deletion, deploy changes and database copies need a yes each time.
7. **Dependencies and packages.** New packages need a one-line reason. Publishing to NuGet or npm needs a yes for each version.
8. **Secrets.** The AI never reads .env files and never prints keys. Jamey sets values, and the AI refers to them by name.
9. **Public words.** Jamey checks every sentence on qiklog.com is true before traffic is sent to it. He sends every email and writes every public post.
