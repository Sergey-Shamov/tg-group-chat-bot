# ADR-002: Deferral-based timing for when to process a chat

## Status

Accepted

## Context

The bot decides when to act on a chat's pending updates. Replying the instant a message arrives reads as robotic in a lively chat; waiting indefinitely for a lull makes any reply stale. The decision must defer a busy chat, act on a calm one, act at once when the bot is addressed, and never wait past a cap. Updates already live in a per-chat work queue that supports exclusive claims.

- **Compute a scheduled process-time eagerly on each append** — rejected. It writes timing state on every message and decides on a stale snapshot; the freshest full update set is only known at claim time.
- **A fixed-interval poll that processes whatever is calm** — rejected. A short interval hammers the store while idle; a long one adds latency when work is waiting; neither expresses "act at once when addressed."
- **A held database transaction per chat spanning the wait** — rejected. Waits reach tens of seconds and agent work will reach minutes; a transaction cannot be held that long.
- **An external scheduler or queue (Redis, a delay queue)** — rejected. New infrastructure for a single instance with trivial volume, against the project's single-instance direction (ADR-001).

## Decision

We will decide timing at claim time, per chat, as a claim-inspect-maybe-defer cycle, with the deferral expressed as an instant stored on the chat.

A worker claims a chat, reads its pending updates, and decides on that set: process now if the bot is addressed or the oldest pending update has waited past the cap; otherwise, if the chat is too active (average gap between recent messages below a minimum), stamp `process_not_before = now + delay` on the chat and release it, keeping the updates; otherwise process now. The claim skips any chat whose `process_not_before` is in the future. Ingesting updates for a chat clears its `process_not_before`, so fresh activity — including a direct mention during an active delay — makes the chat re-eligible at once. A wake-driven loop drains claimable work, then sleeps until new updates are ingested or the nearest delay expires.

This won because the decision always sees the current full update set, needs no held transaction and no external component, and makes "addressed" and "waited too long" natural overrides of a busy chat. The cap is anchored on the oldest pending update, which clearing the delay does not reset, so total wait is bounded regardless of re-decision churn.

## Consequences

**Positive:**
- The decision uses the freshest updates; no speculative timing state written per message.
- No held transactions and no external scheduler; the existing queue and one nullable column suffice.
- A direct mention preempts an active delay immediately.
- Idle cost is near zero (the loop blocks); loaded throughput is immediate (it drains).

**Negative:**
- Each arrival during a burst clears the delay and re-triggers a claim and decision; cheap at a single instance, bounded by the cap, but wasteful at scale until delay-clearing moves to an event handler.
- The loop and its wake signal are in-process, so a single instance only; multi-instance would need store-coordinated signalling.
- A claim held past its lease is bounded separately (see ADR-003), not by this decision.
