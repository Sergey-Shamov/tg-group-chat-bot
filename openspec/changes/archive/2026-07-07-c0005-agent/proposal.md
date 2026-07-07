## Why

The processing pipeline decides *when* to act on a chat but does nothing yet — its stage only logs ([c0003-processing-base](../archive/2026-07-06-c0003-processing-base/proposal.md)). This change adds the agent that decides *whether* to speak and *what* to say, turning the log-only stage into a real participant. See [VISION.md](../../VISION.md) (`speak-or-hold`, `persona`).

## What Changes

- Add an agent, built on the Microsoft Agent Framework (MAF) over the Responses API, that runs Groq and OpenRouter models selected by a configured model. Provider selection is a shared table (endpoint, API key, headers) building a stateless (`store=false`) OpenAI-compatible client per provider (`https://api.groq.com/openai/v1`, `https://openrouter.ai/api/v1`).
- Run the agent only after the pipeline has already decided to process the batch; the agent decides speak-or-hold, not whether the batch is processed. Feed it this turn's claimed text updates as a JSON array of `{timestamp, userName, text}`, on top of the chat's restored ongoing context.
- Have the agent return a strict-JSON decision — whether to reply, and the reply text when it does — via the Responses structured-output schema, deserialized so malformed output degrades to "stay silent".
- Carry the ongoing context as a serialized MAF agent session: restore it before the turn, run the turn on it, and save it after, so a chat behaves as one continuous conversation across separate processing runs. Compact the session when it grows past a threshold by summarizing its oldest turns.
- On a decision to reply, enqueue the text to the outbox placeholder from c0003 and record it as the turn's bot reply; a decision to stay silent sends nothing.

## Capabilities

### New Capabilities

- `agent`: Given a chat's claimed updates and its restored ongoing context, decide via an LLM (Groq/OpenRouter through MAF) to participate or stay silent and, when participating, produce reply text; emit the reply to the outbox and persist the updated context as a serialized session.

### Modified Capabilities

- `processing`: The stage that logged what it would process now invokes the agent, routes a reply to the outbox, records the reply, and persists the session — in place of logging only.

## Impact

- **New capability code** in `Gcb.Core`: the agent turn owner, this agent's creation factory, a shared provider-client builder, the input and decision shapes, and the instructions; provider/config wiring in `Gcb.Api`.
- **Fills the c0003 stub**: the agent seam becomes a real MAF agent returning a decision; the stage routes the reply and persists context. The outbox placeholder receives real text (sending it remains the outbox's own later concern). The chat-history read stays a no-op — the agent depends only on the ongoing context.
- **Depends on**: the ongoing context store from [c0004-chat-history](../archive/2026-07-06-c0004-chat-history/proposal.md) to restore and persist the session. No dependency on message history.
- **Config**: the agent model, a summarizer model for compaction, the Groq and OpenRouter API keys, the compaction threshold, and the per-call timeout.
- **Constraint to carry**: Groq forbids tools and JSON output together; this agent uses structured output and no tools, so it is unaffected — noted so tools are not added naively later.
- **Deferred**: mood, persona depth, web search, reply targeting, and any tools; sending from the outbox; reading message history back; a per-chat error count to cap retries against a persistently failing provider.
