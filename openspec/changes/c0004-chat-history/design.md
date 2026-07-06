## Context

Processing claims a chat's pending updates, works on them, and completes the claim — which removes those updates and releases the chat ([c0003](../../changes/archive/2026-07-06-c0003-processing-base/design.md)). Once removed, the updates are gone. For the bot to recall what was said, each processed turn must be recorded before its updates are discarded. Separately, the bot needs an evolving working context per chat to reason from.

## Goals / Non-Goals

**Goals:**
- Record each processed turn's messages as one durable history entry, written atomically with removing the turn's updates and releasing the chat.
- Store history in a hot Postgres tier, keyed by chat and time, so recent turns can later be retrieved by time frame.
- Provide a per-chat context store — one row per chat, overwritten each turn.

**Non-Goals:**
- Reading history back. This change writes history; a reader is added when a consumer needs it (the agent).
- Cold storage: flushing aged entries to files after a cool-off. The intended shape, deferred (see [ADR-004](../../adr/adr-004-history-storage-tiers.md)).
- Full-text and semantic search over history.
- Producing context content. This change stores and (later) retrieves context; the agent produces it ([c0005](../c0005-agent/proposal.md)).
- The bot's own reply in a history entry. No agent exists to produce one yet; the entry shape allows it and c0005 fills it.

## Decisions

**A history entry is one processed turn, written inside completion.**
Completion already removes a turn's updates and releases the chat. It now also writes a history entry holding that turn's messages, in the same database transaction. History is therefore a by-product of completion — a turn cannot be removed without being recorded, and a crash between the two cannot lose the record. The entry is keyed by chat id and stamped with the turn's completion time.

**Completion carries the turn's messages and, forward-compatibly, the bot reply.**
The claimed batch already holds the member messages, so completion derives the member side of the entry from it. Completion also accepts an optional bot reply, always absent in this change and supplied by the agent later. This fixes the completion contract now so c0005 adds the reply without another store change.

**Messages live in one `jsonb` column.**
A history entry stores its messages as a single owned-entity JSON collection (`ToJson()`), the pattern `chat_updates.payload` already uses — the processing message shape is written directly, read back directly. The member messages come from the claimed batch; the bot's reply, once the agent supplies it, is distinguishable by its sender. One entry per turn keeps a turn's messages together and the row count low.

**Hot tier in Postgres, indexed by `(chat_id, timestamp)`.**
The eventual read is "recent turns for this chat" — a range scan an index on `(chat_id, timestamp)` serves. This reuses the existing stack (EF Core, migrations, the container Postgres); no new infrastructure. Postgres suits the hot window read often; it is the wrong home for cold data kept forever, which the deferred cold tier addresses.

**Context is a single overwritten row per chat.**
A `chat_context` row per chat — chat id (primary key), updated-at, content — replaced each turn. The bot's working memory is whatever the last turn wrote; no version history is kept. Read and overwrite are the only operations. Nothing writes meaningful content until the agent exists; the store is provided now so c0005 only adds the agent.

## Risks / Trade-offs

- **The hot table grows unbounded until the cold tier exists.** At current volume this is fine for a long time; the cold tier reclaims it later. → Accept; deferred by design.
- **Context is lossy by construction.** Overwriting each turn means a bad write loses the prior state. → Accept; context is regenerable by the agent from history and recent updates.
- **Completion does more work in one transaction** (write history + delete updates + release). All are small operations on the same chat; the transaction stays short. → Accept.
