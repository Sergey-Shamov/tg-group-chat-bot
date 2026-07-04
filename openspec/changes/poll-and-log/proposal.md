## Why

The bot needs a working connection to Telegram before any conversation behavior can exist: proof that it can receive chat updates. This change establishes that connection as the foundation the rest of the system extends. See [VISION.md](../../VISION.md) for the full picture.

## What Changes

- Introduce a .NET app that connects to a Telegram group via the Bot API and **polls** for updates.
- Log each received update.

## Capabilities

### New Capabilities

- `telegram-integration`: Connect to the Telegram Bot API and poll for updates in a loop, receiving message updates from a chat.

### Modified Capabilities

<!-- None; openspec/specs/ is empty. -->

## Impact

- **New codebase**: a .NET console/host app — the foundation the rest of the project extends.
- **External API**: Telegram Bot API (long polling `getUpdates`).
- **Config/secrets**: a bot token; a target chat the bot is a member of.
