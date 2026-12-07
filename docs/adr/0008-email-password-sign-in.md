# ADR 0008: Email + password sign-in for longer sessions

- **Status:** Accepted (supersedes [ADR 0005](0005-store-reviewer-access.md) since 2026-12-07)
- **Date:** 2026-12-07
- **Amends:** [ADR 0001](0001-authentication-with-entra-external-id.md) (sign-in method only)

## Context

ADR 0001 chose the Entra External ID `signup-signin` user flow with **email + one-time passcode (OTP)**. In practice users had to sign in again every day:

- Microsoft identity platform refresh tokens last **24 hours for apps that use the email OTP flow**, and **24 hours for single-page apps**. Every other scenario gets **90 days**. Neither 24-hour limit is configurable, and redeeming a refresh token does not extend it.
- The access token (the JWT the API validates) lasts about an hour by design. Session length is decided by the refresh token, not by the access token, so making the JWT longer is neither possible nor the right fix.

A monitoring app that users open to check an alert should not ask for a new code every day. The 90-day refresh token is the main way to keep users signed in for weeks.

Checked on 2026-12-07 against Microsoft Learn: [Refresh tokens in the Microsoft identity platform](https://learn.microsoft.com/en-us/entra/identity-platform/refresh-tokens), [MSAL.js token lifetimes](https://learn.microsoft.com/en-us/entra/msal/javascript/browser/token-lifetimes), [Sign-up and sign-in user flows](https://learn.microsoft.com/en-us/entra/external-id/customers/how-to-user-flow-sign-up-sign-in-customers), [Self-service password reset](https://learn.microsoft.com/en-us/entra/external-id/customers/how-to-enable-password-reset-customers), [Authentication methods](https://learn.microsoft.com/en-us/entra/external-id/customers/concept-authentication-methods-customers).

## Decision

1. The `signup-signin` user flow uses **Email with password** instead of Email one-time passcode. Entra stores and verifies passwords. Yuzuy never sees, stores, or logs them.
2. **Self-service password reset** is enabled: the Email OTP authentication method is on for all users, which is used only to verify the reset, and the "Show self-service password reset" link is turned on in company branding.
3. No code changes are required:
   - The mobile app already requests `offline_access`, stores the refresh token in `flutter_secure_storage`, and refreshes before expiry. It now gets the 90-day refresh token.
   - The web SPA keeps the fixed 24-hour SPA refresh token. When it expires, MSAL falls back to a top-level `acquireTokenRedirect`, which completes without a prompt while the Entra session cookie is valid.
4. The API is unchanged. It still validates Entra JWTs and identifies users by `oid`.

## Consequences

- Mobile sessions last up to 90 days instead of 24 hours. The web app re-authenticates every 24 hours, usually without user interaction.
- Sign-up asks users for a password. Entra handles strength rules, smart lockout, and reset. Account recovery depends on SSPR being configured.
- **Existing OTP users keep OTP.** Microsoft documents that changing the sign-in method "affects only new users. Existing users continue to sign in using their original method." It is not documented whether an OTP-only account can set a first password through "Forgot password?". Before launch, the only existing accounts are the owner's and test accounts, so any of these is acceptable:
  1. Try "Forgot password?" with the existing account. If it sets a password, nothing else changes.
  2. Otherwise, delete the user in Entra and sign up again. The new account has a new `oid`, so the API creates a new `Users` row. Either start fresh, or update `Users.EntraOid` of the old row to the new `oid` with a one-off SQL statement before signing in again.
- The privacy policy now says sign-in uses email and password managed by Microsoft Entra External ID.
- ADR 0005 (reviewer access) is superseded: store reviewers sign in with an ordinary email + password account, and `POST /api/auth/reviewer` is removed (2026-12-07).
- Rejected alternative: issuing long-lived session tokens from `Yuzuy.Api` after an OTP sign-in. That means building and securing our own session and refresh-token system, which ADR 0001 explicitly avoided.

## Owner steps in the Entra admin center

1. **Entra ID > External Identities > User flows > `signup-signin` > Identity providers**: switch **Email Accounts** to **Email with password** and save. If the portal does not allow editing the method, create a new flow with Email with password, add the `yuzuy-api`, `yuzuy-android`, and `yuzuy-web` applications to it, and remove them from the old flow.
2. **Entra ID > Authentication methods > Policies > Email OTP**: enable it for **All users**. SSPR needs it.
3. **Company Branding > Default sign-in > Sign-in form**: turn on **Show self-service password reset**.
4. Migrate your own account as described in Consequences, then confirm that the mobile app stays signed in for more than 24 hours.
