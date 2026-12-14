# Feature Specification: Paid watch passes (x402)

**Feature Branch**: `001-x402-paid-watch`

**Created**: 2026-12-14

**Status**: Draft (spec only; needs Jamey's yes to leave the parking lot)

**Input**: User description: "Make QikLog x402-enabled: a client (often an AI agent) asks for a token, pays via x402 (HTTP 402 + stablecoin micropayment), and gets a subscribed window into a server's live log feed. Keep free links for humans, and make sure paying never lets anyone read logs the server owner didn't approve."

**Depends on**: slice 2, "keep this link" (an owned link). Scenarios: `features/paid-watch.feature`.
**Resolves**: the open question in docs/roadmap/README.md. "No API key when a valid payment is
presented" left the data owner undefined. Here the owner is always the workspace that kept the
link. Paying buys a read grant, never ownership, a tenant, or a key.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - An agent buys a window into a feed the owner put up for sale (Priority: P1)

An AI agent is debugging or watching someone's service. It finds a QikLog link, asks for a pass,
is told the price, pays a few cents over plain HTTP with no account, and starts reading that one
feed's live lines until the window ends.

**Why this priority**: This is the whole idea. Without it nothing else matters.

**Independent Test**: With selling on for one kept link and a test payment facilitator, an agent
client asks, pays, receives a pass, and reads new lines in plain text and live.

**Acceptance Scenarios**:

1. **Given** a kept link for sale at $0.05 for 1 hour, **When** a buyer asks for a pass with no payment, **Then** they get 402 with payment requirements naming the price, network, asset and the owner's receiving wallet.
2. **Given** the same link, **When** the buyer pays the requirements they were given, **Then** they get a pass that expires in 1 hour and a record of the settlement.
3. **Given** a buyer holding a pass, **When** the server sends a line, **Then** the buyer sees it in the plain text read, the JSON read and the live connection.
4. **Given** a payment already used to get a pass, **When** it is sent again, **Then** the buyer gets 402 and no second pass.
5. **Given** the payment cannot be settled, **When** the buyer pays, **Then** they get 402 and no pass exists.

---

### User Story 2 - The owner decides what is sold and to whom (Priority: P1)

The owner of a kept link turns selling on for that link only, sets a price per window, a receiving
wallet, and what a buyer may see (all lines, or warnings and errors only). They are warned plainly
that buyers will see everything the link receives in that view.

**Why this priority**: Consent is the safety line. Paying must never open a feed the owner did not open.

**Independent Test**: Turn selling on and off for a link and check what a buyer can ask for and see.

**Acceptance Scenarios**:

1. **Given** a kept link with selling off, **When** a buyer asks for a pass, **Then** they get 404, so the link's existence is not revealed.
2. **Given** a link sold with the view "warnings and errors", **When** the server sends an info line and an error line, **Then** the buyer receives only the error line, on every read path.
3. **Given** the owner turns selling off, **When** a buyer asks for a new pass, **Then** they get 404, and existing passes run to their end unless revoked.

---

### User Story 3 - The owner sees sales and can cut anyone off (Priority: P2)

The owner sees each pass: when it was bought, for how much, by which wallet, and how many lines it
read. They can revoke one pass or all of them, and live viewers are cut off within seconds.

**Why this priority**: Needed before real money, not for the first test-network demo.

**Independent Test**: Buy a pass, watch live, revoke it from Manage, and check the viewer is disconnected.

**Acceptance Scenarios**:

1. **Given** a buyer is watching live with a pass, **When** the owner revokes it, **Then** the live connection closes within 5 seconds and reads with that pass get 401.
2. **Given** a pass whose window has ended, **When** the buyer reads, **Then** they get 401.

---

### User Story 4 - Free links stay free for humans (Priority: P1)

A person with a 24-hour public log link reads it with no wallet and no payment, exactly as today.

**Why this priority**: Principle I of the constitution. Must not regress.

**Independent Test**: Existing log link tests pass unchanged with the feature flag on.

**Acceptance Scenarios**:

1. **Given** a 24-hour public log link, **When** anyone reads it with no payment, **Then** they see its lines.

---

### Edge Cases

- A pass is used on another link, or on the tenant API: 401.
- The link is deleted, or its URL is replaced because it leaked: every pass for it ends at once.
- Settlement succeeds but the server crashes before returning the pass: the payment can be
  presented again once and returns the same pass, not 402 and not a second pass.
- The owner changes the price while a buyer holds old requirements: the old requirements are
  refused and the buyer gets fresh ones.
- A buyer asks for many passes quickly: rate limited per link and per paying wallet.
- A pass asks for history: it gets at most the backfill the owner allows (default: last 100 lines).
- The feature flag is off: the pass path returns 404 and nothing else changes.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: Selling MUST be off by default and turned on per kept link by its owner only.
- **FR-002**: Anonymous 24-hour links MUST NOT be sellable, since they have no owner to consent or be paid.
- **FR-003**: A request for a pass without payment on a link for sale MUST get an x402 v2 payment-required response naming price, network, asset and receiving wallet. A link not for sale MUST get 404.
- **FR-004**: The system MUST verify and settle a payment against the exact requirements it issued, accept each payment once, and issue a pass only after settlement succeeds.
- **FR-005**: A pass MUST grant read only, on one link, in the owner's chosen view, until its window ends. It MUST NOT work as an API key or on any other link or path.
- **FR-006**: A pass MUST be a random secret of at least 128 bits, shown once, stored hashed, and never logged.
- **FR-007**: A pass MUST end when its window ends, the owner revokes it, or the link is deleted or its URL replaced. Live viewers holding it MUST be disconnected within 5 seconds.
- **FR-008**: The owner MUST be able to set price per window, window length, receiving wallet and view, and see and revoke every pass.
- **FR-009**: The owner MUST see a plain warning before selling that buyers will see everything the link receives in the chosen view.
- **FR-010**: Lines read through passes MUST NOT count against the owner's monthly cap. Lines sent still do.
- **FR-011**: Pass requests MUST be rate limited per link and per paying wallet, with limits in settings.
- **FR-012**: The whole feature MUST sit behind a config flag, off by default, on a test network until Jamey approves real money.
- **FR-013**: Payment protocol handling MUST come from the qiklog-com/x402-dotnet package. QikLog supplies only price lookup, the pass store and the link-to-owner mapping.
- **FR-014**: Who receives the money: [NEEDS CLARIFICATION: Proposed: the owner's own wallet, QikLog never holds funds and earns through the owner's Pro plan (selling is Pro only). Alternative: QikLog collects and takes a cut, which likely brings money-transmitter and tax rules and needs a lawyer first.]
- **FR-015**: What a pass is priced by: [NEEDS CLARIFICATION: Proposed: time windows (15 minutes, 1 hour, 24 hours) with a line cap per window as a safety. Alternative: per line read, using the x402 `upto` scheme, fairer for quiet feeds but harder for agents to budget.]
- **FR-016**: Where this sits in the slice order: [NEEDS CLARIFICATION: Proposed: after slice 4, as a small bet on the coding-agent audience in docs/MARKETING_PLAN.md. It cannot start before slice 2 and does not help the first dollar.]

### Key Entities

- **Sale settings**: per kept link. On or off, price, window length, receiving wallet, view, backfill, optional buyer allowlist.
- **Watch pass**: one link, the paying wallet, amount, settlement reference, view, start, end, revoked flag, lines read. The secret is stored only as a hash.
- **Settlement record**: the facilitator's response for one payment, kept so a payment is used once and the owner has a record.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: An agent with a funded test wallet goes from first request to reading live lines in under 10 seconds, with no account and no human step.
- **SC-002**: Isolation tests show zero cases where a pass reads a line from another link, another workspace, or outside the owner's view.
- **SC-003**: A revoked or expired pass stops receiving lines within 5 seconds in 100% of test runs.
- **SC-004**: All existing log link, API key and tenant tests pass unchanged with the flag on and off.
- **SC-005**: A replayed payment never produces a second pass.

## Assumptions

- Network and asset: USDC on Base, which most x402 facilitators and agent wallets support today. Base Sepolia for tests.
- Facilitator: a hosted x402 facilitator at first (for example Coinbase's). Running our own is decided in x402-dotnet.
- Buyer allowlist (limit sales to listed wallets): optional, P2.
- No refunds, auto-renewing subscriptions or MCP server in this feature. The backlog's MCP item can use passes later.
- Redaction: the warning is enough for v1. A scrub step (the parked PiiScrub idea) is a separate decision.
- Moving x402 out of the parking lot in tasks/BACKLOG.md needs Jamey's yes (docs/process/HUMAN-GATES.md, gate 1).
