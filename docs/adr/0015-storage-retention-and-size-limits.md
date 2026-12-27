# ADR 0015: Storage retention and size limits

- **Status:** Accepted
- **Date:** 2026-12-27

## Context

Every team shares one 2 GB database ([ADR 0006](0006-basic-sql-and-free-plan-limits.md)). Its size estimate covers check results, but calls hourly stats and incident snapshots "small" without giving them a retention, and limits on monitors count items rather than bytes. The space one account uses must have a known ceiling, and data nobody can reach should not be kept.

## Decision

### Retention

| Data | Kept |
|---|---|
| Check results | 30 days (unchanged) |
| Hourly stats | 31 days; the API serves at most 720 hours |
| Response snapshots of an incident | While it is open and until 30 days after it is resolved, and only for the 10 newest incidents of each monitor |
| Incidents (without snapshots) | The 100 newest of each monitor, which is the most the API can list. Open incidents are never deleted |

- The limits **by count** apply in the transaction that opens an incident, for that monitor only. They hold at every moment and need no scan of the whole table.
- The limits **by age** run in the worker's retention job. It prunes before the rollup, so a failed rollup cannot stop it.
- An incident whose snapshots were deleted keeps its dates, severity, error and acknowledgement. The API returns `null` snapshots, which the apps already support.

### Size

| Data | Limit |
|---|---|
| Response headers in a snapshot | 8 KiB of JSON; headers that don't fit are left out |
| Response body in a snapshot | 16 KiB (unchanged) |
| Error text of a check result | 120 characters; the incident keeps up to 1,000 |
| Monitor request headers | 16 KiB in total, names plus values |
| Monitor request body | 64 KiB in UTF-8 (was 65,536 characters) |

- Monitors already above a limit keep working. The limit applies the next time their headers or body are set.

### Alert

A metric alert emails the owner when the database reaches 60% of its maximum size.

## Consequences

- The response comparison of an old incident is lost after 30 days, or earlier for a monitor with more than 10 later incidents.
- A repeated failure shows a short error in the check history. The full text is in the incident.
- Check results are now the largest part of an account's space. If storage grows, the next lever is a shorter retention for them or the S0 tier, not more limits here.
