## Why

The agent decides what to say and hands the reply to an outbox placeholder that does nothing ([c0003-processing-base](../archive/2026-07-06-c0003-processing-base/proposal.md), [c0005-agent](../archive/2026-07-07-c0005-agent/proposal.md)). The bot never speaks. This change sends the reply to the chat, the last step before the bot can be used in a real group. See [VISION.md](../../VISION.md) (`telegram-integration` — send messages).

## What Changes

- Add a durable outbox: enqueuing a reply persists an `outbox_message` row (chat id, text). The reply survives a restart until it is sent.
- Add a background worker that sends the oldest queued reply to Telegram via the same client used for ingestion, deleting the row on success. It is woken as soon as a reply is enqueued and otherwise idles, so it does not poll the database in a tight loop.
- Handle send failures: a transient failure keeps the reply and retries, honoring Telegram's `retry_after` on a rate-limit response; a permanent failure drops the reply and logs it, so a single undeliverable reply cannot block the queue.
- Fill the c0003 `IBotResponseSender` seam: enqueuing now writes the outbox row and wakes the worker. The processing turn completes independently of the outbox — a failed enqueue or send never blocks or re-runs the turn.
- Add a metric counting replies skipped — dropped and not delivered — so undelivered replies are visible without reading logs.

## Capabilities

### New Capabilities

- `outbox`: Persist the bot's replies durably and deliver them to Telegram in order via a background worker — deleting a reply on success, retrying transient failures with rate-limit backoff, and dropping a permanently undeliverable reply so the queue keeps moving.

### Modified Capabilities

- `telegram-integration`: The app can now send a text message to a chat via the Bot API, in addition to receiving updates.
- `observability`: Adds a skipped-sends counter to the exposed metrics.

## Impact

- **New capability code**: the `outbox_message` table and its store in `Gcb.Database`; the outbox store contract, the wake signal, and the sending worker in `Gcb.Core`; the real `IBotResponseSender` writing the row and waking the worker; provider wiring in `Gcb.Api`.
- **Fills the c0003 stub**: the outbox placeholder becomes a durable queue with a real sender.
- **Reuses**: the ingestion `ITelegramBotClient` for sending, and the wake-signal idiom already used to drive the processing loop.
- **Config**: the worker's idle safety timeout.
- **Deferred**: replying to a specific message rather than the chat (the bot choosing a target message); pruning sent rows; capping retries on a permanently failing reply.
