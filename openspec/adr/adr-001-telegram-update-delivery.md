# ADR-001: Telegram update delivery via long polling

## Status

Accepted

## Context

Telegram offers two mutually-exclusive ways to receive updates: **long polling** (`getUpdates` in a loop, no public endpoint needed) and **webhook** (Telegram POSTs to a public HTTPS URL).

- Webhook — rejected. Its advantage is horizontal scale, which is a non-goal; it requires a publicly reachable, TLS-terminated endpoint, adding hosting cost for no benefit here.

## Decision

We will receive updates via long polling. It runs anywhere including a laptop, suits a single-instance project, and its `offset` mechanism gives update deduplication for free. The two mechanisms are mutually exclusive, so this is reversible by clearing the webhook and switching.

## Consequences

**Positive:**
- No public endpoint or TLS required.
- `offset`-based confirmation satisfies "do not reprocess handled updates" directly.

**Negative:**
- Single running instance only; a second would double-process. Multi-instance would require moving offset state into shared storage.
