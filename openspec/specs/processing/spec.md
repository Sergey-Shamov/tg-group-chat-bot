# processing Specification

## Purpose
Drives when a chat's pending updates are processed: a wake-driven loop claims eligible chats, defers a chat while it is too heated, and processes when the bot is addressed or the oldest update has waited past a cap. Processing itself is a log-only stage in this change, bounded by the claim's lease.
## Requirements
### Requirement: Drive processing from a wake-driven loop

The app SHALL run a loop that claims and processes eligible chats one after another for as long as claims succeed. When no chat is claimable, the loop SHALL wait until an update is ingested or the nearest deferral elapses, whichever is sooner, bounded by a configured safety timeout, then resume. The loop SHALL NOT poll on a fixed interval.

#### Scenario: Work is drained back-to-back

- **WHEN** several chats are eligible to be processed
- **THEN** the loop claims and processes them one after another without an idle wait between them

#### Scenario: Idle until woken

- **WHEN** no chat is claimable
- **THEN** the loop waits without repeatedly querying the store, and resumes when an update is ingested or a deferral elapses

#### Scenario: Deferral wakes the loop

- **WHEN** the only pending chat is deferred and no updates arrive
- **THEN** the loop resumes once the deferral elapses and processes that chat

### Requirement: Decide to process now or defer a claimed chat

For each claimed chat, the app SHALL decide from the chat's pending updates whether to process now or to defer. The app SHALL process now when the bot is addressed by a pending update, or when the oldest pending update has waited longer than the configured maximum. Otherwise, when the chat is too active — the average gap between recent messages is below the configured minimum — the app SHALL defer the chat by a configured delay and release it, leaving its updates. Otherwise the app SHALL process now.

#### Scenario: Addressed processes immediately

- **WHEN** a pending update addresses the bot
- **THEN** the chat is processed now, whether or not it is too active

#### Scenario: Too-active chat is deferred

- **WHEN** no pending update addresses the bot, the oldest pending update is within the maximum wait, and the average gap between recent messages is below the minimum
- **THEN** the chat is deferred by the configured delay and released with its updates kept, and is not processed in this claim

#### Scenario: Cap overrides a busy chat

- **WHEN** the oldest pending update has waited longer than the maximum
- **THEN** the chat is processed now, whether or not it is too active

#### Scenario: Calm chat is processed

- **WHEN** no pending update addresses the bot and the chat is not too active
- **THEN** the chat is processed now

#### Scenario: Lone message after silence is deferred

- **WHEN** a single pending update arrives after the chat has been silent, it does not address the bot, and it is within the maximum wait
- **THEN** the chat is deferred by the configured delay rather than processed immediately

### Requirement: Detect that the bot is addressed

The app SHALL treat a chat as addressing the bot when a pending update's message text references the bot's username.

#### Scenario: Username referenced

- **WHEN** a pending update's text references the bot's username
- **THEN** the chat is treated as addressing the bot

#### Scenario: Not addressed

- **WHEN** no pending update references the bot's username
- **THEN** the chat is not treated as addressing the bot

### Requirement: Bound a claim by its lease

The app SHALL process each claimed chat under a deadline shorter than the lock timeout by a configured margin. When the deadline elapses before processing finishes, the app SHALL stop that claim's work and SHALL NOT complete or defer it, so it makes no change to the store after its lease has expired. The margin SHALL ensure a claim that finishes within the deadline completes and releases before its lease expires.

#### Scenario: Work stops at the deadline

- **WHEN** processing a claimed chat reaches the deadline (lock timeout minus the margin) before finishing
- **THEN** the app stops that claim's work and makes no store change for it, leaving its lock to expire and its updates in place

#### Scenario: Within the deadline completes normally

- **WHEN** processing a claimed chat finishes before the deadline
- **THEN** the claim is completed or deferred as decided

### Requirement: Agent processing stage

When a chat is processed, the app SHALL invoke the agent with the chat's claimed updates and its restored ongoing context. On a decision to reply, the app SHALL enqueue the reply to the outbox and complete the claim recording that reply as the turn's bot reply. On a decision to stay silent, the app SHALL complete the claim with no bot reply. A completed turn SHALL persist the updated ongoing context for the chat. When the agent cannot complete the turn — its LLM call failed or timed out — the app SHALL defer the chat and leave its updates, completing nothing and persisting no context.

#### Scenario: Reply is routed and the claim completed

- **WHEN** a chat is processed and the agent decides to reply
- **THEN** the reply is enqueued to the outbox, and the claim is completed recording the reply as the turn's bot reply and persisting the updated context

#### Scenario: Silence completes the claim

- **WHEN** a chat is processed and the agent decides to stay silent
- **THEN** no message is enqueued, and the claim is completed with no bot reply, persisting the updated context

#### Scenario: Provider failure defers the chat

- **WHEN** the agent's call fails or times out for a processed chat
- **THEN** no message is enqueued, the claim is not completed, and the chat is deferred with its updates kept for a later retry

