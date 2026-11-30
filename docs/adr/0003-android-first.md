# ADR 0003: Android-First Flutter Client

- **Status:** Accepted
- **Date:** 2026-11-30

## Context

We want a single cross-platform mobile codebase in Flutter with fast iteration and CI verification on Linux runners, while keeping iOS support viable without a rewrite.

## Decision

- Build with Flutter (latest stable), targeting **Android first** for local testing and CI APK builds (`flutter build apk --debug --dart-define=DEMO=true`).
- Avoid Android-only assumptions in Dart code and abstractions (auth via `flutter_appauth`, notifications via `firebase_messaging`, timezone via `flutter_timezone`, Material 3 light/dark following system theme).
- Package / bundle identifier is `dev.chelomama.yuzuy`; UI copy is in Spanish (`es_ES`).

## Consequences

- Every PR can build and verify an Android debug APK on standard Ubuntu GitHub Actions runners.
- iOS builds and App Store submission can be enabled cleanly without re-architecting the app.
