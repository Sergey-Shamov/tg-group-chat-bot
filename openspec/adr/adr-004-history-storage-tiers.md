# ADR-004: Chat history in a hot Postgres tier, cold file archival deferred

## Status

Accepted

## Context

Processing removes a chat's updates when a turn completes, so to recall what was said the bot must record each turn before its updates are discarded. Two access patterns are foreseen: retrieving recent turns by time frame (needed once a consumer reads history) and full-text/semantic search over all history (a later capability). Message value decays with age — recent turns are read often; old ones rarely, until search exists. Postgres, EF Core, and a container database are already in use ([c0002](../changes/archive/2026-07-05-c0002-persist-and-observe/design.md)).

- **One store for everything, in Postgres, forever** — rejected. Postgres suits the hot window but is a poor home for cold data kept indefinitely: index and vacuum cost accrue on rows almost never read.
- **Files/object storage as the primary store now** — rejected. Retrieving the hot window by time frame wants an indexed range query, not a scan over files.
- **Elasticsearch or a vector DB now** — rejected. New infrastructure and an ingest pipeline for search, an explicit later non-goal; the wrong tool for time-frame retrieval.

## Decision

We will store chat history in two tiers, building only the hot tier now.

The **hot tier** is a Postgres table, one row per completed turn, holding the turn's messages as a `jsonb` collection, indexed by `(chat_id, timestamp)`. The entry is written inside the completion transaction that removes the turn's updates, so recording a turn and discarding its updates succeed or fail together. It reuses the existing stack and serves the eventual "recent turns for this chat" read with an indexed range query.

The **cold tier** — aged entries flushed to files after a cool-off and dropped from the hot table — is the intended shape but deferred. Nothing reads cold data yet; the hot tier alone serves every current need, and building the flush job now would be infrastructure for a non-goal. The hot table is tier one of a two-tier design, not the permanent whole.

Full-text search, when it arrives, is served by a GIN index on the hot tier or by an export from the cold tier — a later change, not a rewrite of this one.

## Consequences

**Positive:**
- Recording a turn is atomic with removing its updates; a crash cannot lose the record.
- The eventual time-frame read is an indexed range query on the stack already in use, with no new infrastructure.
- The two-tier direction is recorded, so the hot table is not mistaken for the final design, and search stays an additive future change.

**Negative:**
- The hot table grows unbounded until the cold tier is built; acceptable at current volume, reclaimed later.
- A future cold tier adds a flush job and a second medium, with its own read path for old entries.
- A read spanning the hot/cold boundary (once cold exists) must consult both.
