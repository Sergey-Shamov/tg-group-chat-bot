# message-store Specification

## Purpose
A durable per-chat-id work queue: polled updates are persisted, claimed one chat at a time exclusively for processing, optionally deferred, then removed on completion.

## Requirements
### Requirement: Persist polled updates

The store SHALL durably persist each polled update, keyed by its chat id, so that a persisted update survives a restart until it is removed on completion. Persisting an update SHALL clear any deferral on its chat, making the chat eligible to be claimed at once.

#### Scenario: Update persisted

- **WHEN** a polled update is added to the store
- **THEN** it is durably recorded under its chat id and is available to a later claim

#### Scenario: Add to an already-claimed chat

- **WHEN** an update is added for a chat that is currently claimed
- **THEN** it is persisted under that chat id and is not part of the active claim's batch

#### Scenario: Add clears a deferral

- **WHEN** an update is added for a chat that is currently deferred
- **THEN** the chat's deferral is cleared and the chat is eligible to be claimed at once

### Requirement: Claim a chat's pending updates exclusively

The store SHALL let a worker claim the pending updates of one chat as a batch. A claim SHALL select the chat with the oldest pending update among chats that are not currently claimed and not currently deferred, and SHALL make that chat exclusive to the claiming worker until the claim is completed or deferred. A chat's claim SHALL be treated as a lease of a configured duration: a claim taken longer ago than that duration SHALL NOT keep the chat exclusive, so the chat is again eligible to be claimed.

#### Scenario: Claim returns the oldest-waiting eligible chat's updates

- **WHEN** a worker claims and multiple chats have pending updates
- **THEN** the claim selects the chat, among those not claimed and not deferred, whose oldest pending update is earliest, and returns that chat's pending updates as the batch

#### Scenario: A deferred chat is not claimed

- **WHEN** a chat is currently deferred and a worker claims
- **THEN** that chat is not selected while its deferral has not elapsed

#### Scenario: A claimed chat cannot be claimed again within its lease

- **WHEN** a chat is currently claimed within its lease and another worker claims
- **THEN** that chat is not selected, and the other worker claims a different eligible chat with pending updates or none

#### Scenario: A claim past its lease no longer excludes the chat

- **WHEN** a chat's claim was taken longer ago than the lease duration and a worker claims
- **THEN** that chat is again eligible and can be selected, without a separate reclaim step

#### Scenario: Concurrent workers claim different chats

- **WHEN** multiple workers claim at the same time
- **THEN** no chat is claimed by more than one worker at a time

#### Scenario: Nothing to claim

- **WHEN** a worker claims and every chat with pending updates is claimed or deferred, or none have pending updates
- **THEN** the claim returns no batch

### Requirement: Record when a chat is claimed

The store SHALL record the time each claim was taken and expose it, so a reader can determine how long a chat has been claimed.

#### Scenario: Claim time available

- **WHEN** a chat is claimed
- **THEN** the store records and exposes the time the claim was taken

### Requirement: Complete a claim

On completion of a claim, the store SHALL, in a single transaction: write a history entry recording the completed turn's messages, remove exactly the updates in the claimed batch, and release the chat — leaving any updates that arrived for that chat after the claim was taken. Recording the turn and removing its updates SHALL succeed or fail together.

#### Scenario: Claimed updates removed, chat released

- **WHEN** a worker completes its claim
- **THEN** the updates in the batch are removed and the chat is no longer claimed

#### Scenario: Turn recorded to history on completion

- **WHEN** a worker completes its claim
- **THEN** a history entry for that turn is durably recorded in the same transaction that removes the updates

#### Scenario: Updates arriving during work are preserved

- **WHEN** updates are added for a chat while it is claimed, and the claim is then completed
- **THEN** those later updates remain in the store and are available to a subsequent claim of that chat

### Requirement: Defer a claimed chat

The store SHALL let a worker defer a claimed chat until a given instant: the chat is released and its pending updates are left in place, and the chat SHALL NOT be claimed again until that instant has passed or an update clears the deferral.

#### Scenario: Deferred chat released with updates kept

- **WHEN** a worker defers its claimed chat until a future instant
- **THEN** the chat is no longer claimed, its pending updates remain in the store, and the chat is not claimed again before that instant unless an update clears the deferral

#### Scenario: Deferral elapses

- **WHEN** a chat's deferral instant has passed and the chat has pending updates
- **THEN** the chat is eligible to be claimed again

