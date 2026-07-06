## 1. Message store — deferral

- [ ] 1.1 Add a nullable `process_not_before` field to the chat registry (`chat_locks`) and an EF Core migration for it
- [ ] 1.2 Clear `process_not_before` on append, so ingesting an update makes the chat eligible at once
- [ ] 1.3 Make claim skip chats whose `process_not_before` is in the future and chats locked within the timeout; treat a lock older than the timeout as free (`no lock OR locked_at <= now - lockTimeout`); select the oldest-waiting eligible chat
- [ ] 1.4 Add a defer operation to the store contract and implementation: stamp `process_not_before` and release the chat, leaving its pending updates
- [ ] 1.5 Unit-test: deferred chat not claimed until its instant passes, append clears a deferral, defer keeps updates, deferral elapses makes the chat claimable again, a lock older than the timeout is re-claimable while a fresh one is not

## 2. Addressing signal on the update shape

- [ ] 2.1 Carry what username detection needs on `ChatUpdate` (message text is already present; add fields only if detection needs them)
- [ ] 2.2 Expose the bot's username (from `getMe`) where the decision can read it
- [ ] 2.3 Implement "addresses the bot": a pending update's text references the bot's username
- [ ] 2.4 Unit-test addressing detection: referenced, not referenced

## 3. Processing decision

- [ ] 3.1 Compute the average gap between recent messages and the age of the oldest pending update from a claimed batch
- [ ] 3.2 Implement the decision order: addressed → now; oldest past the cap → now; too active → defer; else → now
- [ ] 3.3 Unit-test each branch, including the lone-message-after-silence case and cap-overrides-busy

## 4. Wake-driven processing loop

- [ ] 4.1 Add a background loop that claims and processes eligible chats back-to-back while claims succeed
- [ ] 4.2 When nothing is claimable, wait until an ingested-update signal or the nearest deferral, bounded by the configured safety timeout; raise the signal from the ingest path
- [ ] 4.3 On the decision: defer via the store, or run the log-only stage
- [ ] 4.4 Run each claim under a `CancellationTokenSource(lockTimeout - margin)` linked to the app-stopping token; pass that token through the stage and the store writes (complete, defer) so a healthy worker releases inside its lease and a claim past its lease writes nothing
- [ ] 4.5 Unit-test the loop: drains multiple chats, idles without busy-querying, wakes on a signal and on a deferral elapsing, and does not complete or defer a claim whose deadline elapsed

## 5. Log-only stage and stubs

- [ ] 5.1 Log the chat and the updates that would be processed; call no agent and send no message
- [ ] 5.2 Add placeholder seams with no behavior: agent, chat-history read, bot-response sending
- [ ] 5.3 Complete the claim after logging, removing the processed updates and releasing the chat
- [ ] 5.4 Unit-test the stage: logs the batch, completes the claim, invokes no stub behavior

## 6. Configuration

- [ ] 6.1 Add config for the too-active minimum average gap, the defer delay, the maximum wait cap, the loop's idle safety timeout, the lock (lease) timeout, and the processing-deadline margin below it
- [ ] 6.2 Bind and inject them into the decision, the loop, the claim filter, and the per-claim deadline

## 7. Verify end to end

- [ ] 7.1 Against the container Postgres, confirm a heated chat is deferred and a calm or addressed chat is processed (logged), with the wait cap honored
- [ ] 7.2 Confirm the loop idles without continuous querying and wakes on ingest and on deferral elapsing
- [ ] 7.3 Confirm a lock left behind past the timeout is re-claimed on the next claim
