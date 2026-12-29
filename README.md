# Yuzuy

**Yuzuy** is an open source API and website monitoring app for developers and small teams. It checks uptime, response content, latency and SSL certificates 24/7, and shows you on the web or on your phone what changed when something breaks.

**[Website](https://getyuzuy.com/en/)** · **[Open the web app](https://app.getyuzuy.com)** · **[Get it on Google Play](https://play.google.com/store/apps/details?id=dev.chelomama.yuzuy)**

**Yuzuy 1.0.0 for Android is out on Google Play** (December 2026). It uses the same account as the web app.

The hosted service is free: up to 20 monitors per team, checked every 5 minutes or less often.

## What makes Yuzuy different

- **Contract assertions:** validate JSON payloads (`JsonPath`), regexes, headers, and catch empty responses or errors hidden behind `200 OK`.
- **Real latency breakdown:** phase-by-phase timings (**DNS, TCP, TLS, TTFB, Total**) and `DEGRADED` status before a full outage.
- **Automatic SSL/TLS monitoring:** inspect certificates directly and alert before expiration (14 / 7 / 1 days).
- **Mobile incident diffs:** compare the last `OK` response against the failed response directly from your phone.
- **Team-scoped monitoring:** monitors, projects, alert channels, and incidents belong to teams (`Team` is the tenant) with email-verified invitations and incident acknowledgement.
- **Hybrid checks:** 24/7 monitoring from Azure plus **"Test from my device"** for private endpoints behind VPN/Tailscale or local networks.

## Stack

- **Backend & Worker:** .NET 10 (C#), ASP.NET Core Minimal APIs, EF Core 10, SQL Server (Azure SQL), .NET Aspire.
- **Cloud & Auth:** Microsoft Azure (Container Apps, Azure SQL Basic, Key Vault, Communication Services, Bicep), Microsoft Entra External ID (email + password), Azure Managed Identity, Firebase Cloud Messaging (FCM).
- **Mobile:** Flutter (Android-first, iOS-ready), Riverpod, `go_router`, `dio`, `json_serializable`, `flutter_appauth`, `fl_chart`, English and Spanish UI.

## Documentation

- [AGENTS.md](AGENTS.md) — instructions for AI coding agents.
- [PRODUCT.md](PRODUCT.md) — product scope and core user journeys.
- [docs/roadmap.md](docs/roadmap.md) — delivery phases and explicit non-goals.
- [docs/api.md](docs/api.md) — HTTP contract (contract-first).
- [docs/adr/](docs/adr/) — Architecture Decision Records.

## Local development

### Prerequisites
- .NET 10 SDK (`global.json`)
- Docker (for Aspire local SQL Server / Azurite and Testcontainers)
- Flutter stable SDK (the version pinned in `.github/workflows/ci.yml`)

### Run
```bash
# Backend + Worker + SQL Server + Azurite via .NET Aspire
aspire run

# Tests (backend)
dotnet test

# Flutter app in demo mode (no backend required)
cd mobile
flutter pub get
dart run build_runner build --delete-conflicting-outputs
flutter run --dart-define=DEMO=true
```

## Contributing

Bug reports and ideas are welcome as [issues](https://github.com/chelomama-dev/yuzuy/issues). Please open one before writing code: outside pull requests can't be merged yet ([ADR 0014](docs/adr/0014-agpl-license.md)).

## License

[AGPL-3.0](LICENSE). You can use, change and share the code; if you offer a modified version as a network service, you must offer its source code to its users.
