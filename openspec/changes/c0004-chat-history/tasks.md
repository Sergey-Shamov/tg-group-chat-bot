## 1. History and context schema

- [x] 1.1 Add a `chat_history` entity (id, chat_id, timestamp, messages) with the turn's messages stored as a `jsonb` owned-entity collection (`ToJson()`), indexed by `(chat_id, timestamp)`
- [x] 1.2 Define the history message shape: sender kind (member or bot), sender id/username, text, timestamp — populated from the claimed batch's updates
- [x] 1.3 Add a `chat_context` entity (chat_id primary key, updated_at, content)
- [x] 1.4 Add the DbSets to the context and an EF Core migration for both tables

## 2. Write history on completion

- [x] 2.1 Extend the store's completion contract to accept the turn's messages (from the batch) and an optional bot reply (always null in this change)
- [x] 2.2 In `CompleteAsync`, write the history entry, delete the claimed updates, and release the chat in one transaction
- [x] 2.3 Have the log-only stage pass the turn's messages (no bot reply) when completing
- [x] 2.4 Unit-test: completing writes a history entry with the turn's member messages; the entry survives update removal; write and delete are atomic (a failure leaves neither applied)

## 3. Context store

- [x] 3.1 Define the context store contract in `Gcb.Core` (read a chat's context, overwrite it)
- [x] 3.2 Implement it: overwrite replaces the row; read returns the last value or nothing
- [x] 3.3 Unit-test: overwrite then read returns the value; read of an unwritten chat returns nothing

## 4. Verify end to end

- [x] 4.1 Against the container Postgres, process a turn and confirm a `chat_history` entry is written with the turn's messages while the updates are removed
- [x] 4.2 Confirm writing and reading a chat's context round-trips
