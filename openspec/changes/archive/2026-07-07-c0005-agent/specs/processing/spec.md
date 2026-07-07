## REMOVED Requirements

### Requirement: Log-only processing stage

**Reason**: The stage no longer logs a placeholder — it runs the agent and acts on the decision. Replaced by the "Agent processing stage" requirement below.
**Migration**: None. Processing a chat now invokes the agent and routes its reply; the seams that were no-ops (agent, bot-response sending) are real or filled by the outbox's own later change.

## ADDED Requirements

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
