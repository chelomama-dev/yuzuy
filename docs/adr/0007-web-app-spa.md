# ADR 0007 — Dedicated Web App SPA (`web/` -> `app.getyuzuy.com`) and `landing/` Split

- **Date:** 2026-12-05
- **Status:** Accepted

## Context

Yuzuy launched with a mobile-first Flutter app (`mobile/`) and an Astro static landing/legal site (`getyuzuy.com`). Developers also benefit from a full desktop web experience for editing complex monitor headers/JSONPath assertions, importing long cURL commands, and reading side-by-side incident diffs on larger screens.

We evaluated enabling Flutter Web inside `mobile/` versus building a dedicated web SPA.

## Decision

1. **Folder split:**
   - Move the static Astro landing and legal pages (`getyuzuy.com`) to `landing/`.
   - Build the authenticated web application (`app.getyuzuy.com`) as a dedicated **React + TypeScript + Vite** SPA in `web/`.
2. **Contract & Auth:**
   - The SPA consumes the exact same HTTP contract documented in `docs/api.md`.
   - Authentication uses **Microsoft Entra External ID (CIAM)** via `@azure/msal-browser` (OIDC + PKCE) with a dedicated SPA app registration (`yuzuy-web`, pre-authorized for `yuzuy-api`'s `access_as_user` scope).
   - `Yuzuy.Api` enables configurable CORS (`Cors:AllowedOrigins`, defaulting to `https://app.getyuzuy.com` in production and `http://localhost:5173` in Development).
   - The SPA supports `VITE_DEMO=true` (in-memory repositories matching `docs/api.md`) and `X-Dev-User-*` local development headers against `aspire run`.
3. **Hosting:**
   - Deploy `web/` to **Cloudflare Workers** static assets (`not_found_handling: "single-page-application"`) on `app.getyuzuy.com` at zero additional Azure cost, matching the deployment model of `landing/`.
4. **Scope differences from mobile:**
   - "Test from my device" remains mobile-only because browser CORS prevents arbitrary cross-origin probes to private/staging endpoints.

## Consequences

- Faster initial load and native desktop ergonomics (text selection, wide tables, side-by-side diffs) on `app.getyuzuy.com`.
- Two frontend codebases (`mobile/` and `web/`) both strictly anchored to `docs/api.md`.
- Zero extra Azure spend; CI/CD stays isolated per lane (`.github/workflows/landing.yml` vs `.github/workflows/web.yml`).
