## Why

The processing pipeline decides *when* to act on a chat but does nothing yet — its stage only logs ([c0003-processing-base](../c0003-processing-base/proposal.md)). This change adds the agent that decides *whether* to speak and *what* to say, turning the log-only stage into a real participant. See [VISION.md](../../VISION.md) (`speak-or-hold`, `persona`).

> Paper draft. Written to capture the design; hardened after c0003 is implemented and its stub signatures are concrete.

## What Changes

- Add an agent, built on the Microsoft Agent Framework (MAF), that runs against Groq and OpenRouter models. The provider integration is lifted from our existing `ai-editorial` / BloggerAgent project: an OpenAI-compatible `ChatClient` pointed at each provider's endpoint (`https://api.groq.com/openai/v1`, `https://openrouter.ai/api/v1`), selected by a configured model.
- Feed the agent the claimed updates and the stored ongoing context (no chat-history read — the agent depends only on context). Give it a simple prompt: participate in the conversation, or stay silent, as a partner rather than an assistant.
- Have the agent return a JSON decision — whether to reply, and the reply text when it does — via the provider's JSON response mode, parsed defensively so malformed output degrades to "stay silent" rather than crashing the turn.
- On a decision to reply, hand the reply to the outbox placeholder from c0003; a decision to stay silent sends nothing.
- Save the updated ongoing context to storage after the turn. Completing the claim (removing the processed updates, releasing the chat) already works from c0003.

## Capabilities

### New Capabilities

- `agent`: Given a chat's claimed updates and its ongoing context, decide via an LLM (Groq/OpenRouter through MAF) to participate or stay silent and, when participating, produce reply text; emit the reply to the outbox and persist the updated context.

### Modified Capabilities

- `processing`: The stage that logged what it would process now invokes the agent, routes a reply to the outbox, and persists context, in place of logging only.

## Impact

- **New capability code**: the agent and its provider clients (Groq/OpenRouter via MAF), the prompt, and the JSON decision parse, in `Gcb.Core`; provider wiring in `Gcb.Api`.
- **Fills the c0003 stub**: the agent seam becomes a real MAF agent; the outbox placeholder receives real replies (sending them remains the outbox's own later concern).
- **Depends on**: the ongoing context store from [c0004-chat-history](../c0004-chat-history/proposal.md) for the input context and to persist the updated context. No dependency on message history.
- **Config**: the selected agent model, and the Groq and OpenRouter API keys/endpoints.
- **Constraint to carry**: Groq forbids tools and JSON mode together; this agent uses JSON mode and no tools, so it is unaffected — noted so tools are not added naively later.
- **Deferred**: mood, persona depth, web search, reply targeting, and any tools; this is a minimal decide-and-reply agent.
