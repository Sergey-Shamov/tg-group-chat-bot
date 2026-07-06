## MODIFIED Requirements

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
