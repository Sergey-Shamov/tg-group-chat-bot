## Context

The processing stage runs the agent, and on a reply hands the text to `IBotResponseSender.EnqueueAsync`, then completes the claim ([c0005](../archive/2026-07-07-c0005-agent/design.md)). The sender is a no-op placeholder, so the bot never speaks. The app already holds a connected `ITelegramBotClient` for ingestion and drives its processing loop with a wake signal ([c0001](../archive/2026-07-05-c0001-poll-and-log/design.md), [c0003](../archive/2026-07-06-c0003-processing-base/design.md)).

This change makes the sender real: a durable outbox and a worker that delivers replies to Telegram.

## Goals / Non-Goals

**Goals:**
- Persist an enqueued reply so it survives a restart until sent.
- Deliver replies to their chats, oldest first, as soon as possible after they are enqueued.
- Keep the queue moving under failure: retry transient errors with rate-limit backoff; drop a permanently undeliverable reply.
- Surface skipped replies and lost-update faults as metrics.

**Non-Goals:**
- Atomic enqueue-with-completion. Enqueue is best-effort and independent of the turn; a lost reply is acceptable.
- Replying to a specific message rather than the chat. The bot sends to the chat; choosing a target message is a later change.
- Pruning sent history, capping retries on a permanently failing reply, and pacing beyond the Bot API's own rate-limit signal.
- Processing-fault visibility. An unexpected exception in a turn currently stops the processing loop; hardening that (and metering it) is a separate change, not this one.

## Decisions

**A durable table, best-effort, not atomic with completion.**
Enqueuing inserts an `outbox_message` row (chat id, text, created time) in its own transaction; the stage still completes the claim separately. The turn completes whether or not enqueue or send succeeds — the outbox never blocks or re-runs processing. Durability means the row survives a restart and the worker retries sending, not that the reply is written atomically with the turn. Merging the two into one transaction was rejected: the added coupling buys little when a lost reply is acceptable, and it keeps the sender independent of the store's completion contract.

**Delete on success, not on claim.**
A single worker reads the oldest row, sends it, and deletes it only after the send succeeds. A crash mid-send leaves the row in place, so it is retried on restart — no reply exists only in memory. The one edge is a reply sent just before a crash that deletes it: it is sent again on restart. A rare duplicate message is preferable to a silently dropped reply for a chat bot. Deleting on claim (holding the row in memory while sending) was rejected because it loses the reply if the process dies after the delete.

**One worker, no lease.**
A single background worker sending one reply at a time gives in-order delivery and prevents a double-send without any claim-lease or row status. "Queued" is simply "the row exists". This keeps the table to `(id, chat_id, text, created_at)` and the store to enqueue, peek-oldest, and delete.

**Woken by a signal, not a poll loop.**
Enqueuing wakes the worker through a wake signal, the same idiom the processing loop uses, so a reply is sent as soon as it is queued. When the queue is empty the worker waits on the signal, bounded by a configured safety timeout that catches a missed wake. It never polls the database in a tight loop.

**Transient failures retry; permanent failures drop.**
A transient failure — network error, server error, or a rate-limit response — keeps the row and retries; on a rate limit the worker waits at least the API's reported retry delay before trying again. A permanent failure — a Bot API rejection that will recur, such as an unreachable or forbidden chat — deletes the row and counts it skipped. Without the drop, a permanently undeliverable reply at the head of the queue would block every reply behind it. Retrying everything forever was rejected for that head-of-line stall.

**Reuse the ingestion client.**
Sending uses the same `ITelegramBotClient` singleton that receives updates; one client serves both directions. The reply is sent as a plain message to the chat, with no reply-to target.

**A skipped-sends metric.**
A skipped-sends counter counts replies dropped and not delivered — the permanent-failure case — so a rise means a reply was actually lost. Transient retries are not counted; they are not losses. The counter is unlabeled to keep cardinality low.

## Risks / Trade-offs

- **A reply can be sent twice.** A crash between sending and deleting re-sends on restart. → Accept; a rare duplicate is less harmful than a dropped reply, and avoiding it needs the atomicity this design forgoes.
- **A reply can be lost.** A crash between enqueue and completion, or dropping a permanently undeliverable reply, loses it. → Accept by design; the skipped-sends metric makes drops visible.
- **A slow or stuck send blocks the queue.** One worker sending in order means a long backoff on the head row delays those behind it. → Accept at current volume (occasional replies to a few chats); the permanent-drop rule prevents an indefinite stall, and per-chat concurrency is a later concern.
- **Sent rows accumulate.** Only unsent rows are deleted immediately; there is no send history to prune because a sent row is removed. → No retention growth from delivered replies; nothing to prune.
