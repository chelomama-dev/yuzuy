# AGENTS.md

Root instructions and context for every AI agent working on **Yuzuy**.
`CLAUDE.md` and `GEMINI.md` only import this file: **edit here, never there.**

> **Status:** Ready for Phase 0. Keep this file updated whenever a process, skill, or architectural rule changes.

---

## What Yuzuy is

**Yuzuy** (`getyuzuy.com`) is a mobile-first API and web monitoring application for developers and engineering teams, backed by a 24/7 .NET 10 backend and check worker on Microsoft Azure.

It goes beyond basic `GET /health` pings:
- **Contract assertions:** JSONPath payload validation, regex matching, header checks, and detection of empty responses or errors wrapped in `200 OK`.
- **Real latency breakdown:** phase-by-phase timings (**DNS, TCP, TLS, TTFB, Total**) and `DEGRADED` status before a full outage happens.
- **Automatic SSL/TLS monitoring:** direct certificate inspection with expiry alerts (14 / 7 / 1 days).
- **Mobile incident diffs:** side-by-side diff between the last `OK` response and the failed response.
- **Team-scoped monitoring:** monitors, projects, alerts, and incidents belong to teams (`Team` is the tenant), with email-verified invitations and incident acknowledgement.
- **Hybrid testing:** continuous 24/7 checks from Azure plus a **"Test from my device"** mode for private/staging endpoints behind VPN, Tailscale, or local networks.

### Project identifiers

| Item | Value |
|---|---|
| Product name | **Yuzuy** |
| Domain | `getyuzuy.com` |
| GitHub repo (public) | `chelomama-dev/yuzuy` |
| License | AGPL-3.0 (ADR 0014); don't call it self-hosted |
| Solution file | `Yuzuy.slnx` |
| Mobile package / bundle ID | `dev.chelomama.yuzuy` |
| OAuth redirect URI | `dev.chelomama.yuzuy://auth` |

---

## Tech stack & tools

### Backend & Check Worker (.NET 10 / C#)
- **Runtime & SDK:** .NET 10 (`global.json` pinned), `Directory.Build.props` with `packages.lock.json` and `NuGetAudit`.
- **Architecture:** Light Clean Architecture (`Domain` → `Application` → `Infrastructure` → `Api` / `Worker`), plain handlers (no MediatR).
- **HTTP API (`Yuzuy.Api`):** ASP.NET Core 10 Minimal APIs grouped by feature, RFC 7807 `ProblemDetails`, OpenAPI at `/openapi/v1.json` in Development.
- **Check Engine (`Yuzuy.Worker`):**
  - Instrumented `SocketsHttpHandler` (`ConnectCallback`) for DNS/TCP/TLS/TTFB timings, `X509Certificate2` inspection, and socket-level SSRF protection (blocking private, loopback, and Azure metadata IP ranges).
  - Assertions: `StatusCode`, `MaxLatencyMs`, `JsonPath` (`JsonPath.Net`), `Regex` (with timeout), `Header`, `MinSslDays`.
  - Anti-false-positive confirmation retries and concurrent SQL Server scheduling (`WITH (UPDLOCK, READPAST, ROWLOCK)`).
- **Database:** SQL Server / Azure SQL via **EF Core 10**. Sensitive monitor headers/bodies encrypted at rest (Data Protection / `AesGcm` backed by Azure Key Vault).
- **Local orchestration:** **.NET Aspire** (`Yuzuy.AppHost`) spinning up SQL Server, Azurite, API, and Worker together.
- **Observability:** `Yuzuy.ServiceDefaults` (OpenTelemetry, health checks, resilience).
- **Testing:** **xUnit** (`Yuzuy.UnitTests`) + **Testcontainers** with real SQL Server (`Yuzuy.Api.Tests`, self-signed test tokens, cross-team isolation tests).

