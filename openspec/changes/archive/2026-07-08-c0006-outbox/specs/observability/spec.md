## ADDED Requirements

### Requirement: Count skipped sends

The app SHALL expose a counter of replies skipped — replies dropped without being delivered and not retried — incremented once per skipped reply, so undelivered replies are visible without reading logs.

#### Scenario: Reply skipped

- **WHEN** a reply is dropped as permanently undeliverable
- **THEN** the skipped-sends counter increases by one

#### Scenario: Retried send not counted

- **WHEN** a send fails transiently and the reply is retried
- **THEN** the skipped-sends counter does not change

## MODIFIED Requirements

### Requirement: Expose counters for collection

The app SHALL expose its counters over OpenTelemetry so an external system can collect and aggregate them.

#### Scenario: Counters collected

- **WHEN** a metrics collector reads from the app
- **THEN** it obtains the current values of the updates-received, polling-cycles, polling-errors, and skipped-sends counters
