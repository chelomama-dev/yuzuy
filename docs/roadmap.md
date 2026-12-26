# Roadmap — Yuzuy

## Phase 0 — Foundation & Documentation (in progress)
- [x] `AGENTS.md`, `CLAUDE.md`, `GEMINI.md`, repo skills (`github-flow`, `yuzuy-team`), and `.claude/settings.json`
- [x] Core docs (`README.md`, `PRODUCT.md`, `docs/roadmap.md`, `docs/api.md`, ADRs `0001`–`0006`)
- [x] `.NET 10` solution skeleton (`Yuzuy.slnx`, `src/`, `tests/`, `Directory.Build.props`, `global.json`, `dotnet-tools.json`)
- [x] Flutter app skeleton (`mobile/`, `dev.chelomama.yuzuy`, `DEMO=true` mode)
- [x] CI/CD workflows (`.github/workflows/ci.yml`, `.github/actions/android-ndk/`, `.github/dependabot.yml`)
- [x] Create public GitHub repo `chelomama-dev/yuzuy` and configure `protect-main` ruleset
- [ ] Create Entra External ID tenant (`yuzuy`) and optional domain setup (`getyuzuy.com`)

## Phase 1 — MVP End-to-End
- [x] Auth with Entra External ID (and `X-Dev-User-*` local dev fallback), `GET /api/me`, FCM device registration
- [x] Teams, members, roles (`Admin` / `Member`), email-verified invitations (7-day expiry), strict `TeamId` isolation (`404` for non-members)
- [x] Projects, monitors, and assertions CRUD with encrypted sensitive headers/bodies at rest
- [x] `Yuzuy.Worker`: `READPAST` SQL Server scheduler, instrumented `SocketsHttpHandler` (DNS/TCP/TLS/TTFB + SSL cert + SSRF guard), assertion evaluator, confirmation retries
- [x] Incidents with diff snapshots, acknowledgement, nightly rollup/retention (`MonitorHourlyStats`), and FCM alert dispatcher
- [x] Azure infrastructure (`infra/main.bicep`, `infra/scripts/bootstrap-entra-apps.sh`)
- [x] Flutter MVP screens: Teams & Invitations, Team Dashboard, Create/Edit Monitor (with cURL importer), Monitor Detail (timings + SSL + local check), Incident Detail (diff + acknowledge), Settings
- [x] Web App SPA (`web/`, `app.getyuzuy.com`, ADR 0007): Entra External ID auth + demo mode, Team Dashboard, Monitors CRUD + cURL importer, Monitor Detail (timings + hourly stats + SSL), Incidents side-by-side diff + acknowledge, Teams/Projects/Invitations, and Account Settings
- [x] Static landing & Google Play legal pages (`landing/`, `getyuzuy.com`) and Azure observability panel + Resource-Group-scoped budget (`infra/observability.bicep`)

## Phase 2 — Developer Differentiators
- [ ] Chained multi-step checks (authenticate + extract token via JSONPath/header + call protected endpoint)
- [ ] Passive Heartbeats / Cron monitors (`POST /hb/{token}`)
- [ ] Manual remediation webhooks per monitor (e.g., redeploy via Azure/GitHub Actions)
- [ ] Email alerts per team member with ACS Email, on by default with one-click unsubscribe ([ADR 0009](adr/0009-email-alerts-with-acs.md))
- [ ] External team alert channels (Discord, Slack, Telegram, generic webhooks)
- [ ] Native home screen widgets

## Phase 3 — Scale & Public Web (`getyuzuy.com`)
- [ ] Multi-region check workers in Azure coordinated via Azure Service Bus
- [ ] OpenAPI / Swagger import and automatic JSON schema drift detection
- [ ] Optional public team status pages on `getyuzuy.com`
- [x] Google Play publication (1.0.0, December 2026)
- [ ] Apple App Store publication (audited with an iOS compliance skill)

## Explicit non-goals (for now)
- Full browser/Playwright synthetic scripting (HTTP/TLS/JSON assertions first)
- Log aggregation, APM tracing, or infrastructure metrics (CPU/RAM agents)
- Paid billing / subscriptions until MVP validation is complete
