## Context

This is the project's first code: a .NET app that connects to a Telegram group and logs received text messages. The `telegram-integration` spec requires receiving updates without mandating a delivery mechanism. This design settles how updates are received and what the app is built from.

Telegram offers two mutually-exclusive ways to receive updates:
- **Long polling** — the bot calls `getUpdates` in a loop; Telegram holds the connection open up to a timeout, then returns any updates. The bot passes an `offset` (one past the highest handled `update_id`) to confirm and advance; unconfirmed updates are re-delivered. Updates are retained server-side for at most 24 hours.
- **Webhook** — the bot registers an HTTPS URL; Telegram POSTs each update to it. Requires a publicly reachable, TLS-terminated endpoint. Better for horizontal scale.

## Goals / Non-Goals

**Goals:**
- Receive a group's text messages and log them, satisfying `telegram-integration`.
- Establish the app shape and Telegram client the rest of the project builds on.

**Non-Goals:**
- Horizontal scaling or multi-instance operation.

## Decisions

**Delivery: long polling.**
`getUpdates` with a 10s timeout (configuration value). It needs no public endpoint or TLS, so the bot runs anywhere including a laptop — which suits a single-instance learning project. Webhook's advantage is horizontal scale, which is a non-goal here. The two are mutually exclusive, so this is reversible later by clearing the webhook and switching. `offset`-based confirmation directly satisfies the spec's "do not reprocess handled updates": persist the last confirmed `update_id` into a file on the disk (path from configuration), resume from it after a restart.
Use `Polly` for retry policies on transient failures, with exponential backoff and jitter.

**Client library: `Telegram.Bot`.**
The de-facto standard .NET client, used in Telegram's own samples. It wraps `getUpdates`/`offset` and update deserialization, so we don't hand-roll the HTTP loop.

**Host: .NET Generic Host worker (`IHostedService`).**
A hosted background service, not a bare console loop. It gives configuration, structured logging, and graceful shutdown out of the box — the same primitives later capabilities (agent loop, storage) will need — for negligible extra cost now.

**Offset persistence: local file.**
The last confirmed `update_id` is written to a local file and read on startup. Enough to survive a restart within the 24-hour retention window. Durable, shared storage is a `message-store` concern, not this change.

**Configuration**
`appsettings.json` injected via Configuration.

**Tech stack**
.Net 10
ASP.NET 10.0.9
Telegram.Bot 22.10.1
Polly 8.7.0
Default .Net logging under `Microsoft.Extensions.Logging`
etc.
General rule: pick latest stable versions.

## Open Questions

- Exact long-poll timeout and retry/backoff values on transient failure — tune during implementation.

## Risks / Trade-offs

- **Single instance only.** Long polling + local-file offset means one running instance; a second would double-process. Acceptable — multi-instance is a non-goal and would move offset state into `message-store`.
- **Offset file loss re-delivers or skips.** Losing the file re-processes up to 24h of updates; a corrupt higher value skips unhandled ones. Low impact when the only effect is a duplicate or missing log line. Acceptable.
- **`Telegram.Bot` is community-maintained.** No Telegram support guarantee, but it is the most widely adopted client and directly wraps the API surface we depend on. Acceptable for now.
