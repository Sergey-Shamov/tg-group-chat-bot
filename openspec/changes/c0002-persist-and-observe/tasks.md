## 1. Restructure into Gcb.Core, Gcb.Database, Gcb.App

- [ ] 1.1 Create `Gcb.Core`; move update-receiving and other domain logic into it, with no dependency on the host or persistence
- [ ] 1.2 Create `Gcb.Database` referencing `Gcb.Core`
- [ ] 1.3 Create `Gcb.App` (the worker host) referencing `Gcb.Core` and `Gcb.Database`; move `Program.cs`, startup, configuration, and DI wiring into it
- [ ] 1.4 Create test projects `Gcb.Core.Tests`, `Gcb.Database.Tests`, `Gcb.App.Tests`, each referencing its target project
- [ ] 1.5 Update the solution to include all six projects; confirm it builds and runs as before

## 2. Message store — schema and persistence

- [ ] 2.1 Define the application update type mapped from a Telegram update
- [ ] 2.2 Add the EF Core `DbContext` in `Gcb.Database` with `chat_updates` (id, chat_id, timestamp, payload) and `chat_locks` (chat_id primary key, locked_at)
- [ ] 2.3 Map the update payload to a `jsonb` column via owned-entity JSON mapping (`ToJson()`)
- [ ] 2.4 Create the initial EF Core migration
- [ ] 2.5 Define the message-store contract in `Gcb.Core` (append, claim, complete)

## 3. Message store — claim/complete flow

- [ ] 3.1 Implement append: insert an update row for its chat id
- [ ] 3.2 Implement claim: select the oldest-waiting unclaimed chat, insert its lock (retry the next chat on uniqueness conflict), and read its updates as the batch, recording `locked_at`
- [ ] 3.3 Implement complete: delete exactly the claimed batch by id and delete the lock row
- [ ] 3.4 Unit-test the store: persistence, oldest-first selection, per-chat exclusivity under concurrent claims, mid-work arrivals preserved, empty claim when nothing is available

## 4. Ingest path

- [ ] 4.1 Write each polled update to the store on receipt
- [ ] 4.2 Verify updates land in the store end-to-end against the container Postgres

## 5. Observability

- [ ] 5.1 Add the OpenTelemetry SDK and Prometheus exporter in `Gcb.App`
- [ ] 5.2 Define the three counters (updates received, polling cycles, polling errors) in `Gcb.Core` instrumentation points
- [ ] 5.3 Increment each counter at its event: per received update, per completed polling cycle, per polling error
- [ ] 5.4 Expose the metrics endpoint for Prometheus to scrape

## 6. Container stack tg-group-bot

- [ ] 6.1 Add a Compose stack `tg-group-bot` with PostgreSQL, Prometheus, and Grafana
- [ ] 6.2 Configure Prometheus to scrape the app's metrics endpoint
- [ ] 6.3 Provision Grafana with Prometheus as a data source
- [ ] 6.4 Point the app's configuration at the container database and confirm migrations apply and metrics appear in Grafana
