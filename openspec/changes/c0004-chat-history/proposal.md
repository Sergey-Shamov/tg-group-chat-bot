## Why

The bot needs memory across processing turns: a record of what was actually said, and an evolving working context to reason from. The processing stage ([c0003](../../changes/archive/2026-07-06-c0003-processing-base/proposal.md)) removes a chat's updates on completion, so without a history they are lost. This change durably records each processed turn and adds a per-chat context store the agent will use next. See [VISION.md](../../VISION.md) (`history-recall`).

## What Changes

- On completing a processing turn, write one **history entry** — the turn's messages together — durably, in the same transaction that removes the updates and releases the chat. History is thus a by-product of completion, not a separate step that could be lost.
- A history entry holds its messages as a single `jsonb` collection (EF Core owned-entity JSON), distinguishing member messages from the bot's own reply by sender. In this change a turn carries only member messages; the bot reply joins once the agent exists ([c0005](../c0005-agent/proposal.md)).
- Store history in a **hot Postgres tier**, indexed by chat and time, so a future reader can retrieve a chat's recent turns by time frame. A **cold tier** — aged entries flushed to files after a cool-off — is the intended shape but deferred. Reading history is out of scope here; this change only writes it.
- Add a per-chat **context** table: one row per chat, the bot's evolving working memory, overwritten each turn. The agent produces and reads it ([c0005](../c0005-agent/proposal.md)); this change provides the store.

## Capabilities

### New Capabilities

- `chat-history`: On turn completion, durably record the turn's messages (members and, later, the bot, by sender) as a history entry in a hot Postgres tier, written atomically with removing the updates; provide a per-chat context store overwritten each turn.

### Modified Capabilities

- `message-store`: Completing a claim also writes the turn's history entry in the same transaction as removing the updates and releasing the chat.

## Impact

- **Schema**: a `chat_history` table (chat id, turn timestamp, `jsonb` messages) indexed by `(chat_id, timestamp)`; a `chat_context` table (chat id primary key, updated-at, content). New EF Core migration.
- **Store contract**: completion carries what history needs — the turn's messages (from the claimed batch) and, forward-compatibly, an optional bot reply (always absent in this change). Completion writes history, deletes updates, and releases the chat in one transaction.
- **Context store**: read and overwrite a chat's context; unused until the agent writes it.
- **Deferred**: reading history back (by time frame), cold file archival after a cool-off, and full-text search. Settled in later changes.
- **Config**: none beyond the existing store connection; cool-off and archival settings arrive with the cold tier.
