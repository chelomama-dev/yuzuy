# ADR 0012: Limits per account, per team and per request rate

- **Status:** Accepted
- **Date:** 2026-12-23

## Context

[ADR 0006](0006-basic-sql-and-free-plan-limits.md) limits monitors per team and on-demand checks per user, to fit a 5 DTU, 2 GB database at a fixed price. Those limits assume people use the app as intended. An abusive account can multiply them by creating more teams, or keep the database busy with ordinary requests.

The limits must hold against requests sent in parallel on purpose, not only against someone clicking twice.

## Decision

### Limits on what an account can create

| Limit | Value | Applies to |
|---|---|---|
| Teams per user, whatever the role | 5 | Creating a team and accepting an invitation |
| Members plus open invitations per team | 20 | Inviting |
| Projects per team | 20 | Creating a project |
| Monitors per team | 20 (unchanged, ADR 0006) | Creating a monitor |

- Teams count by **membership**, not by who created them. Every team has at least one member, so there are never more than five teams per account, even if accounts pass teams to each other.
- The member limit also bounds how many push notifications and emails one incident sends.
- Beyond a limit the API answers `409 Conflict` with a localized `detail`, like the monitor limit.
- Anyone already over a limit keeps what they have and cannot add more.
- Each check and its insert run in one transaction holding a SQL Server application lock (`sp_getapplock`) for that user or team, so parallel requests cannot pass the same count. This also closes the race ADR 0006 accepted for monitors.

### Request rate per user

- ASP.NET Core rate limiting, keyed by the user's Entra object ID: a token bucket with a burst of **60** requests, refilled at **2 per second**, and at most **10** requests in progress at once.
- Beyond it the API answers `429 Too Many Requests` with `Retry-After` and a localized `detail`, before any database query.
- It is in memory, so each API replica counts on its own. That is enough to protect the database; exact counting, as for on-demand checks, stays in SQL.
- Requests without a valid token are not counted here: they get `401` without reaching the database. Limits by IP address belong at the network edge, not in the API.
- Request bodies are limited to **1 MB** (the largest valid monitor is well under it).

## Consequences

- An account can have at most 100 active monitors, about 0.33 checks per second.
- The limits are constants in `FreePlanLimits`, and further levers for paid plans.
- A user in five teams must leave one before accepting another invitation.
- The apps already show the `detail` of `409` and `429` responses, so they need no change.

## Amendment (2026-12-27): cost of a check and of its notifications

All teams share one small worker, so the work of one check and its notifications needs a ceiling too.

| Limit | Value |
|---|---|
| Descendant segments (`..`) in a JSONPath | 1 (was 2) |
| `@` in a JSONPath | 4 |
| JSON values in a response evaluated with JSONPath | 20,000 |
| Time for all the JSONPath assertions of a check | 2 seconds |
| Push devices per user | 10, the most recently registered |
| Time to send the notifications of one alert | 15 seconds, 10 at a time |

- An evaluation can't be cancelled once started, so its cost is limited beforehand by the expression and the size of the document. The time limit applies between assertions and between matches. With one `..` a value matches at most once.
- The values come from measuring JsonPath.Net 2.2.0: the cost grows with the number of values, their depth and the number of `@`.
- No production monitor used an expression that is no longer accepted (checked 2026-12-27).
- The devices over the limit are removed instead of rejecting the new one: a phone that reinstalls the app must always be able to register.
- Notifications that don't go out within the time limit are not retried. The alert email is still sent.
