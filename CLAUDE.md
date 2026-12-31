# Yuzuy

API and website monitoring for developers and small teams: a .NET 10 API and check worker on Azure, a Flutter app (Android first), a React SPA (`app.getyuzuy.com`), a native CLI (`cli/`) and an Astro landing (`getyuzuy.com`). It is **live in production**, and Android 1.0.0 is on Google Play.

This file holds only what the code doesn't tell you. Product scope is in `PRODUCT.md`; Azure and deploys are in `infra/README.md`.

## Checks

Run the ones for what you touched before committing.

| Area | Commands |
|---|---|
| Backend (root) | `dotnet build`, `dotnet test`. `tests/Yuzuy.Api.Tests` needs Docker running (Testcontainers). One class: `dotnet test tests/Yuzuy.UnitTests --filter AssertionEvaluatorTests` |
| CLI (`cli/`) | Its tests run with the backend's. Alone: `dotnet test cli/Yuzuy.Cli.Tests`. Update `cli/SKILL.md` with the commands |
| App (`mobile/`) | `dart run build_runner build --delete-conflicting-outputs`, `flutter analyze --fatal-infos`, `flutter test` |
| Web (`web/`) | `npm run check`, `npm run test`, `npm run build` |
| Landing (`landing/`) | `npm run check`, `npm run build` |

`aspire run` starts the full local stack. `flutter run --dart-define=DEMO=true` runs the app without a backend.

## How to work

- Do the work yourself in this session, including tasks that span backend, web and app. Use subagents only when the owner asks for them.
- An API change also updates its integration tests, the clients in `web/`, `mobile/` and `cli/`, and their demo data.
- **The API must keep working for app versions already on Google Play and for released CLIs.** The CLI's exit codes and `--json` output are a contract too. Adding a field is safe. Removing or renaming one, or returning `null` where it never was, is not (that is why `timeZone` is never `null`).
- Don't write design documents or plans in the repo. Explain a non-obvious decision in a comment next to the code or in the PR.
- Git, PRs and merges follow the `github-flow` skill.
- Code, comments, commits and docs are in English. Every UI string exists in English and Spanish, except in the CLI, which is only in English so that its output is the same for scripts and agents.
- A new NuGet, pub or npm package needs a reason in the PR. Check current docs before pinning a Microsoft or Azure version.

## Security rules

- **The repo is public.** No secrets, tenant or client IDs, or personal data in git. Local values live in `dotnet user-secrets` and gitignored files, production ones in Key Vault. A security problem that isn't fixed yet never goes in an issue or a PR.
- **Teams are the tenants:** every team resource lives under `/api/teams/{teamId}/...`, checks membership first and filters every query by `TeamId`. Non-members get `404`, never `403`.
- **Access tokens** (CLI, CI, agents) act for one member in one team. An endpoint rejects them unless it uses `TeamResourcePolicy`; never open accounts, members or tokens to them, and hide any credential from read-only ones.
- **SSRF:** outbound checks validate every resolved IP in `SocketsHttpHandler.ConnectCallback`, redirects included.
- Monitor headers and bodies are encrypted at rest and never appear in listings or logs.
- **Cost is a constraint:** the database is Azure SQL Basic (5 DTU, 2 GB). Anything users can create or trigger needs a limit, like those in `FreePlanLimits.cs`. Serverless SQL was rejected: the worker keeps it awake and it costs about €217 a month. The next step up is S0.

## Gotchas

- The worker runs in France and can't see the blocks Spanish operators apply during football matches. `blockedInSpainBy` comes from hayahora.futbol, run by volunteers; `getyuzuy.com` itself, behind Cloudflare, gets blocked too.
- Merging to `main` deploys the web and the landing, but **not** the API or the worker: see "Deploy a new version" in `infra/README.md`.
- An app feature that needs a new endpoint can't be released on Play until that API version is in production.
- `version:` in `mobile/pubspec.yaml` and `AppConfig.appVersion` change together; a test fails otherwise.
- A new web path that should open the app needs both `mobile/lib/core/routing/web_links.dart` and the intent filter in `AndroidManifest.xml`.
- For API calls the app uses `dio` and `json_serializable`; `*.g.dart` files aren't committed.
- Every AAB built for Play is kept in `~/yuzuy-releases/yuzuy-<version>.aab`, outside the repo (the fastlane lanes copy it there). `mobile/build` is disposable.
- The license is AGPL-3.0: dependencies must be compatible, and outside code contributions aren't merged. Don't call Yuzuy self-hosted.
- Run the `play-policy-insights` skill before a Play release, and when touching permissions, authentication, push or data collection.

## Ask the owner first

- Azure or Entra changes, anything that costs money, and production deploys.
- Secrets, signing keys, GitHub settings and environments.
- Product scope and roadmap order.
- Anything that publishes: store releases, tags.

## Roadmap

Delete an item when it ships.

**Next: developer features**
- Team alert channels: Discord, Slack and generic webhooks
- Multi-step checks: sign in, extract a token, call a protected endpoint
- MCP server, if the CLI gets used
- Manual remediation webhooks per monitor (for example, redeploy with GitHub Actions)

**Later**
- Local checks from the CLI, to see blocks from the user's own network
- Telegram alerts and home screen widgets
- App Store release
- Public status pages
- OpenAPI import and JSON schema drift detection
- Check workers in several regions, coordinated with Service Bus

**Not planned:** browser scripting, log aggregation or APM, CPU and memory agents, and paid plans until the product is validated.
