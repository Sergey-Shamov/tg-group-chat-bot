## Why

The bot needs memory across processing turns: an evolving sense of the conversation to reason from, and a record of what was actually said so it can recall earlier messages. The processing stage ([c0003-processing-base](../c0003-processing-base/proposal.md)) already names two seams — a chat-history read and stored context — as stubs. This change fills them: durable per-chat message history and a per-chat ongoing context. See [VISION.md](../../VISION.md) (`history-recall`).

> Paper draft. Written to capture the design; hardened after c0003 is implemented.

## What Changes

- Persist per-chat message **history**, one row per message, appended as messages are processed. History records both member messages and the bot's own replies, distinguished by sender, so the bot can recall its own contributions.
- Store history in a **hot Postgres tier**, indexed by chat and time, serving time-frame retrieval (e.g. the last N minutes of a chat). A **cold tier** — aged messages flushed to files after a cool-off and dropped from the hot table — is the intended shape but a non-goal here, deferred until something reads cold data.
- Persist a per-chat **ongoing context**: one row per chat, the bot's evolving working memory, overwritten each turn. Distinct from history (append-only) by its access pattern.
- Expose reads the processing/agent layers use: recent history for a chat by time frame, and the current context for a chat.

## Capabilities

### New Capabilities

- `chat-history`: Persist per-chat messages (members and bot, by sender) append-only in a hot Postgres tier, retrievable by time frame; persist and retrieve a per-chat ongoing context overwritten each turn.

### Modified Capabilities

<!-- None; the processing stubs are filled without changing existing requirements. -->

## Impact

- **New capability code**: a history store (append a message, read a chat's recent messages by time frame) and a context store (read and overwrite a chat's context), in `Gcb.Core` with an EF Core implementation in `Gcb.Database`.
- **Schema**: a `chat_history` table (per message: chat id, timestamp, sender kind, sender id/username, text/payload) indexed by `(chat_id, timestamp)`; a `chat_context` table (chat id primary key, updated-at, content). New EF Core migration.
- **Fills c0003 stubs**: the chat-history read and the context read/write the processing stage referenced.
- **Deferred**: cold file archival after a cool-off, and full-text search (a GIN index on the hot tier or an export to a search store). To be settled in design.
- **Config**: none required beyond the existing store connection; the cool-off and archival settings arrive with the cold tier.
