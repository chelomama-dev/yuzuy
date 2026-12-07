# ADR 0005: Store reviewer access without the email code

- **Status:** Superseded by [ADR 0008](0008-email-password-sign-in.md) on 2026-12-07 (endpoint removed)
- **Date:** 2026-12-03

## Context

Users sign in through Microsoft Entra External ID with **email + one-time passcode** ([ADR 0001](0001-authentication-with-entra-external-id.md)). Google Play review requires sign-in details that are reusable and work without a one-time password or 2-step verification code. Closed-test testers have the same problem if they should not create their own account. App Store review has the same rule.

Options considered:

1. **A second Entra user flow with email + password.** An External ID user flow takes one email method (password *or* OTP), and a flow is tied to the app registration, so this means a second app registration, a second client ID in the app, and a second sign-in path through the browser. More moving parts than the problem deserves.
2. **Switch the whole flow to email + password.** Changes the experience for every real user to fix a reviewer problem.
3. **The API issues its own short-lived token for one reviewer account.** Chosen.

## Decision

- `Yuzuy.Api` exposes `POST /api/auth/reviewer` (email only, see the amendment below). When the email matches the configured reviewer account it returns a bearer token **signed by the API** (HMAC-SHA256, issuer `yuzuy-reviewer`, audience `yuzuy-api`, scope `access_as_user`, default lifetime 24 h, no refresh token).
- A policy scheme reads the token's issuer and routes `yuzuy-reviewer` tokens to the reviewer JWT handler; everything else goes to Entra (or the `Development` header scheme). The rest of the API does not know the difference.
- The reviewer is an ordinary `User` with a fixed object identifier (`yuzuy-store-reviewer`), which can never collide with an Entra `oid` (always a GUID). On sign-in, if the account has no team, the API creates `Equipo demo` with a project and sample monitors against public endpoints.
- **Off by default.** `ReviewerAccess:Enabled` must be `true`, and `ReviewerAccess:Email` and `ReviewerAccess:SigningKey` (base64, at least 32 bytes) must be set, or the API refuses to start. In production these values live in Azure Key Vault, never in git. While disabled the endpoint answers `404`.
- Brute force is limited to 10 attempts per minute in total (`429`): a single global window, because behind the Container Apps ingress the client IP is not trustworthy without forwarded-headers setup, and there is only one account to protect. The email is compared in constant time.

## Consequences

- Reviewers and testers get reusable credentials to type in Play Console's *App access* section.
- This is a sign-in that bypasses the email code, for one account that only sees its own demo team. Multi-tenancy still applies: the reviewer cannot see any other team.
- Every tester shares the same account and the same demo team.
- Turning it off is one setting (`ReviewerAccess:Enabled=false`) plus rotating the signing key, which invalidates every token already issued. Do this once the store review is no longer needed; turn it back on before the next review if the store asks again.

## Amendment (2026-12-04): email only

The password is removed: typing the reviewer email in the reviewer dialog is enough to sign in. The owner accepted this because:

- The app is not public: it is only installed through Play's closed testing and store review.
- Reviewer access is switched off (`ReviewerAccess:Enabled=false`, signing key rotated) as soon as the review is done.
- The reviewer email is configured only in secrets, never in git, and the account sees nothing but its own demo team.

The risk accepted: the email is the only secret, and an email is easier to guess than a password. While reviewer access is on, anyone who guesses it and calls the public API gets into the shared demo team. The 10-per-minute global rate limit stays, and the window during which the access is on should be kept short.

## Superseded (2026-12-07)

[ADR 0008](0008-email-password-sign-in.md) switched every user to email + password, which already gives store reviewers reusable credentials without a one-time code. The reason for this ADR is gone, so `POST /api/auth/reviewer`, the API-issued reviewer tokens, the demo-data seeder, the `ReviewerAccess` settings, and the app's reviewer dialog are removed.

Store review now uses an ordinary Entra account with email + password, created by the owner and filled with demo data by hand. Its credentials go only in Play Console's *App access* section (and App Store Connect), never in git.
