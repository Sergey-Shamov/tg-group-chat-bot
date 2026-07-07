## Context

Processing claims a chat's pending updates, decides whether to act on them now, and completes the claim — which records the turn, removes the updates, and releases the chat ([c0003](../archive/2026-07-06-c0003-processing-base/design.md)). The stage that acts on a processed chat only logs; the agent, chat-history read, and bot-response sending are placeholder seams. A per-chat ongoing context store exists ([c0004](../archive/2026-07-06-c0004-chat-history/design.md)): one overwritable string per chat, read and written but never yet populated with meaning.

This change makes the agent real: it decides whether the bot speaks and what it says, built on the Microsoft Agent Framework (MAF) over the Responses API, running Groq and OpenRouter models.

## Goals / Non-Goals

**Goals:**
- Decide speak-or-hold and produce reply text from the turn's updates and the chat's ongoing context, as a conversation partner that may stay silent.
- Run the configured model on its provider (Groq or OpenRouter), selectable by configuration alone.
- Continue a chat as one conversation across separate processing runs, carrying the bot's own prior replies.
- Degrade to silence on any bad or missing model output, and never crash a turn or strand a claim.

**Non-Goals:**
- Deciding *when* to process. The wake loop, the process-or-defer decision, addressing detection, and the lease bound are unchanged; the agent runs only after a batch is chosen for processing.
- Sending the reply. The reply is enqueued to the outbox; sending is the outbox's own later concern.
- Reading message history. The agent reasons only from the ongoing context; the chat-history read stays a no-op.
- Mood, persona depth, web search, reply targeting, and tools.

## Decisions

**The ongoing context is a serialized agent session.**
A chat's context is the bot's conversation, held as a MAF agent session serialized to the context store's string. A turn restores the session, runs on it, and saves it back, so the chat continues as one conversation. The session runs stateless (`store=false`), keeping the full history — including the agent's own replies — on the client, so prior replies carry forward without being re-fed by hand. The alternative, an LLM-authored summary blob, would make the model re-derive its own memory each turn and drop its own prior turns; the session round-trip is a framework primitive that avoids both.

**Context is tagged with its model; a mismatch starts fresh.**
A stored session is valid only under the model that produced it. The stored context pairs the session with that model's id. When the configured model differs, or the session cannot be restored, the turn starts a fresh session and logs a warning. Model change per chat is not expected; a future per-chat model selection would stay pinned to that chat. Losing a chat's memory once on a deliberate model change is acceptable and visible in the log.

**Agent response is a strict-JSON structure.**
The agent returns `{ reply: bool, text: string? }` via the Responses structured-output schema, deserialized into a record. The schema constrains the shape at the provider, so the only defensive handling is one fallback: any non-conforming or unobtainable output becomes a decision to stay silent. Prompt-only JSON (asking for JSON in the instructions) was rejected — it does not guarantee the shape and pushes shape-guessing into the parse.

**The turn's input is a JSON array of text messages.**
Each claimed text update maps to `{ timestamp, userName, text }`; the list is serialized to a JSON array and sent as the turn's user message. Non-text updates (joins, edits, service messages) are excluded, with a code marker for handling them later. A turn with no text update does not call the model.

**Compaction is client-side, summarizing the oldest turns.**
A session grows every turn. When it exceeds a configured threshold, MAF's history reducer summarizes the oldest turns with a configured summarizer model and keeps recent turns, before the session is saved. Compaction is client-side because server-side conversation storage exists only on the OpenAI provider, which is not used here. Dropping oldest turns outright was rejected — summarizing preserves long-range memory the partner behavior wants.

**Each agent is its own unit; provider plumbing is shared.**
The agent's creation lives in its own factory that owns its instructions, decision schema, and compaction. A shared builder owns the provider table (endpoint, key, headers) and builds the stateless Responses client for a model. A future agent reuses the builder and gets its own factory; agents are not built together in one class.

**The stage owns the side effects; the agent returns an outcome.**
The agent returns its decision and the bot reply to record; it does not enqueue or complete. The stage enqueues the reply when there is one, then completes the claim with that reply — or, when the agent could not complete the turn, defers the chat. This keeps the agent free of the claim-completion contract and keeps routing in the stage that already owns it.

**Silence is the safe failure, and a claim is never stranded.**
A single call is bounded by a configured timeout within the processing deadline. Malformed output, an unrestorable session, or a model mismatch all degrade to a normal (often silent) turn that still completes. A failed or timed-out call emits nothing, saves no partial session, and defers the chat so its updates are retried rather than consumed. Completion is the only path that records the turn and removes updates, so a deferred turn loses nothing.

## Risks / Trade-offs

- **A persistently failing provider re-defers the same chat repeatedly.** Each failure defers and retries; nothing yet caps the loop. → Accept for now; a per-chat error count cleared on first success is deferred to the roadmap as tech debt.
- **A deliberate model change drops a chat's memory once.** The mismatched session is discarded. → Accept; model change is not expected in production, and the drop is logged.
- **Summarized context loses fidelity.** Compaction condenses old turns into a summary. → Accept; it preserves more than dropping turns and bounds unbounded growth.
- **Strict JSON support differs across providers.** The schema must hold on both Groq and OpenRouter. → Verified per provider by opt-in manual tests against real endpoints, kept out of CI.
- **A context write can fail after a reply is enqueued.** The reply is already out; the session save fails. → Accept; the claim still completes, and the next turn restores the last good session or starts fresh. Losing one turn's context beats stranding the chat.
