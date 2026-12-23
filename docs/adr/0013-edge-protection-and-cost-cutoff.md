# ADR 0013: Cloudflare in front of the API and an automatic cost cut-off

- **Status:** Accepted
- **Date:** 2026-12-23

## Context

Container Apps bills every request that reaches the API (about €0.36 per million in `francecentral`, 2 million a month free; Azure Retail Prices API, 2026-12-23), plus CPU, memory and egress. Azure budgets only send notifications, and pay-as-you-go subscriptions have no spending limit. Yuzuy earns nothing yet, so an open-ended bill is a worse outcome than some hours of downtime.

## Decision

### Cloudflare proxies `api.getyuzuy.com`
- The DNS record is proxied, so DDoS protection, the free managed WAF ruleset and one rate limiting rule per IP address run before a request reaches Azure.
- The API's ingress accepts only [Cloudflare's IPv4 ranges](https://www.cloudflare.com/ips/) (`restrictApiToCloudflare`), so the generated `azurecontainerapps.io` name can't be used to go around it.
- Container Apps managed certificates need the CNAME to point straight at the app, also to renew. The API therefore uses a **Cloudflare Origin CA certificate**, with Cloudflare in *Full (strict)* mode.

### The API stops itself when traffic is not normal
- Metric alerts call a Logic App that stops `yuzuy-api`:

  | Trigger | Default | Why |
  |---|---|---|
  | Requests in 15 minutes | 30,000 | A flood. The busiest 5 minutes of the first two weeks had 278 |
  | Requests in 24 hours | 500,000 | A slow attack; worth about €0.18 a day |
  | Resource group spend | 150% of the monthly budget | Anything else. Cost data arrives hours late, so this is the last line |

- The Logic App's managed identity has a custom role with a single permission, `Microsoft.App/containerApps/stop/action`, on that one app.
- **Only a person starts the API again**, after looking at what happened. `yuzuy-worker` keeps running, so checks and alerts continue.
- `yuzuy-api` scales to at most 2 replicas (was 3).

## Alternatives considered

- **Azure Front Door with WAF, or Application Gateway:** a fixed monthly price several times Yuzuy's whole budget.
- **A private network for SQL and Key Vault:** a custom virtual network adds billed public IPs and a load balancer. They stay reachable over the network and protected by Entra-only authentication and Managed Identity.
- **Setting `maxReplicas` alone:** caps CPU, but not billed requests or egress.

## Consequences

- An attacker who gets past Cloudflare can take the API down by triggering the cut-off. That is accepted: downtime over an open bill.
- The thresholds must grow with real traffic; review them before any launch.
- Alerts are evaluated about once a minute, so some minutes of a flood are still billed.
- The Cloudflare IP ranges are copied into `infra/main.bicep` and must be updated if Cloudflare changes them.
- The daily alert stays fired until its 24-hour window clears, so it does not stop the API twice in that time; the 15-minute one still can.
