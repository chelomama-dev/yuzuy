# ADR 0001: Authentication with Microsoft Entra External ID & Managed Identity

- **Status:** Accepted (sign-in method amended by [ADR 0008](0008-email-password-sign-in.md): email + password)
- **Date:** 2026-11-30

## Context

Yuzuy needs passwordless, low-friction sign-in for developers on mobile, email verification for team invitations, and zero hardcoded secrets in a public repository.

## Decision

1. **User identity — Microsoft Entra External ID (CIAM):**
   - Dedicated external tenant (`yuzuy`) with `signup-signin` user flow using **email + one-time passcode (OTP)**.
   - Two App Registrations provisioned via an idempotent script (`infra/scripts/bootstrap-entra-apps.sh`): `yuzuy-api` (exposes `access_as_user`, emits v2 tokens with `email`) and `yuzuy-android` (public client, redirect URI `dev.chelomama.yuzuy://auth`).
   - `Yuzuy.Api` validates JWT Bearer tokens against `https://<tenant-id>.ciamlogin.com/<tenant-id>/v2.0`, identifies users by `oid`, and syncs profile data in `Users` on `GET /api/me`.
   - In `Development` when `Entra` config is absent, the API accepts `X-Dev-User-Id`, `X-Dev-User-Email`, and `X-Dev-User-Name` headers for local multi-user testing. Outside `Development`, missing `Entra` config fails startup.
   - Flutter uses `flutter_appauth` + `flutter_secure_storage` behind an `Authenticator` interface (system browser / Chrome Custom Tabs / `ASWebAuthenticationSession`, never embedded WebView), configured via `--dart-define-from-file=config/azure.json` (gitignored).
2. **Service-to-service identity — Azure Managed Identity:**
   - `yuzuy-api` and `yuzuy-worker` on Azure Container Apps authenticate to Azure SQL, Azure Key Vault, and Azure Storage Queues using Managed Identity with no passwords in configuration.

## Consequences

- No user passwords stored or managed by Yuzuy.
- Email claims are verified by Entra, enabling secret-free email invitations.
- Local development and CI remain fully decoupled from the live Azure tenant.
