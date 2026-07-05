## Why

Polled updates are logged and discarded, so nothing downstream can act on them. The bot needs a durable place to hand updates off to processing, and visibility into how much it is ingesting and whether polling is healthy. See [VISION.md](../../VISION.md) for the full picture.

## What Changes

- Persist each polled update, keyed by chat id, into a store.
- Let a worker claim the pending updates for one chat id, exclusively, so no other worker touches that chat id while it works; on completion the claimed updates are removed and the chat id is released, leaving updates that arrived during the work.
- Emit three counters over OpenTelemetry: updates received, polling cycles, polling errors.
- Add a container stack, `tg-group-bot`, running the backing services the bot depends on (the store and a telemetry backend). The bot app itself runs from the host.

## Capabilities

### New Capabilities

- `message-store`: Persist polled updates by chat id and hand them to processing as per-chat-id work claims — claim the first available chat id exclusively, work, then remove the claimed updates and release.
- `observability`: Expose bot health as OpenTelemetry counters for updates received, polling cycles, and polling errors.

### Modified Capabilities

<!-- None; polling and logging are unchanged. -->

## Impact

- **Project structure**: split the single worker project into `Gcb.Core` (logic), `Gcb.Database` (EF Core store), and `Gcb.Api` (composition, startup, and the `/health` and `/metrics` endpoints).
- **New capability code**: a store for updates and its claim/complete flow; instrumentation on the polling loop.
- **Ingest path**: the poller writes each update to the store.
- **Infrastructure**: a container stack `tg-group-bot` for local backing services (store, telemetry backend).
- **Config**: connection to the store; telemetry export target.
