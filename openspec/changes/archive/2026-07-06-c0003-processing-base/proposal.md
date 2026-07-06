## Why

Updates pile up in the store with nothing to consume them. Before the agent exists, the bot needs the machinery that decides *when* a chat's updates are worth processing — because replying the instant a message lands makes an LLM reply feel robotic in a lively chat, and waiting too long makes it stale. This change builds that timing decision and runs a log-only stage in place of the agent, proving the whole pipeline end to end without any LLM work. See [VISION.md](../../VISION.md) (`conversation-batching`, `speak-or-hold`).

## What Changes

- Add a processing loop that claims a chat, decides whether to process its updates now or defer them, and — for now — logs what it *would* process instead of calling an agent.
- The decision defers a chat that is too active (short average gap between recent messages) by stamping a short delay and releasing it, unless the chat has already waited past a cap or the bot is addressed directly (@-mention), in which case it processes immediately.
- The message store's claim becomes delay-aware: a chat under an unexpired delay is not claimed. Ingesting new updates for a chat clears its delay, so fresh activity — including a direct mention during a lull — makes the chat re-eligible at once.
- A claim becomes a time-bounded lease: a lock older than a configured timeout is treated as free, so the claim query itself recovers a chat stranded by a crashed or overrunning worker. The stage runs under a deadline a configured margin shorter than the lease, so a healthy worker completes and releases inside its lease and makes no store write once the lease has expired.
- The loop drains available work back-to-back, then sleeps until the nearest delay expires or new updates are ingested, rather than polling on a fixed interval.
- Stub the not-yet-built collaborators the processing stage names — the agent, the chat-history read, and bot-response sending — so the pipeline is wired without implementing them.

## Capabilities

### New Capabilities

- `processing`: Drain the message store on a wake-driven loop; per claimed chat, decide to process now or defer (too-active → short delay; addressed or waited past the cap → now); run a log-only stage that reports what would be processed, then completes the claim.

### Modified Capabilities

- `message-store`: The claim excludes chats under an unexpired delay and treats a lock older than the configured timeout as free; it can stamp a per-chat delay that releases the chat without removing its updates; ingesting updates for a chat clears any delay.

## Impact

- **New capability code**: the processing background loop, the defer/process decision, and the log-only stage, in `Gcb.Core`; wake signalling between ingest and the loop.
- **Message store**: `chat_locks` (or the chat registry) gains a nullable delay field; append clears it; claim filters on it and treats a lock older than the timeout as free; a new operation stamps it and releases the chat. New EF Core migration.
- **Processing deadline**: each claim runs under a cancellation token set to the lock timeout minus a margin; store writes observe it, so a claim past its lease writes nothing.
- **Update shape**: `ChatUpdate` carries what mention detection needs (the bot is addressed when a message text references its username).
- **Stubs**: placeholder seams for the agent, the chat-history read, and bot-response sending, with no behavior.
- **Config**: the too-active gap threshold, the defer delay, the maximum wait cap, the loop's idle safety timeout, the lock (lease) timeout, and the processing-deadline margin below it.
