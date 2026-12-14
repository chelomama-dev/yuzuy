# 0010. English and Spanish, with preferences taken from the device

- **Status:** Accepted
- **Date:** 2026-12-14

## Context

Yuzuy shipped in Spanish only (`es_ES`), with the user's time zone defaulting to `UTC` and the mobile app always following the system theme. We now want:

- The web app and the mobile app in **English and Spanish**, chosen in Settings, starting from the device language.
- The **time zone** used for quiet hours to start from the device's, not `UTC`.
- A **light / dark / system** theme choice in the mobile app, like the web app.

Push notifications and alert emails are written by the server (`Yuzuy.Worker`), not by the clients, so they cannot follow a language that only lives on the device.

## Decision

### Language is part of the user profile

- New column `Users.Language`, nullable, `"en"` or `"es"`. Exposed in `GET /api/me` and set with `PATCH /api/me` ([api.md](../api.md)).
- `null` means "not chosen yet". When a client loads a profile whose `language` is `null`, it sends the device language once: `"es"` if the device language is Spanish, `"en"` for anything else. After that it only changes from Settings.
- Clients keep a **local copy** (`localStorage` on the web, `shared_preferences` in the app) so the sign-in screen and the first frame are already in the right language before the profile loads. The profile value wins once it arrives.
- Push notifications and alert emails use the recipient's `language`, falling back to English when it is `null`.
- The few user-facing `ProblemDetails.detail` messages (`409` business rules, `429` free-plan limits, the unsubscribe link) follow the request's **`Accept-Language`** header (`en` or `es`, English otherwise), using ASP.NET Core request localization. Both clients send their current UI language in that header on every call. Validation messages (`400` `errors` maps) stay in English: the clients map field names to their own text.
- Libraries: Flutter's official `gen-l10n` with ARB files (no new package: `intl` and `flutter_localizations` are already in), `i18next` + `react-i18next` in the web app, `.resx` resources in the backend.

### Time zone starts from the device

- `Users.TimeZone` becomes nullable; `null` means "not chosen yet". New users are created with `null` instead of `"UTC"`.
- The API never returns `null` for `timeZone`: app 0.1.3, already in the store, reads it as a non-nullable string and would fail to load the profile. It returns `"UTC"` (the value quiet hours use) plus a `timeZoneChosen` boolean that is `false` while the column is `null`.
- When a client loads a profile with `timeZoneChosen: false`, it sends the device's IANA time zone once (`Intl.DateTimeFormat().resolvedOptions().timeZone` on the web, `flutter_timezone` in the app). After that it only changes from Settings.
- The migration sets existing users that still have `"UTC"` to `null`, so they get their device time zone the next time they open the app. Choosing UTC on purpose is still possible from Settings.
- While it is `null`, quiet hours are evaluated in UTC, as before.
- One canonical time zone per user (not per device): quiet hours need a single answer when a push is sent. Timestamps on screen keep using each device's local time.

### Theme stays on the device

- The theme is a display preference with nothing server-side depending on it, so it stays in local storage only (`yuzuy.theme` in the web app, `shared_preferences` in the app).
- Both apps offer the same three options: **System** (default, no stored value), **Light** and **Dark**.

## Consequences

- Contract change: `language` and `timeZoneChosen` added to `GET /api/me`, `language` to `PATCH /api/me`. `timeZone` keeps its shape for released clients.
- Every UI string in `web/` and `mobile/` moves to translation files; new UI text goes into both languages.
- `AGENTS.md`, `README.md` and `PRODUCT.md` stop saying the UI is Spanish only.
- New mobile packages: `shared_preferences` (theme and the local language copy) and `flutter_timezone` (device time zone).
- Out of scope at first: translating the landing site and the store listings, and deleting the user from Entra on `DELETE /api/me`. All three followed on 2026-12-14 (Entra deletion in [ADR 0011](0011-delete-the-entra-user.md)).

## Addendum (2026-12-14): the landing site

- `getyuzuy.com` is in Spanish at the root (`/`, `/privacy`, `/terms`, `/delete-account`, the URLs Google Play and the app already link to) and in English under `/en/` (`/en/privacy`, …).
- On a first visit a small inline script sends the visitor to their browser language, with the same rule as the web app: Spanish for `es-*`, English for anything else. The header switcher saves an explicit choice in `localStorage` (`yuzuy.language`), and that choice wins. Crawlers are not redirected; `hreflang` links and the sitemap tie each page to its translation, with English as `x-default`.
- The Spanish legal texts prevail; the English pages say so.
