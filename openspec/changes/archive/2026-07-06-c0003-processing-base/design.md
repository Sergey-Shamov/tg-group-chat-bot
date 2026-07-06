## Context

Polled updates are persisted in a per-chat work queue ([message-store](../../specs/message-store/spec.md)): updates are appended by chat id, a worker claims one chat's pending updates exclusively, and completion removes them and releases the chat. Nothing consumes the queue yet.

The bot must decide *when* to act on a chat's updates. Acting the instant a message lands reads as robotic while a conversation is lively; waiting indefinitely for a lull makes any reply stale. The decision has to defer a busy chat, act on a calm one, act at once when the bot is addressed, and never wait longer than a cap.

This change builds that decision and the loop that drives it, and runs a stage that logs what it would process in place of an agent that does not exist yet. The store, its claim/complete flow, and the container stack from [c0002-persist-and-observe](../../changes/archive/2026-07-05-c0002-persist-and-observe/design.md) are the foundation.

## Goals / Non-Goals

**Goals:**
- Drive processing from a loop that drains available work, then idles until there is more.
- Per claimed chat, decide to process now or defer: defer a too-active chat with a short delay; process immediately when the bot is addressed or the chat has waited past a cap.
- Make the claim delay-aware: a chat under an unexpired delay is not claimed; ingesting updates clears a chat's delay.
- Bound a claim by a lease: a lock older than the timeout is treated as free, so a stranded chat recovers on the next claim; the stage runs under a deadline a margin shorter than the lease and does not touch the store past its lease.
- Run a log-only processing stage that reports what would be processed, then completes the claim.
- Wire the seams the stage names — agent, chat-history read, bot-response sending — as stubs.

**Non-Goals:**
- The agent and any LLM work; the stage only logs.
- Chat-history storage and search, and bot-response sending; this change stubs their seams.
- Reply targeting, mood, persona, web search, and other behavioral capabilities.
- Distinguishing whose lock a stale claim was: a lease expiring mid-work is recovered by a plain timeout on the claim filter, not by a per-claim token. A token becomes worthwhile once concurrent workers exist.

## Decisions

**A wake-driven loop, not a fixed poll.**
The loop claims and processes chats back-to-back for as long as claims succeed. When none is available it sleeps until the earliest of: an ingested update raising an in-process signal, or the nearest stamped delay expiring. A fixed-interval poll was rejected two ways: a short interval hammers the store while idle, and a long one adds latency when work is waiting. Draining then blocking gives immediate throughput under load and near-zero store load when quiet — appropriate for a single instance. A safety timeout bounds the sleep so a missed signal cannot wedge the loop.

**The delay lives on the chat, as an instant before which the chat is not claimed.**
The chat registry (today `chat_locks`) gains a nullable `process_not_before`. The claim's candidate filter becomes: has pending updates, is not locked by a live lease, and `process_not_before` is null or in the past. Storing the instant (not a duration) keeps the meaning absolute and the claim a plain comparison.

**A claim is a lease bounded by the lock timeout.**
`locked_at` is now a lease start: a chat counts as locked only while `locked_at` is within the configured lock timeout, so the candidate filter treats a lock older than the timeout as free (`no lock OR locked_at <= now - lockTimeout`). The same query that finds work therefore recovers a chat stranded by a crashed or overrunning worker — no separate reclaim step.

The lock timeout's job is to keep a chat exclusive until its work is done: it must exceed worst-case healthy processing time — dominated by LLM latency — with real headroom, so it never expires during normal work. An expired lock mid-work means another worker re-claims a batch still being held; the timeout being generous is deliberate, not slack. Recovering a crashed worker fast pulls the other way (a shorter timeout), and this change accepts the long-timeout side of that trade; **Future: lease renewal** below is how the two are reconciled later.

The processing deadline is shorter than the lease by a configured margin (a second or two): `processingDeadline = lockTimeout - margin`. Each claim runs its stage under a `CancellationTokenSource(processingDeadline)` linked to the app-stopping token; the stage and its store writes (complete, defer) observe that token. The margin guarantees a worker stops, writes, and releases *inside* its lease, so a finishing worker never races a fresh claim — only a genuine overrun past the deadline can be taken over. **Invariant: a claim performs no store write after its lease has expired.** Enforcing it on the store writes — not just the agent work — is what makes a lease takeover safe without a per-claim token: a worker whose lease elapsed is cancelled before it can complete or defer, so it cannot remove the next owner's updates or delete the next owner's lock.

