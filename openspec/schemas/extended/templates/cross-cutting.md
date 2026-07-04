# Cross-Cutting: <!-- concern name, e.g. Authentication, Rate Limits, Logging -->

<!-- Filename convention: openspec/cross-cutting/<concern>.md
     One file per concern. e.g. auth.md, rate-limits.md, idempotency.md,
     logging.md, api-contracts.md, consistency.md, error-handling.md.
     These are DURABLE rules that apply everywhere — not tied to any one change. -->

## Scope

<!-- One or two sentences: what this concern covers and where these rules bite.
     Which layers, services, or surfaces must obey them. -->

## Rules

<!-- Normative rules the whole codebase must follow. Use SHALL/MUST for hard
     requirements, SHOULD for strong defaults. Number them so they can be cited
     (e.g. "violates AUTH-3"). Keep each rule to a single enforceable statement. -->

1. The system SHALL <!-- rule -->.
2. Callers MUST <!-- rule -->.

## Rationale

<!-- Why these rules exist. The reasoning that makes them non-negotiable, so a
     future reader (or the AI) doesn't "simplify" them away without understanding
     the cost. Link related ADRs: see ADR-NNN. -->

## Exceptions

<!-- Documented, deliberate deviations — where a rule does NOT apply and why.
     If there are none, write "None." An undocumented exception is a bug. -->

None.
