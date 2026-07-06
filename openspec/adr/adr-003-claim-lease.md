# ADR-003: A claim is a time-bounded lease recovered by the claim filter

## Status

Accepted

## Context

A worker claims a chat exclusively by inserting a lock row (`chat_locks`, keyed by chat id, with `locked_at`), works on its updates, then deletes the lock on completion. If the worker crashes or overruns, the lock persists and that chat can never be claimed again. Processing will eventually run an agent whose latency reaches minutes, so overruns are expected, not exceptional.

- **Leave exclusivity absolute and add no recovery** — rejected. A single crash strands a chat permanently; unacceptable once real work runs.
- **A separate reclaim step (a sweeper that deletes old locks)** — rejected. A second moving part and its own schedule, when the claim query can express the same recovery in one clause.
- **A per-claim token: the lock carries a token, completion deletes the lock only when the token matches** — rejected for now. It makes lease takeover fully safe under concurrent workers, but there is a single management loop processing claims sequentially, so no two claims for one chat are ever in flight; the token's cost buys nothing until concurrent workers exist.
- **Lease renewal: a short lease the worker prolongs by heartbeat while alive** — deferred, not rejected. It decouples "long enough to never expire mid-work" from "short enough to recover a crash fast," which a static timeout cannot. It is deferred because the bottleneck is a single idle await on the LLM (renewing across it needs a concurrent timer), the static design is a strict subset it extends cleanly, and low LLM latency makes a generous static lease sufficient. It is the intended evolution once processing time grows long or variable.

## Decision

We will treat a claim as a lease bounded by a configured lock timeout.

`locked_at` is the lease start. The claim's candidate filter treats a chat as locked only while its lock is within the timeout, so a lock older than the timeout is free: a chat is claimable when it has no lock, or `locked_at <= now - lockTimeout`. The query that finds work therefore recovers a stranded chat with no separate reclaim step.

The lock timeout's purpose is to hold a chat exclusive until its work is done, so it must exceed worst-case healthy processing time — dominated by LLM latency — with headroom, and never expire during normal work. Its generosity is deliberate: an expired lock mid-work lets another worker re-claim a batch still being held.

The processing deadline is shorter than the lease by a configured margin (a second or two): `processingDeadline = lockTimeout - margin`. Each claim runs its stage under a `CancellationTokenSource(processingDeadline)` linked to the app-stopping token; the stage and its store writes (complete, defer) observe that token. The margin ensures a healthy worker stops, writes, and releases inside its lease, so a finishing worker never races a fresh claim. The invariant is: **a claim performs no store write after its lease has expired.** Enforcing it on the store writes is what makes a lease takeover safe without a token — a worker whose lease elapsed is cancelled before it can complete or defer, so it cannot remove the next owner's updates or delete the next owner's lock.

This holds because the single management loop processes claims sequentially: no two claims for the same chat overlap. With the margin in place, only work that overruns the deadline can be taken over at all, and while processing is log-only that resolves to at worst one empty, self-clearing re-claim — no data loss, no duplicate output.

## Consequences

**Positive:**
- A crashed or overrunning worker's chat recovers automatically on the next claim; no sweeper.
- Recovery and normal selection are the same query — one `WHERE` clause and one config value.
- Lease takeover is safe without a per-claim token, given a sequential loop.

**Negative:**
- A stranded chat is unclaimable for up to the lock timeout before it recovers — and that timeout is long by design (above worst-case latency), so crash recovery is slow. Lease renewal is the deferred fix.
- Correctness depends on the deadline being honored: every await in the stage, and the store writes, must observe the cancellation token, or a worker can write past its lease.
- The safety rests on the loop staying sequential. Concurrent workers reintroduce overlap and require the per-claim token deferred here.
- The lock timeout must be sized above worst-case healthy processing time (LLM latency, once it exists) with headroom, or legitimate work loses its lock mid-flight; the processing deadline sits a margin below it.
