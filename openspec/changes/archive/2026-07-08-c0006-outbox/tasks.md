## 1. Outbox table and store

- [x] 1.1 Add an `outbox_message` entity (id, chat_id, text, created_at) and an EF Core migration for the table
- [x] 1.2 Define the outbox store contract in `Gcb.Core`: enqueue a reply, peek the oldest queued reply, delete a reply by id
- [x] 1.3 Implement the store in `Gcb.Database`: enqueue inserts a row; peek returns the oldest row by id or nothing; delete removes the row
- [x] 1.4 Unit-test (against the container Postgres): enqueue then peek returns it; several enqueues peek oldest first; delete removes it; peek on an empty outbox returns nothing

## 2. Wake signal and worker

- [x] 2.1 Add an outbox wake signal in `Gcb.Core` (mirroring the processing signal): signalled on enqueue, awaited by the worker with a bounded wait
- [x] 2.2 Add `OutboxWorker` as a background service: peek the oldest reply; when none, wait on the signal bounded by the configured safety timeout; when one exists, send it via `ITelegramBotClient` and delete it on success
- [x] 2.3 Handle send failures: a transient failure keeps the row and retries, honoring the Bot API's `retry_after` on a rate-limit response; a permanent (non-rate-limit client) failure deletes the row, logs a warning, and counts a skipped send
- [x] 2.4 Unit-test `OutboxWorker` against a fake bot client and store: success deletes the row; a transient failure keeps it; a rate-limit failure waits the reported delay; a permanent failure deletes it and counts a skipped send; an enqueue signal wakes the idle worker

## 3. Fill the response-sender seam

- [x] 3.1 Implement `IBotResponseSender` in `Gcb.Core` to enqueue the reply via the outbox store and signal the worker
- [x] 3.2 Unit-test: enqueuing writes the outbox row and signals the worker

## 4. Metrics

- [x] 4.1 Add a skipped-sends counter to `BotMetrics`
- [x] 4.2 Count a skipped send when the worker drops a permanently undeliverable reply
- [x] 4.3 Unit-test: the skipped-sends counter increments on a permanent send failure and not on a retried one

## 5. Wire the outbox into the app

- [x] 5.1 Register the outbox store, the wake signal, the real `IBotResponseSender`, and the `OutboxWorker` hosted service in `Gcb.Api`, replacing the no-op sender placeholder
- [x] 5.2 Add the worker's idle safety timeout to configuration

## 6. Verify end to end

- [x] 6.1 Against the container Postgres, enqueue a reply and confirm an `outbox_message` row is written, then removed once the worker sends it (with the send faked or against a test chat)
