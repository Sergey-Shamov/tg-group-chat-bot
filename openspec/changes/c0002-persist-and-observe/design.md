## Context

The bot polls Telegram and logs updates ([c0001-poll-and-log](../c0001-poll-and-log/proposal.md)). This change persists those updates so a future processing layer can consume them, and exposes polling health as metrics.

Processing is per-chat: one worker handles all of a chat's pending updates together, and no two workers touch the same chat at once. Processing itself does not exist yet — this change provides the store it will draw from and the claim/complete flow it will use. Agent latency is expected to reach minutes, so a claim cannot be a held database transaction.

The app is a .NET Generic Host worker using EF Core. Backing services run in a local container stack; the app runs from the host during development.

## Goals / Non-Goals

**Goals:**
- Persist each polled update durably, keyed by chat id.
- Hand updates to processing as per-chat-id work claims: claim the oldest-waiting unclaimed chat, exclusively; read its updates; on completion remove exactly those and release the chat.
- Preserve updates that arrive for a chat while it is claimed.
- Expose three counters over OpenTelemetry: updates received, polling cycles, polling errors.
- Provide a container stack for the backing services.

**Non-Goals:**
- The processing layer that claims and works on updates.
- Reclaiming a claim from a crashed or slow worker, and any timeout policy. The store records when a claim was taken; acting on a claim's age is a processing concern.
- Queryable message history (search by sender, text, time). This store is a work queue; history is a later capability.

## Decisions

**Project structure: `Gcb.Core`, `Gcb.Database`, `Gcb.Api`.**
The single worker project splits into three, so business logic is testable without the host and persistence is isolated from both.
- `Gcb.Core` — domain logic and abstractions: update receiving, the message-store contract, telemetry instrumentation points. References neither of the others.
- `Gcb.Database` — EF Core: `DbContext`, entities, migrations, and the message-store implementation. References `Gcb.Core`.
- `Gcb.Api` — host composition: DI wiring, configuration, startup, the polling background service, and the `/health` and `/metrics` endpoints. References `Gcb.Core` and `Gcb.Database`.

Dependencies point inward to `Gcb.Core`; nothing depends on `Gcb.Api`.

Each source project has a matching test project: `Gcb.Core.Tests`, `Gcb.Database.Tests`, `Gcb.Api.Tests`.

**Store: PostgreSQL via EF Core.**
The claim flow needs transactional integrity — claim a chat, read its batch, later delete exactly that batch while newer arrivals survive — and per-chat exclusivity. A relational store expresses this with a primary key and ordinary transactions, no external coordination, no triggers. Chat message volume is trivial for PostgreSQL. Log stores (Kafka), key-value stores (Redis), and queues (RabbitMQ) make appends cheap but make transactional batch identity and dynamic per-key locking expensive; the trade is wrong for this workload. Schema is created and evolved by EF Core migrations.

**Two tables.**

`chat_updates` — one row per polled update: `id`, `chat_id`, `timestamp`, `payload`. Append is a plain insert.

`chat_locks` — one row per claimed chat: `chat_id` (primary key), `locked_at`. A row exists exactly while its chat is claimed. The primary key makes the claim mutually exclusive: two workers racing to claim the same chat both insert the same `chat_id`; one succeeds, the other gets a uniqueness violation and moves on. No `SELECT ... FOR UPDATE`, no singleton claim service.

**Claim.**
In one transaction:
1. Select the oldest-waiting unclaimed chat: the `chat_id` in `chat_updates` with no matching `chat_locks` row, ordered by its earliest update `timestamp`, limit 1.
2. Insert `(chat_id, locked_at = now())` into `chat_locks`. On uniqueness violation another worker claimed it first — retry from step 1 for the next chat.
3. Read that chat's updates (`SELECT ... WHERE chat_id = @id`). This set of `id`s is the batch.

**Complete.**
Delete the `chat_updates` rows whose `id` is in the batch, then delete the `chat_locks` row. Updates that arrived during the work were never in the batch, so they remain and are picked up by the next claim of that chat. The chat is released.

**`locked_at`, not a deadline.**
The lock stores when it was taken, not when it expires. A reader computes a claim's age against a timeout it chooses at read time, so the timeout can change without touching stored data. This change writes and exposes `locked_at`; it defines no timeout and no reclaim.

**Payload: the mapped update as JSON.**
Each update is mapped to an application update type and stored in a single `jsonb` column via EF Core's owned-entity JSON mapping (`ToJson()`). The stored shape is the application type — small and controlled — not Telegram's raw object, so its deserialization surface is narrow and its evolution is a matter of keeping new fields optional. `jsonb` keeps the payload inspectable and queryable for debugging.

**Metrics: OpenTelemetry exposed at a scrape endpoint, scraped by Prometheus, visualized in Grafana.**
Three counters — updates received, polling cycles, polling errors — recorded through a `Meter` in `Gcb.Core`, kept free of any OpenTelemetry SDK dependency. `Gcb.Api` configures the OpenTelemetry SDK's Prometheus exporter to expose them at `/metrics`; Prometheus scrapes the app directly; Grafana reads Prometheus. Counters (not gauges) so they aggregate over any window.

**`Gcb.Api` is a web app.**
`Gcb.Api` is an ASP.NET Core minimal-API app hosting the polling background service and exposing two endpoints: `/health` (heartbeat) and `/metrics` (the Prometheus scrape endpoint). Serving these itself keeps the stack to the backends the bot depends on, with no metrics-forwarding component.

**Container stack `tg-group-bot`.**
A Compose stack running PostgreSQL, Prometheus, and Grafana. The app connects to these from the host, and Prometheus scrapes the app. Configuration supplies the database connection.

**Tech stack**
- EF Core 10 with `Npgsql.EntityFrameworkCore.PostgreSQL` (Npgsql provider for .NET 10).
- OpenTelemetry .NET SDK with the Prometheus exporter (`OpenTelemetry`, `OpenTelemetry.Extensions.Hosting`, `OpenTelemetry.Exporter.Prometheus.AspNetCore`).
- Container images: `postgres`, `prom/prometheus`, `grafana/grafana`.

General rule: pick latest stable versions.

## Risks / Trade-offs

- **Single instance.** Long polling with a local offset ([c0001-poll-and-log](../c0001-poll-and-log/design.md)) already limits the ingest side to one instance. The store supports concurrent claim workers, but ingest stays single-instance until offset state moves into shared storage. Acceptable — multi-instance is a non-goal.
- **A crashed worker strands its chat.** Its `chat_locks` row persists, blocking further claims of that chat, until a reclaim policy exists. `locked_at` is recorded so that policy can be built. Acceptable — no worker exists yet to crash.
- **Payload deserialization can fail if the application update type changes incompatibly.** → Evolve the type additively, keeping new fields optional so existing rows still read.
