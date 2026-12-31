# Product — Yuzuy

## Vision

**Yuzuy** (`getyuzuy.com`) gives developers and small engineering teams a fast, mobile-first way to monitor APIs and websites beyond basic `GET /health` pings—detecting contract regressions, slowdowns (`DEGRADED`), expiring SSL certificates, and real outages with actionable mobile diffs.

## Target users

- Solo developers and indie makers running APIs, SaaS backends, and side projects.
- Small engineering teams that want shared visibility over staging/production endpoints without heavy enterprise on-call suites.

## Core user journeys (MVP)

1. **Sign in & team setup:** sign in with email + password (Microsoft Entra External ID), create a team or accept pending email-verified team invitations from `GET /api/me`.
2. **Team dashboard:** glance at global team health, filter/group monitors by project, see 24h uptime and current latency, and pull to refresh.
3. **Create / edit a monitor:** configure HTTP method, URL, encrypted headers/body, interval, timeout, and combinable assertions (`StatusCode`, `JsonPath`, `Regex`, `Header`, `MaxLatencyMs`, `MinSslDays`)—or paste a `cURL` command to prefill.
4. **Inspect a monitor:** review recent check history, DNS/TCP/TLS/TTFB latency chart, SSL certificate expiry card, and run an on-demand check (from Azure or locally from the device).
5. **Watch a job with a heartbeat:** for cron jobs, backups and pipelines without a URL, the job calls a secret ping URL when it finishes, and the team is alerted if it reports a failure or the ping doesn't arrive in time.
6. **Triage an incident:** open a push notification directly into the incident detail, inspect the exact failure reason and **Last OK vs. Failed** payload diff, and acknowledge it for the team.
7. **Work from the terminal:** create an access token for one team on the web, and use the `yuzuy` CLI in scripts, CI and AI agents to manage monitors, check them after a deploy and look into incidents.
8. **Alert the whole team at once:** an admin connects a Discord or Slack channel, or a signed webhook, and the team's alerts arrive there too.
9. **Personal & team settings:** manage push notifications, personal quiet hours, registered devices, and team membership/roles.

## Design principles

- **Mobile-first developer ergonomics:** high-signal technical data readable in seconds on a phone.
- **English and Spanish UI, English codebase:** the language starts from the device and can be changed in Settings.
- **Privacy & security by default:** public repo with zero committed secrets, encrypted monitor headers/bodies, strict `TeamId` isolation (`404` for non-members), and socket-level SSRF protection.
