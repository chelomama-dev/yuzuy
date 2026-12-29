# Yuzuy

API and website monitoring for developers and small teams: a .NET 10 API and check worker on Azure, a Flutter app (Android first), a React SPA (`app.getyuzuy.com`) and an Astro landing (`getyuzuy.com`). It is **live in production**, and Android 1.0.0 is on Google Play.

This file holds only what the code doesn't tell you. `CLAUDE.md` imports it. Product scope is in `PRODUCT.md`, what comes next in `docs/roadmap.md`, decisions in `docs/adr/`, and Azure and deploys in `infra/README.md`.

## Checks

Run the ones for what you touched before committing.

| Area | Commands |
|---|---|
| Backend (root) | `dotnet build`, `dotnet test`. `tests/Yuzuy.Api.Tests` needs Docker running (Testcontainers). One class: `dotnet test tests/Yuzuy.UnitTests --filter AssertionEvaluatorTests` |
| App (`mobile/`) | `dart run build_runner build --delete-conflicting-outputs`, `flutter analyze --fatal-infos`, `flutter test` |
| Web (`web/`) | `npm run check`, `npm run test`, `npm run build` |
| Landing (`landing/`) | `npm run check`, `npm run build` |

`aspire run` starts the full local stack. `flutter run --dart-define=DEMO=true` runs the app without a backend.

## How to work

- Do the work yourself in this session, including tasks that span backend, web and app. Use subagents only when the owner asks for them.
- **Contract first:** an endpoint or payload change starts in `docs/api.md`, with a changelog entry. People run older versions of the app from Google Play, so the API must keep working for them.
- A decision that is hard to undo gets an ADR in `docs/adr/`.
- Git, PRs and merges follow the `github-flow` skill.
- Code, comments, commits and docs are in English. Every UI string exists in English and Spanish (ADR 0010).
- A new NuGet, pub or npm package needs a reason in the PR. Check current docs before pinning a Microsoft or Azure version.

## Security rules

- **The repo is public.** No secrets, tenant or client IDs, or personal data in git. Local values live in `dotnet user-secrets` and gitignored files, production ones in Key Vault. A security problem that isn't fixed yet never goes in an issue, a PR or `docs/`.
- **Teams are the tenants:** every team resource lives under `/api/teams/{teamId}/...`, checks membership first and filters every query by `TeamId`. Non-members get `404`, never `403`.
- **SSRF:** outbound checks validate every resolved IP in `SocketsHttpHandler.ConnectCallback`, redirects included (ADR 0004).
- Monitor headers and bodies are encrypted at rest and never appear in listings or logs.
- **Cost is a constraint:** the database is Azure SQL Basic (5 DTU, 2 GB). Anything users can create or trigger needs a limit (ADRs 0006, 0012, 0013, 0015).

## Gotchas

- Merging to `main` deploys the web and the landing, but **not** the API or the worker: see "Deploy a new version" in `infra/README.md`.
- An app feature that needs a new endpoint can't be released on Play until that API version is in production.
- `version:` in `mobile/pubspec.yaml` and `AppConfig.appVersion` change together; a test fails otherwise.
- A new web path that should open the app needs both `mobile/lib/core/routing/web_links.dart` and the intent filter in `AndroidManifest.xml`.
- For API calls the app uses `dio` and `json_serializable`; `*.g.dart` files aren't committed.
- Run the `play-policy-insights` skill before a Play release, and when touching permissions, authentication, push or data collection.

## Ask the owner first

- Azure or Entra changes, anything that costs money, and production deploys.
- Secrets, signing keys, GitHub settings and environments.
- Product scope, roadmap order, or changing an accepted ADR.
- Anything that publishes: store releases, tags.
