# Roadmap

```text
 ◉  BEGIN
 │
 ✅  c0001 · Telegram connectivity
 │     poll the Bot API, log updates
 │
 ✅  c0002 · Updates storage & retrieval
 │     per-chat queue; claim / complete; metrics
 │
 ✅  c0003 · Processing launch                🔨
 │     defer while heated, preempt on direct
 │     mention, cap the wait; log-only stage
 │
 ✅  c0004 · Chat history
 │     verbatim messages + bot replies
 │     (grow the model later — e.g. bot-described
 │     subject); hot Postgres now, cold + search later
 │
 ✅  c0005 · Initial agent
 │     decide whether to participate & what to say;
 │     JSON reply → outbox; store reply to history
 │     (c0004); provider keys in config
 │
 ✅  c0006 · Message sending: send agent message to telegram api
 │
 ┝━━ ▶ YOU ARE HERE ━━━━━━━━━━━━━━━━━━━━━━━━━
 │
 ○  First live test
 │     add it to a real chat, see how it fares
 │
 ○  Agent improvements: support for non-message updates, more output parameters,...
 │
 ▼
```

## Tech Debt

_Things we better fix_

- Prevent overloading the agent with a huge updates batch. Needs research, might be a non issue due to huge context window.
- Processing failure management: prevent forever retrying the same chat.

## 💭 Backlog

_From [VISION.md](VISION.md) — planned, not yet scheduled._

- **addressing chat members** - let the agent decide whether to write a regular message to chat or to reply to a specific message.
- **`direct-address`** — handle being addressed directly; separate a side-conversation from the main thread.
- **`history-recall`** — search history for reasoning and to recall what members said.
- **`web-search`** — look up facts and knowledge externally.
- **`latency-adaptation`** — detect the conversation moved on; target the reply at the most-relevant message.
- **`mood`** — emotional state as −10..+10 metrics that shape behavior.
- **`persona`** — partner-not-assistant behavior: restraint, natural participation, language-matching.
- **outbox sending** — the bot-response sender behind the `c0003` / `c0005` placeholder, at its own pace.
- **history cold tier & search** — flush aged messages to files; full-text / semantic search over history.