This rests on the loop processing claims **sequentially** — no two claims for the same chat are ever in flight at once — which holds for the single management loop. Concurrent workers would reintroduce overlap and need a per-claim token to stay safe; that is deferred with them.

**Future: lease renewal.** A static timeout couples two opposing needs — long enough to never expire mid-work, short enough to free a crashed worker's chat fast. Renewal decouples them: the worker holds a short lease and prolongs it periodically while alive (a heartbeat sliding `locked_at` forward), so healthy work of any length keeps its lock while a crash frees the chat within one short lease period. It is deferred because the bottleneck is a single idle await on the LLM — renewing across it needs a concurrent timer alongside the call — and the static design is a strict subset (add a store `RenewAsync` and a periodic renewer later). Driving LLM latency down is the better first lever: with a low, stable response time a generous static lease has ample headroom and renewal buys little.

**Ingesting updates clears the chat's delay.**
Append sets `process_not_before` to null. New activity makes the chat re-eligible immediately, so the loop re-runs the decision on the fresh update set. This is what lets a direct mention arriving during an active delay preempt it: without clearing, the mention would wait out the delay. The cost is re-deciding on each arrival during a burst; the wait cap (below) bounds how long that can continue, because the cap is anchored on the oldest pending update, which clearing the delay does not reset.

**The decision is a claim-inspect-maybe-defer cycle.**
The loop claims a chat and reads its pending updates, then decides on that set — never speculatively on append. Order:
1. **Addressed?** Any pending update addresses the bot (its text references the bot's username). → process now.
2. **Waited past the cap?** The oldest pending update is older than the maximum wait. → process now.
3. **Too active?** The average gap between messages in the recent window is below the minimum. → stamp `process_not_before = now + delay`, release the chat (its updates stay), do not process.
4. Otherwise → process now.

Checking *addressed* and *cap* before *too active* makes both able to override a busy chat. A deferred chat is re-decided when it next surfaces — via a new update (which cleared its delay) or via the delay expiring with the chat still pending.

**Deferring releases the chat without removing updates.**
This is a new store operation: stamp the delay and delete the lock, leaving the pending updates. It is distinct from completing a claim, which removes the claimed updates. The store thus supports two claim outcomes: *complete* (worked, remove updates, release) and *defer* (release, keep updates, set delay).

**"Addressed" is a username reference for now.**
A chat addresses the bot when a pending message's text references the bot's username (known from `getMe`). Replies to the bot's own messages are the other address signal, but the bot has never sent a message, so no such target exists yet; that path is dormant until bot-response sending exists. `ChatUpdate` carries what username detection needs.

**Thresholds come from configuration.**
The minimum average gap that marks a chat too active, the defer delay, the maximum wait cap, and the loop's idle safety timeout are all configured, none hard-coded.

**Stubs for absent collaborators.**
The processing stage names an agent (decides whether and what to reply), a chat-history read (recent history as context), and bot-response sending (a decided reply leaves via its own pace). Each is a seam with a placeholder implementation and no behavior, so the pipeline is wired and the stage runs end to end by logging what it would pass to them.

## Risks / Trade-offs

- **Re-decision churn during a burst.** Every arrival clears the delay and re-triggers a claim and decision. At a single instance with trivial volume this is cheap, and the wait cap bounds it. → Accept; if volume grows, move delay-clearing to an event handler on "updates ingested" rather than inline in append.
- **The loop is single-instance.** Ingest is already single-instance (local poll offset), and the wake signal is in-process. Multiple loop instances would need the signal and the claim to coordinate through the store. → Accept; multi-instance is a non-goal.
- **A crashed or overrunning worker's chat recovers only after the lock timeout.** Its chat is unclaimable for up to the timeout, then the claim filter frees it. Because the timeout must clear worst-case healthy processing time (LLM latency) with headroom, that recovery delay is long. → Accept; the long-timeout cost is the trade this change takes, reconciled later by lease renewal.
- **A taken-over lease could double-process only after a genuine overrun.** The deadline−margin split releases a healthy worker inside its lease, so a finishing worker never races a fresh claim; only work that overruns the deadline can be taken over, and the invariant (no store write after lease expiry) stops the overrun worker from later removing the new owner's updates or lock. While the loop is sequential and the stage log-only, the worst case is a wasted empty re-claim, no data loss and no duplicate output. → Accept without a per-claim token; the double-reply hazard appears only with the agent and is handled in that change.
- **Username matching is coarse.** Text matching can misjudge an edge case (the username inside a word, or a mention of someone else). → Accept for the log-only stage; precise entity-based detection is a later refinement.
