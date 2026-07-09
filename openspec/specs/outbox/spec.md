# outbox Specification

## Purpose
TBD - created by archiving change c0006-outbox. Update Purpose after archive.
## Requirements
### Requirement: Enqueue a reply durably

The system SHALL persist an enqueued reply as a durable record holding its chat and text, so the reply survives a restart until it is sent. Enqueuing SHALL be independent of the processing turn: a failure to enqueue SHALL NOT block or re-run the turn.

#### Scenario: Reply is persisted on enqueue

- **WHEN** a reply is enqueued for a chat
- **THEN** a durable outbox record holding the chat and text exists and is available to the worker

#### Scenario: Enqueued reply survives a restart

- **WHEN** a reply is enqueued and the app restarts before it is sent
- **THEN** the reply is still queued and is sent after the restart

### Requirement: Deliver queued replies in order

The system SHALL send queued replies to their chats oldest first, one at a time, and SHALL delete a reply once it has been sent so it is not sent again under normal operation.

#### Scenario: Queued reply is sent and removed

- **WHEN** a reply is queued and can be delivered
- **THEN** it is sent to its chat and its outbox record is removed

#### Scenario: Order preserved

- **WHEN** several replies are queued for delivery
- **THEN** they are sent oldest first

### Requirement: Send as soon as a reply is queued

The system SHALL send a queued reply as soon as possible after it is enqueued, and SHALL wait without repeatedly querying the store when the queue is empty. Enqueuing a reply SHALL wake the worker; an idle wait SHALL be bounded by a configured safety timeout so a missed wake cannot stall delivery.

#### Scenario: Enqueue wakes delivery

- **WHEN** a reply is enqueued while the worker is idle
- **THEN** the worker wakes and sends it without waiting for a fixed poll interval

#### Scenario: Idle without busy polling

- **WHEN** the outbox is empty
- **THEN** the worker waits without repeatedly querying the store, bounded by the safety timeout

### Requirement: Retry a transient send failure

The system SHALL treat a transient send failure as recoverable: it SHALL keep the reply queued and retry it. When the Bot API reports a rate limit with a retry delay, the worker SHALL wait at least that delay before retrying.

#### Scenario: Transient failure is retried

- **WHEN** sending a queued reply fails transiently
- **THEN** the reply stays queued and is retried

#### Scenario: Rate limit delay is honored

- **WHEN** the Bot API rejects a send with a rate limit and a retry delay
- **THEN** the worker waits at least that delay before sending again

### Requirement: Drop a permanently undeliverable reply

The system SHALL treat a permanent send failure — one the Bot API will reject on every attempt, such as an unreachable chat — as terminal: it SHALL delete the reply and record that it was skipped, so one undeliverable reply does not block the replies queued behind it.

#### Scenario: Permanent failure drops the reply

- **WHEN** sending a queued reply fails permanently
- **THEN** the reply is deleted, the failure is recorded, and the next queued reply is sent

