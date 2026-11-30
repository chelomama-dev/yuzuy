# ADR 0002: Teams Are the Tenants

- **Status:** Accepted
- **Date:** 2026-11-30

## Context

Developers often monitor APIs across multiple contexts (work team, personal/indie projects, client systems) and need shared incident visibility and alerting.

## Decision

- `Team` is the primary tenant boundary. Every operational resource (`Projects`, `Monitors`, `Incidents`, `AlertChannels`, `RemediationActions`) carries a `TeamId`.
- All team-scoped routes live explicitly under `/api/teams/{teamId}/...`. The API never infers a team from the caller.
- An endpoint filter resolves membership in `{teamId}` before any handler executes. **Non-members always receive `404 Not Found` (never `403 Forbidden`)** to prevent team ID probing.
- Roles are `Admin` and `Member`. A team always retains at least one `Admin`; when the last member leaves, the team and its data are deleted.
- Invitations are stored as `TeamInvitations` keyed uniquely by `(TeamId, Email)` (trimmed, lowercase) with a 7-day expiry and no secret token—verified via the caller's Entra email claim on `GET /api/me`.
- Integration tests in `Yuzuy.Api.Tests` explicitly assert cross-team isolation.

## Consequences

- Uniform, auditable authorization boundary across every endpoint and query.
- Solo developers still use a personal team seamlessly without a separate single-user code path.