### Cloud, Infrastructure & Auth (Microsoft Azure)
- **IaC:** **Bicep** (`infra/main.bicep`) provisioning Azure Container Apps (`yuzuy-api`, `yuzuy-worker`), Azure SQL (Basic DTU tier, ADR 0006), Azure Key Vault, and Azure Storage Queues.
- **User authentication:** **Microsoft Entra External ID (CIAM)** — dedicated `yuzuy` tenant with `signup-signin` flow using **email + password** with self-service password reset (ADR 0008; OTP refresh tokens only last 24 h). Bootstrapped via `infra/scripts/bootstrap-entra-apps.sh` (`yuzuy-api` + public client `yuzuy-android`).
  - Local dev fallback: in `Development` without `Entra` user-secrets, the API accepts `X-Dev-User-Id`, `X-Dev-User-Email`, and `X-Dev-User-Name` headers.
  - Store review (Google Play / App Store): an ordinary Entra email + password account with demo data, whose credentials live only in the store consoles (ADR 0005 superseded by ADR 0008).
- **Service-to-service auth:** **Azure Managed Identity** from Container Apps to Azure SQL, Key Vault, and Storage Queues (no connection-string passwords).
- **Push notifications:** **Firebase Cloud Messaging (FCM)** dispatched per team member (respecting individual quiet hours).

### Mobile App (Flutter)
- **Target:** Flutter (latest stable), **Android-first** while avoiding Android-only assumptions so iOS works cleanly too.
- **UI & Localization:** Material 3 (System / Light / Dark theme, stored on the device), English and Spanish UI (`gen-l10n` ARB files, starting from the device language; ADR 0010), UTC timestamps displayed in local time (`flutter_timezone`).
- **Core packages:** `flutter_riverpod` (state), `go_router` (navigation), `dio` (HTTP), `json_annotation` + `json_serializable` + `build_runner` (JSON, `*.g.dart` not committed), `flutter_appauth` + `flutter_secure_storage` (OIDC/PKCE behind an `Authenticator` interface), `fl_chart` (latency charts), `firebase_messaging` (push).
- **Configuration:** injected via `--dart-define` / `--dart-define-from-file=config/azure.json` (gitignored), plus `--dart-define=DEMO=true` for in-memory fake repositories matching `docs/api.md`.

### Multi-tenancy model
- **Teams are the tenants:** every team-scoped resource (`Projects`, `Monitors`, `Incidents`, `AlertChannels`, `RemediationActions`) has a `TeamId` and lives under `/api/teams/{teamId}/...`.
- Non-members always receive `404` (never `403`) to prevent probing team IDs.
- Roles: `Admin` and `Member`. Invitations are email-verified (`TeamInvitations`, 7-day expiry).

---

## Planned repository layout

```text
/
├── Yuzuy.slnx
├── Directory.Build.props
├── global.json
├── dotnet-tools.json
├── AGENTS.md                       # Shared agent instructions (source of truth)
├── CLAUDE.md / GEMINI.md           # Import @AGENTS.md
├── README.md / PRODUCT.md / DESIGN.md
├── docs/
│   ├── api.md                      # HTTP contract (contract-first)
│   ├── roadmap.md                  # Phases and explicit non-goals
│   └── adr/                        # Architecture Decision Records
├── src/
│   ├── Yuzuy.Domain/               # Teams, monitors, assertions, incidents (no deps)
│   ├── Yuzuy.Application/          # Use cases (plain handlers)
│   ├── Yuzuy.Infrastructure/       # EF Core 10, Key Vault, SocketsHttpHandler, FCM, jobs
│   ├── Yuzuy.Api/                  # Minimal APIs, ProblemDetails, OpenAPI
│   ├── Yuzuy.Worker/               # Scheduler, Check Engine, retention, Alert Dispatcher
│   ├── Yuzuy.AppHost/              # .NET Aspire local orchestration
│   └── Yuzuy.ServiceDefaults/      # OpenTelemetry, health checks, resilience
├── tests/
│   ├── Yuzuy.UnitTests/            # Domain, assertions, SSRF filter, cURL parser
│   └── Yuzuy.Api.Tests/            # Integration tests with Testcontainers SQL Server
├── infra/                          # Bicep templates and Entra bootstrap script
├── .github/workflows/              # CI/CD (backend, mobile, landing, web)
├── landing/                        # Astro static landing & legal pages (getyuzuy.com)
├── web/                            # React + TS + Vite SPA (app.getyuzuy.com)
└── mobile/                         # Flutter app (dev.chelomama.yuzuy)
    ├── config/azure.example.json
    ├── lib/
    │   ├── app/                    # app, router, theme
    │   ├── core/                   # config, auth, api_client, local_checker, curl_parser
    │   └── features/               # teams, dashboard, monitors, incidents, settings
    └── test/                       # Mirrors lib/
```

