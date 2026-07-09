## ADDED Requirements

### Requirement: Send a message to a chat

The app SHALL send a text message to a chat through the Bot API, using the same connection it receives updates on.

#### Scenario: Message sent

- **WHEN** the app sends a text message to a chat it belongs to
- **THEN** the message is delivered to that chat through the Bot API
