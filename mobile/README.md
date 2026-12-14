# Yuzuy mobile

Flutter app (`dev.chelomama.yuzuy`) for Yuzuy. The UI is in English and
Spanish (ADR 0010); the HTTP contract it follows is [`docs/api.md`](../docs/api.md).

## Run

```bash
flutter pub get               # also generates lib/l10n/app_localizations*.dart
dart run build_runner build   # generates the untracked *.g.dart files

# In-memory demo data, no backend needed
flutter run --dart-define=DEMO=true

# Against a local API (Android emulator reaches the host at 10.0.2.2)
flutter run --dart-define=API_BASE_URL=http://10.0.2.2:5080
```

Without Entra sign-in, debug and profile builds send the `X-Dev-User-*` headers
that a `Development` API accepts. Override them with
`--dart-define=DEV_USER_ID=...`, `DEV_USER_EMAIL` and `DEV_USER_NAME`. Release
builds send no identity.

## Checks

```bash
flutter pub get --enforce-lockfile
dart run build_runner build
flutter analyze --fatal-infos
flutter test
```

CI pins the Flutter version in `.github/workflows/ci.yml`. Regenerate
`pubspec.lock` with that version, or `--enforce-lockfile` fails there.

## Layout

```text
lib/
  app/        app, router, theme
  core/       config, auth, API client, cURL parser, shared widgets
  features/
    dashboard/  team health and monitor list
    monitors/   create, edit and inspect monitors
    teams/      teams, members and invitations
```

Screens read Riverpod providers, providers call repositories, and only
repositories talk to `dio`. Each repository has an HTTP and a demo version.

## Translations

Every UI string lives in `lib/l10n/app_en.arb` (the template) and
`lib/l10n/app_es.arb`; add each new one to both. Widgets read them with
`context.l10n`; code without a `BuildContext` takes an `AppLocalizations`.
The language starts from the device, can be changed in Settings, and is kept
on the device (`yuzuy.language`) and in the profile, which wins on sign-in.