---

## Common commands

### Backend (from repo root)
- Run full local stack: `aspire run`
- Restore (CI locked mode): `dotnet restore --locked-mode`
- Build: `dotnet build`
- Test: `dotnet test`

### Mobile (from `mobile/`)
- Install dependencies: `flutter pub get`
- Code generation: `dart run build_runner build --delete-conflicting-outputs`
- Static analysis: `flutter analyze --fatal-infos`
- Tests: `flutter test`
- Run in demo mode: `flutter run --dart-define=DEMO=true`

---

## Rules

### Architecture & structure
- **Follow the agreed Clean Architecture strictly.**
  - Backend: `Yuzuy.Domain` has zero dependencies; `Yuzuy.Application` depends only on `Domain` (plain handlers, no MediatR); `Yuzuy.Infrastructure` implements `Application` interfaces; `Yuzuy.Api` and `Yuzuy.Worker` are thin hosts that only wire dependencies and endpoints/background services.
  - Mobile: feature-first (`lib/app/`, `lib/core/`, `lib/features/<feature>/{data,presentation}/`). Screens read Riverpod providers; providers call repositories; UI never calls `dio` directly.
- **Contract-first.** Any endpoint or payload change starts in `docs/api.md` (with a changelog entry) before changing the API or the Flutter app. Until the API ships an endpoint, the app develops against `DEMO=true` fake repositories shaped like `docs/api.md`.
- **Hard-to-undo decisions get an ADR** in `docs/adr/` (`NNNN-short-title.md`) before or alongside the code that implements them.

### Secrets, security & privacy
- **This repository is public — zero secrets in git.** Never commit keys, tokens, connection strings, tenant/client IDs, `google-services.json`, signing keystores, `mobile/config/azure.json`, `.env` files with real values, or real personal/production data.
- **Local vs. production secret storage:**
  - **Local:** store secrets only in `dotnet user-secrets`, gitignored local config (`mobile/config/azure.json`), and developer authentication via `az login` (or `X-Dev-User-*` headers in `Development` when `Entra` is not configured).
  - **Production:** store secrets in **Azure Key Vault** and GitHub environment variables/secrets; authenticate between Azure services with **Managed Identity** (no passwords in app settings).
- **SSRF protection on every outbound check:** `Yuzuy.Worker` must validate every resolved IP inside `SocketsHttpHandler.ConnectCallback` before opening a socket (blocking loopback, RFC 1918 private ranges, link-local, Azure IMDS `169.254.169.254`, and IPv6 local/ULA ranges), including across redirects.
- **Encrypt monitor secrets at rest:** sensitive headers (`Authorization`, `X-API-Key`, etc.) and bodies must be encrypted at rest (Key Vault-backed Data Protection / `AesGcm`) and never returned in plaintext in listings or written to logs.
- **Strict multi-tenancy (`TeamId`):** every team-scoped endpoint lives under `/api/teams/{teamId}/...`, verifies membership before doing anything, filters every query by `TeamId`, and returns `404` (never `403`) to non-members.

### Quality, dependencies & language
- **Evidence before "done":** everything touched must build and pass its tests before committing or reporting completion (`dotnet build` + `dotnet test`, `flutter analyze --fatal-infos` + `flutter test`).
- **No unmotivated dependencies:** justify any new NuGet or pub package (what it is and why) in the PR description.
- **Verify Azure/Microsoft versions:** before pinning or recommending a Microsoft/Azure SDK or service version, check current docs and note the date checked.
- **Languages:** code, comments, commits, docs, and ADRs are in **English**; UI text in the mobile and web apps is translated to **English and Spanish** (every new string goes into both; ADR 0010).

---

## Lanes & Git

| Lane | Paths |
|---|---|
| Backend & Worker | `src/`, `tests/`, `Yuzuy.slnx`, `Directory.Build.props` |
| Infra & CI/CD | `infra/`, `.github/` |
| Flutter app | `mobile/` |
| Web SPA | `web/` |
| Landing & legal site | `landing/` |
| Contract & Docs | `docs/`, `AGENTS.md`, `README.md`, `PRODUCT.md`, `DESIGN.md` |

