# message-store Specification

## Purpose
A durable per-chat-id work queue: polled updates are persisted, claimed one chat at a time exclusively for processing, then removed on completion.

## Requirements
### Requirement: Persist polled updates

The store SHALL durably persist each polled update, keyed by its chat id, so that a persisted update survives a restart until it is removed on completion.

#### Scenario: Update persisted

- **WHEN** a polled update is added to the store
- **THEN** it is durably recorded under its chat id and is available to a later claim

#### Scenario: Add to an already-claimed chat

- **WHEN** an update is added for a chat that is currently claimed
- **THEN** it is persisted under that chat id and is not part of the active claim's batch

### Requirement: Claim a chat's pending updates exclusively

The store SHALL let a worker claim the pending updates of one chat as a batch. A claim SHALL select the chat with the oldest pending update among chats that are not currently claimed, and SHALL make that chat exclusive to the claiming worker until the claim is completed.

#### Scenario: Claim returns the oldest-waiting chat's updates

- **WHEN** a worker claims and multiple chats have pending updates
- **THEN** the claim selects the chat whose oldest pending update is earliest and returns that chat's pending updates as the batch

#### Scenario: A claimed chat cannot be claimed again

- **WHEN** a chat is currently claimed and another worker claims
- **THEN** that chat is not selected, and the other worker claims a different unclaimed chat with pending updates or none

#### Scenario: Concurrent workers claim different chats

- **WHEN** multiple workers claim at the same time
- **THEN** no chat is claimed by more than one worker at a time

#### Scenario: Nothing to claim

- **WHEN** a worker claims and every chat with pending updates is already claimed, or none have pending updates
- **THEN** the claim returns no batch

### Requirement: Record when a chat is claimed

The store SHALL record the time each claim was taken and expose it, so a reader can determine how long a chat has been claimed.

#### Scenario: Claim time available

- **WHEN** a chat is claimed
- **THEN** the store records and exposes the time the claim was taken

### Requirement: Complete a claim

On completion of a claim, the store SHALL remove exactly the updates in the claimed batch and release the chat, leaving any updates that arrived for that chat after the claim was taken.

#### Scenario: Claimed updates removed, chat released

- **WHEN** a worker completes its claim
- **THEN** the updates in the batch are removed and the chat is no longer claimed

#### Scenario: Updates arriving during work are preserved

- **WHEN** updates are added for a chat while it is claimed, and the claim is then completed
- **THEN** those later updates remain in the store and are available to a subsequent claim of that chat

