## 1. Project setup

- [ ] 1.1 Create a .NET 10 Worker Service project (Generic Host, `IHostedService`)
- [ ] 1.2 Add NuGet packages: `Telegram.Bot` 22.10.1, `Polly` 8.7.0 (latest stable)
- [ ] 1.3 Add `appsettings.json` with bot token, long-poll timeout (10s), and offset file path; bind to a typed options class

## 2. Connection

- [ ] 2.1 Register a `Telegram.Bot` client from the configured token
- [ ] 2.2 On startup, verify the token (`getMe`); fail startup with a clear reason if missing or rejected

## 3. Offset persistence

- [ ] 3.1 Read the last confirmed `update_id` from the offset file on startup (absent file = start fresh)
- [ ] 3.2 After handling each update, persist `update_id + 1` as the next offset

## 4. Receive loop

- [ ] 4.1 Implement the hosted service: call `getUpdates` in a loop with the persisted offset and 10s long-poll timeout, honoring the host's shutdown token
- [ ] 4.2 Wrap `getUpdates` in a Polly retry policy (exponential backoff + jitter) so transient API failures retry instead of terminating

## 5. Handle updates

- [ ] 5.1 For a text-message update, log chat, sender, text, and timestamp via `Microsoft.Extensions.Logging`
- [ ] 5.2 For a non-text update, advance the offset without logging message content

## 6. Verify

- [ ] 6.1 Run against a test group: confirm text messages are logged, non-text updates are skipped, and no update is logged twice
- [ ] 6.2 Restart mid-stream and confirm the loop resumes from the persisted offset without repeating handled updates