- Stay in your lane; cross-lane changes go through `docs/api.md` first.
- Never commit directly to `main`: every change goes through a branch (`feat/`, `fix/`, `chore/`, `docs/`, `refactor/`), a PR, green `backend` + `frontend` CI checks, review, squash merge, and immediate branch/worktree cleanup (see `.claude/skills/github-flow/` and `.claude/skills/yuzuy-team/`).

---

## Skills

Skills live in two places: repo-local skills under `.claude/skills/` and installed global plugins/skills (`~/.claude/skills/`, `~/.agents/skills/`, and `.claude/settings.json`). Whenever a repo skill or `AGENTS.md` disagrees with a third-party skill, **`AGENTS.md` and the repo skills win.**

### Repo skills (`.claude/skills/`)
- **`github-flow`** (`.claude/skills/github-flow/`): end-to-end git & GitHub workflow (branches, commits, PRs, CI validation, squash merges, and mandatory branch/worktree cleanup via `cleanup.sh`).
- **`yuzuy-team`** (`.claude/skills/yuzuy-team/`): lead + subagent orchestration from roadmap item to merged PRs, parallel worktree slices, briefing templates, and owner-only boundaries.

### Skill discovery
- **`find-skills`** (and `skill-finder`): use whenever a task needs a specialized capability not yet installed (e.g., iOS App Store release/review compliance, Azure Bicep/Aspire helpers, or new tooling).

### Superpowers (`superpowers@claude-plugins-official`, enabled in `.claude/settings.json`)
Superpowers provides the engineering discipline (TDD, root-cause debugging, verification evidence, per-task review), with explicit limitations so it does not conflict with `github-flow` or `yuzuy-team`:
- **Use:** `brainstorming` and `writing-plans` for new roadmap items, `test-driven-development`, `systematic-debugging`, `verification-before-completion`, `requesting-code-review`, and `receiving-code-review`.
- **Orchestration:** `yuzuy-team` owns parallel cross-lane work (each slice in its own worktree). Inside a single slice with sequential dependent tasks, `subagent-driven-development` may run them one at a time.
- **Do NOT use:** `finishing-a-development-branch` or `using-git-worktrees` — git is managed exclusively by `github-flow` (no interactive menus, no local merges into `main`).
- **Skip for small work:** bug fixes, review findings, and small changes skip `brainstorming` and `writing-plans`.
- **Where working papers go:** temporary specs/plans live in `.superpowers/` (gitignored), never in `docs/`. Durable decisions go in `docs/api.md`, `docs/adr/`, or `docs/roadmap.md`.

### Frontend / Mobile UI design (`impeccable@impeccable`, enabled in `.claude/settings.json`)
- **`impeccable`:** use for visual direction, design tokens, `DESIGN.md`, layout polish, and visual reviews (`.impeccable/`) of the Flutter app.

### Dart & Flutter skills (global)
Use the installed official Dart & Flutter skills when working in `mobile/`:
- **Dart:** `dart-add-unit-test`, `dart-fix-runtime-errors`, `dart-generate-test-mocks`, `dart-resolve-package-conflicts`, `dart-run-static-analysis`, `dart-use-pattern-matching`.
- **Flutter:** `flutter-apply-architecture-best-practices`, `flutter-setup-declarative-routing`, `flutter-implement-json-serialization`, `flutter-setup-localization`, `flutter-build-responsive-layout`, `flutter-fix-layout-issues`, `flutter-add-widget-test`, `flutter-add-integration-test`, `flutter-add-widget-preview` (`flutter-use-http-package` only if `package:http` is ever used directly; API calls use `dio`).

### Store publishing & compliance (Google Play & iOS App Store)
- **`play-policy-insights`** (Google LLC, installed globally): run before Google Play releases and whenever touching permissions, authentication, FCM push notifications, or user data collection to audit Data Safety, Permissions & APIs Hygiene, and User Account/Identity compliance.
- **iOS App Store:** when preparing iOS publication, use `find-skills` to install an App Store Review Guidelines / iOS release compliance skill (none is installed locally yet) and run it alongside `play-policy-insights`.

