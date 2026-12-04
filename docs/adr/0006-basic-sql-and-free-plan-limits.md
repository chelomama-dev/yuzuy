# ADR 0006: Azure SQL Basic and free-plan limits

- **Status:** Accepted
- **Date:** 2026-12-04

## Context

Yuzuy does not earn money yet, so the database has to cost a few euros a month until it does.

The plan so far was Azure SQL serverless on the free offer (100,000 vCore-seconds and 32 GB a month), relying on auto-pause. That does not work for a 24/7 check worker:

- Serverless only pauses after 15 minutes without any query, and every check writes its result. With one active monitor at any interval under 15 minutes, the database never pauses.
- Awake at the 0.5 vCore minimum, the monthly allowance runs out in about 2.3 days. Then the database either pauses until next month (checks stop) or bills the overage: about €217 a month in `francecentral` (0.5 vCore × €0.5945/vCore-hour × 730 h).

Polling less often does not change that: the checks themselves keep the database awake.

Prices checked on 2026-12-04 with the Azure Retail Prices API (`francecentral`, EUR):

| Option | Per month | Notes |
|---|---|---|
| Serverless, free offer, auto-pause when exhausted | €0 | Checks stop around day 3 |
| Serverless, overage billed | ≈ €217 | Too expensive |
| **Basic (5 DTU, 2 GB)** | **≈ €5.6** (€0.1832/day) | Fixed price, always on |
| Standard S0 (10 DTU, 250 GB) | ≈ €16.8 (€0.5515/day) | Next step up |
| Serverless free offer + check results moved to Table Storage | ≈ €0–1 | Weeks of work, two stores |

## Decision

- Run production on **Azure SQL Database Basic** (5 DTU, 2 GB). Same engine, EF Core model and Managed Identity auth; no serverless or free-offer settings. Scaling up to S0 is an online SKU change in Bicep.
- **Free-plan limits**, enforced by the API:
  - `intervalSeconds` is `300`–`86400` (five minutes minimum, default five minutes).
  - At most **20 monitors per team**, paused ones included.
- A migration moves existing monitors under five minutes to five minutes. Teams already over 20 keep their monitors but cannot create more.
- With a fixed-price database there is nothing to gain from long idle sleeps, so the worker's idle poll goes back to one minute and the worker runs with at least one replica.

## Consequences

- Storage: a check result takes about 150 bytes with its indexes and is kept 30 days, so a monitor at five minutes uses about 1.3 MB a month. 20 monitors per team leave the 2 GB comfortable for the closed beta; the hourly stats and incident snapshots are small next to it.
- 5 DTU is enough for the write rate these limits allow (one team at the cap does about 0.07 checks per second).
- Shorter intervals and more monitors become the levers for future paid plans. Lowering the floor later is a validator change; raising it after launch would have broken existing monitors, which is why it is set now.
- `check-now` is not limited yet. If someone abuses it, it is the next thing to rate-limit.
- If usage outgrows Basic, move to S0 before revisiting the architecture.
