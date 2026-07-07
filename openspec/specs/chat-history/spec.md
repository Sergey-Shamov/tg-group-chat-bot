# chat-history Specification

## Purpose
Records each processed turn's messages — members' and, later, the bot's, each tagged by sender — durably in a per-chat, time-ordered tier written atomically on completion, and stores a per-chat ongoing context that is overwritten each turn.

## Requirements
### Requirement: Record a processed turn as a history entry

The system SHALL record each processed turn as one durable history entry, keyed by its chat id and stamped with the turn's completion time. An entry SHALL hold the turn's messages together, each identifying its sender so a member message is distinguishable from the bot's own. In this change a turn carries only member messages; the entry's shape SHALL allow the bot's reply to be included once the agent produces one.

#### Scenario: A completed turn's messages are recorded

- **WHEN** a processing turn completes with member messages
- **THEN** a history entry for that chat holds those messages with their senders, stamped with the completion time

#### Scenario: Sender is distinguishable

- **WHEN** a history entry is recorded
- **THEN** each message in it identifies whether it came from a member or the bot

### Requirement: Retain history in a time-ordered per-chat tier

The system SHALL retain history entries keyed by chat id and ordered by time, so a chat's recent turns can be retrieved by time frame. History entries SHALL be durable and SHALL NOT be removed when the turn's pending updates are removed.

#### Scenario: Entries retained after updates are removed

- **WHEN** a turn completes and its pending updates are removed
- **THEN** the turn's history entry remains and is retained under its chat id, ordered by its time

### Requirement: Store a per-chat ongoing context

The system SHALL store one ongoing context per chat, which can be read and overwritten. Overwriting SHALL replace the chat's context; no prior versions are kept.

#### Scenario: Context overwritten

- **WHEN** a chat's context is written
- **THEN** reading that chat's context returns the last written value

#### Scenario: Context absent

- **WHEN** a chat has never had its context written
- **THEN** reading that chat's context returns nothing
