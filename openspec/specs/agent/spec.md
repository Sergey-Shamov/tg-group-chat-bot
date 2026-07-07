# agent Specification

## Purpose
TBD - created by archiving change c0005-agent. Update Purpose after archive.
## Requirements
### Requirement: Decide to participate or stay silent

The agent SHALL take a chat's claimed updates and its restored ongoing context and decide, via an LLM, whether to reply and, when replying, produce the reply text. The agent participates as a conversation partner: it may stay silent. The decision SHALL be a strict-JSON structure carrying a reply flag and the reply text. Output that does not conform, or that cannot be obtained, SHALL be treated as a decision to stay silent.

#### Scenario: Decides to reply

- **WHEN** the agent considers a chat's updates and context and chooses to participate
- **THEN** it returns a decision to reply carrying the reply text

#### Scenario: Decides to stay silent

- **WHEN** the agent considers a chat's updates and context and chooses to hold
- **THEN** it returns a decision not to reply and no text

#### Scenario: Malformed output stays silent

- **WHEN** the LLM output does not conform to the decision structure
- **THEN** the agent returns a decision to stay silent rather than failing the turn

### Requirement: Feed the agent the turn's text updates

The agent SHALL receive the turn's claimed text updates as a JSON array, each element carrying the message timestamp, sender username, and text. Non-text updates SHALL be excluded. When a turn has no text updates, the agent SHALL NOT be invoked.

#### Scenario: Text updates are supplied

- **WHEN** a turn's claimed updates include text messages
- **THEN** the agent receives a JSON array of those messages with their timestamps, usernames, and text

#### Scenario: Non-text updates are excluded

- **WHEN** a turn's claimed updates include updates that carry no text
- **THEN** those updates are not included in what the agent receives

#### Scenario: Nothing to consider

- **WHEN** a turn's claimed updates contain no text message
- **THEN** the agent is not invoked

### Requirement: Select the model's provider

The agent SHALL run the configured model against its provider, using that provider's OpenAI-compatible endpoint, API key, and required headers. Groq and OpenRouter SHALL both be selectable by configuration. The client SHALL run stateless, with no server-side conversation storage.

#### Scenario: Configured model routes to its provider

- **WHEN** a model belonging to a provider is configured
- **THEN** the agent's calls go to that provider's endpoint with that provider's key and headers

### Requirement: Carry ongoing context as a serialized session

The agent SHALL treat a chat's ongoing context as a serialized conversation session tagged with the model that produced it. Before a turn the agent SHALL restore the session from the stored context; after a turn it SHALL save the updated session as the chat's context. A restored session SHALL retain the agent's own prior replies, so a chat behaves as one continuous conversation across separate turns. When no context is stored, or the stored context was produced by a different model, or it cannot be restored, the agent SHALL start a fresh session and log a warning.

#### Scenario: Context continues across turns

- **WHEN** a chat with stored context under the configured model is processed
- **THEN** the agent restores the session, runs the turn on it, and saves the updated session, retaining earlier messages and its own prior replies

#### Scenario: Fresh session when none stored

- **WHEN** a chat has no stored context
- **THEN** the agent starts a fresh session for the turn

#### Scenario: Fresh session on model mismatch

- **WHEN** a chat's stored context was produced by a model other than the configured one, or cannot be restored
- **THEN** the agent starts a fresh session for the turn and logs a warning

### Requirement: Compact a session that grows past a threshold

When a session exceeds a configured size threshold, the agent SHALL compact it before saving by summarizing its oldest turns with a configured summarizer model, keeping recent turns intact.

#### Scenario: Oversized session is summarized

- **WHEN** a session exceeds the configured threshold at the end of a turn
- **THEN** its oldest turns are summarized into the session and recent turns are kept before it is saved

### Requirement: Report the turn's outcome

The agent SHALL report the turn's outcome to its caller: the decision, and the reply to record when replying. The agent SHALL NOT itself enqueue the reply or complete the claim. On a decision to stay silent, the reported outcome carries no reply.

#### Scenario: Reply is reported

- **WHEN** the agent decides to reply
- **THEN** it reports an outcome carrying the reply text as the turn's bot reply

#### Scenario: Silence reports no reply

- **WHEN** the agent decides to stay silent
- **THEN** it reports an outcome carrying no reply

### Requirement: Never crash the turn on a provider failure

A single agent call SHALL be bounded by a configured timeout within the processing deadline. When the call fails or times out, the agent SHALL report a not-completed outcome carrying no reply and SHALL NOT persist a partial session, so the chat is released for a later retry rather than having its updates consumed.

#### Scenario: Provider failure releases for retry

- **WHEN** the agent's LLM call fails or exceeds its timeout
- **THEN** it reports a not-completed outcome with no reply, the session is not saved, and the chat is deferred with its updates kept

