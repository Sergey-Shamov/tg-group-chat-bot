## 1. Agent input, decision, and instructions

- [x] 1.1 Add `AgentInputMessage` (timestamp, userName, text) in `Gcb.Core`; map a claimed text update to one, exclude non-text updates (mark non-text handling as a later TODO), and serialize the list to a JSON array
- [x] 1.2 Add `AgentDecision` (reply flag, text) with its strict-JSON schema for the Responses structured output; deserialize model output into it, degrading non-conforming output to stay-silent
- [x] 1.3 Add the agent instructions as a `const string` in its own file: participate as a conversation partner or stay silent, and return the decision shape
- [x] 1.4 Unit-test: text updates map through and non-text are excluded; an all-non-text batch yields no input; valid decision JSON parses; malformed/empty output degrades to stay-silent

## 2. Provider client builder (shared)

- [x] 2.1 Add `ProviderClientBuilder` in `Gcb.Core` holding the provider table (Groq, OpenRouter → endpoint, key selector, headers) and building the stateless (`store=false`) Responses OpenAI-compatible client for a configured model
- [x] 2.2 Unit-test: the configured model selects its provider's endpoint, key, and headers (no live call)

## 3. Chat participant agent factory

- [x] 3.1 Add `ChatParticipantAgentFactory` in `Gcb.Core`: build this agent from the shared client builder, attaching its instructions, the `AgentDecision` schema, and an in-memory history provider carrying a summarize-oldest reducer on the configured summarizer model and threshold
- [x] 3.2 Unit-test: the built agent carries the instructions, the decision schema, and the compaction reducer

## 4. Chat agent turn

- [x] 4.1 Add `ChatAgent : IAgent` in `Gcb.Core`, owning the turn: restore the session from the stored context (start fresh and warn on absent context, model mismatch, or an unrestorable session), run it on the turn's JSON input, parse the decision, compact when over threshold, serialize, and write the `{ model id, session }` context
- [x] 4.2 Bound a single call by the configured timeout within the processing deadline; on failure or timeout emit no reply, persist no partial session, and signal the turn as not completed
- [x] 4.3 Return an outcome (the decision plus the bot reply to record); do not enqueue or complete
- [x] 4.4 Unit-test against a fake agent and an in-memory context store: reply → enqueue text + record bot reply; silence → nothing; malformed → silent; session write-then-read continues the next turn and carries the prior reply; model mismatch → fresh session + warning; provider throw → not-completed signal, no persist, no enqueue
- [x] 4.5 Unit-test: a session over a tiny threshold is compacted via a fake summarizer before it is written

## 5. Wire the agent into the processing stage

- [x] 5.1 Rename the log-only stage to `AgentProcessingStage`; change `IAgent.ConsiderAsync` to return the turn outcome
- [x] 5.2 In the stage, enqueue the reply when the agent replies, then complete the claim recording the bot reply; on the not-completed signal, defer the chat by the configured delay and complete nothing
- [x] 5.3 Unit-test: the stage enqueues only when replying, completes with the right bot reply, and defers on the not-completed signal

## 6. Configuration and provider wiring

- [x] 6.1 Add `AgentOptions` (agent model, summarizer model, Groq and OpenRouter API keys, compaction threshold, per-call timeout) bound in `Gcb.Api`
- [x] 6.2 Register the real agent, its factory, and the shared client builder in `Gcb.Api`, replacing the no-op agent placeholder

## 7. Verify against real providers

- [x] 7.1 Add opt-in manual tests (real keys, excluded from CI), one per provider (Groq and OpenRouter): a real turn returns a conforming strict-JSON decision, the session serializes and restores, and a second turn on the restored session retains context including the bot's own prior reply
