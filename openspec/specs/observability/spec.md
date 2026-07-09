# observability Specification

## Purpose
Exposes the bot's health as OpenTelemetry counters — updates received, polling cycles, and polling errors — for external collection and aggregation.
## Requirements
### Requirement: Count updates received

The app SHALL expose a counter of updates received from Telegram, incremented once per received update, so the total can be aggregated over any time window.

#### Scenario: Update received

- **WHEN** the app receives an update from Telegram
- **THEN** the updates-received counter increases by one

### Requirement: Count polling cycles

The app SHALL expose a counter of polling cycles, incremented once per completed cycle of fetching updates.

#### Scenario: Polling cycle completes

- **WHEN** a polling cycle completes
- **THEN** the polling-cycles counter increases by one

### Requirement: Count polling errors

The app SHALL expose a counter of polling errors, incremented once per failed attempt to fetch updates.

#### Scenario: Polling attempt fails

- **WHEN** an attempt to fetch updates fails
- **THEN** the polling-errors counter increases by one

### Requirement: Expose counters for collection

The app SHALL expose its counters over OpenTelemetry so an external system can collect and aggregate them.

#### Scenario: Counters collected

- **WHEN** a metrics collector reads from the app
- **THEN** it obtains the current values of the updates-received, polling-cycles, polling-errors, and skipped-sends counters

### Requirement: Count skipped sends

The app SHALL expose a counter of replies skipped — replies dropped without being delivered and not retried — incremented once per skipped reply, so undelivered replies are visible without reading logs.

#### Scenario: Reply skipped

- **WHEN** a reply is dropped as permanently undeliverable
- **THEN** the skipped-sends counter increases by one

#### Scenario: Retried send not counted

- **WHEN** a send fails transiently and the reply is retried
- **THEN** the skipped-sends counter does not change

