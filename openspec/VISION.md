# Vision

An AI chat bot capable of group conversation. **Not an assistant — a conversation partner.** Injected into a Telegram group via the Bot API, it lives in the chat as a peer: it decides for itself when to speak, remembers what people said, checks facts, has moods, and reads the room.

This document is the durable product vision and the backlog of capabilities. Each capability below becomes its own OpenSpec change when we get to it. It is not an implementation plan.

## Why build it

Mostly to learn and experiment with an interesting subject: making an LLM behave like a chat participant rather than a service. Every LLM bot today answers when asked and is silent otherwise. We want the opposite behavior, which turns out to be the hard part.

## What the bot does

- **Decides when to speak — the core capability.** The bot receives chat updates in *batches*, paced by the time between member messages (so it doesn't interrupt a moderate conversation), with a max wait limit. It also sees typing statuses, message timestamps, and the delta since the last message. From all of that it decides whether to speak or hold, imitating normal human chat behavior.
- **Answers when addressed directly** — and assesses whether the rest of the chat is a separate conversation. It can answer one member's question while still listening to the ongoing chat and responding there at will.
- **Recalls chat history** — both for its own reasoning and to find what other members wrote earlier, the way a human remembers what someone said.
- **Web searches** to check facts and get knowledge.
- **Tracks mood** — emotion expressed as several metrics on a −10..+10 scale. 0 is the normal state, positive values are agitation, negative are resistance. E.g. angry 0 is normal, angry +10 is berserk, angry −10 is comatose.
- **Reacts to messages** — puts reactions on member messages, if the Bot API allows.
- **Speaks the member's language.**

## The main challenge: latency vs. conversation pace

LLM latency prevents swift replies. By the time the bot has written a reply, the conversation may have moved on. Two directions to research and design:

1. **Reduce latency** — provider/model selection driven by cost and latency discovery.
2. **Make good decisions about *when* to reply** — humans type slowly too, so this isn't fatal, but slowness hurts UX. Mitigation to explore: track how many new messages arrived after the bot started working on the last batch; if many, reply *to a specific message* instead of sending grossly outdated content. That requires the LLM to identify the most relevant member message for its answer, alongside the answer itself, and reply to it.

## Other challenges

- Making the bot **NOT an assistant** — every LLM constantly tries to be one.
- Making the bot **participate naturally** — LLMs prefer to answer everything, always.

## Tech direction

- **Telegram Bot API** for chat integration.
- **.NET** application.
- **Microsoft Agent Framework** for the agent loop.
- **LLM providers**: OpenRouter, Groq, possibly others — chosen by cost and latency.
- **Shape**: a polling app with persistent storage of message updates and an agent loop that works on them.

## Capability backlog

Each of these is a future OpenSpec change. Order and grouping are not fixed; the walking skeleton comes first, persistence and the agent loop follow, behavioral capabilities build on top.

| Capability | What it covers |
|---|---|
| `telegram-integration` | Poll the Bot API; receive messages, edits, typing status, timestamps; send messages and reactions. |
| `message-store` | Persist chat updates as durable, queryable history. *(Deferred — persistence needs careful design.)* |
| `conversation-batching` | Group updates into batches by inter-message timing (with a max wait); feed the agent loop. |
| `speak-or-hold` | The core decision: speak or stay silent, given a batch and context, imitating human timing. |
| `direct-address` | Handle being addressed directly; separate a side-conversation from the main thread. |
| `latency-adaptation` | Detect that the conversation moved on; target the reply at the most-relevant message. |
| `history-recall` | Search history for the bot's reasoning and to recall what members said. |
| `web-search` | Look up facts and knowledge externally. |
| `mood` | Model emotional state as −10..+10 metrics that shape behavior. |
| `persona` | Partner-not-assistant behavior: restraint, natural participation, language-matching. |

## First step

A walking skeleton: **poll Telegram and log the updates**. It proves connectivity — a real foundation to build every capability on. Tracked as the change `c0001-poll-and-log`.
