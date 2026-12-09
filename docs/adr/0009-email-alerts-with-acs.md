# ADR 0009: Email alerts with Azure Communication Services

- **Status:** Accepted
- **Date:** 2026-12-09

## Context

Alerts reach people only as FCM push today. Push is lost when the app is uninstalled, notifications are off, or the user only uses the web app, and it leaves no record to look at later. Email is the channel every team member already has, and the email is verified by Entra.

What we need from a provider: send from `getyuzuy.com`, run on Azure with Managed Identity (no API keys to rotate, same as SQL, Key Vault and Storage), keep data in Europe, and cost almost nothing at beta volume.

Azure Communication Services (ACS) Email, checked on 2026-12-09 on Microsoft Learn (pages updated 2026-09-23):

| Item | Value |
|---|---|
| Price | $0.00025 per email + $0.00012 per MB (no free tier) |
| Example | 1,000 alert emails of ~20 KB ≈ $0.25 a month |
| Send limit, custom domain | 30 per minute, **100 per hour** per subscription (can be raised by support request) |
| Send limit, Azure managed domain | 5 per minute, 10 per hour, cannot be raised: test only |
| Recipients per email | 50 |
| Auth | Access key or Microsoft Entra ID (Managed Identity) |

Alternatives considered:

- **SendGrid, Resend, Brevo, Postmark:** free tiers exist, but each is another company processing users' emails and another API key in Key Vault. No real gain at our volume.
- **ACS over SMTP:** needs an Entra app with a client secret; the REST SDK works with Managed Identity.

## Decision

### Provider and domain
- Send with **ACS Email** through the `Azure.Communication.Email` SDK, authenticated with the worker's **Managed Identity** (`DefaultAzureCredential`). Data location: Europe.
- Sender `alertas@getyuzuy.com`, display name `Yuzuy`, on the **custom domain `getyuzuy.com`** verified in ACS: domain TXT, **SPF** and the two **DKIM** CNAME records from the portal. We also publish **DMARC** (`p=none` with reports first, `p=quarantine` once SPF/DKIM pass consistently), which ACS does not require but Gmail and Yahoo expect from bulk senders.
- Engagement tracking (opens/clicks) stays **off**.
- The worker identity gets **Communication and Email Service Owner** on the ACS resource only, the role Microsoft documents for this. A narrower custom role is tried when the infra is written and replaces it if sending still works.

### What gets emailed
- The same events as push: `incident_opened`, `incident_escalated`, `incident_resolved`, `ssl_expiring`, to every member of the team with email alerts enabled.
- **Quiet hours do not apply to email.** They exist so push does not wake anyone; an email waits in the inbox and is the record they read in the morning.
- Content is in Spanish: monitor name, status, error summary, time (in the user's time zone) and a link to the incident in the web app. **No URL, headers or response bodies**: they can carry secrets (tokens in query strings, encrypted headers) and email is not encrypted at rest on the recipient's side.

### Delivery: a SQL outbox, paced
- When `CheckStore` records an alert transition it also writes one `EmailOutbox` row per recipient **in the same transaction**. An incident can never be committed without its emails, nor an email queued for a rolled-back incident.
- A new `EmailDispatchWorker` in `Yuzuy.Worker` reads pending rows (`UPDLOCK, READPAST`, like the scheduler), sends one email every 5 seconds (12 a minute per replica, 24 with the two worker replicas Bicep allows) to stay under the ACS limit of 30 a minute, and on `429` hands the batch back until `Retry-After`. A replica stops before its claim lease runs out and only removes or reschedules rows it still holds, so two replicas never send the same email. Failures retry with backoff up to 5 attempts; rows are deleted once sent, or dropped after 24 hours (a day-old "monitor down" email is noise).
- The `alerts` Storage Queue already in Bicep was considered and is not used: it cannot join the SQL transaction, and pacing needs a store we can query anyway. It stays reserved for Phase 3.
- With 100 emails per hour, a large outage (say 10 monitors × 5 members) fits, but not much more. Before opening the beta wider we request a quota increase; if that is not enough, alerts for the same user are grouped into a digest.

### User preference and unsubscribe
- `Users.EmailAlertsEnabled`, **on by default** (including existing users). Exposed in `GET`/`PATCH /api/me` and toggled in the app and web settings.
- Every email has a visible "Dejar de recibir alertas por email" link and the `List-Unsubscribe` + `List-Unsubscribe-Post: List-Unsubscribe=One-Click` headers (RFC 8058).
- The unsubscribe token is the user id protected with ASP.NET Core Data Protection (purpose `Yuzuy.EmailUnsubscribe.v1`, keys already in Key Vault; the purpose must never change or every link already sent stops working). It does not expire and is **idempotent**, not single-use: mail clients may send the one-click POST more than once, and an old email must still work. It only turns email alerts off, so a leaked token cannot do anything else.
- The body link goes to a page in the web app that asks for one click before calling the API; a plain `GET` never unsubscribes, because mail scanners prefetch links.

## Consequences

- Cost stays in cents a month; the DNS records for `getyuzuy.com` must be added before production sending works.
- New contract: `emailAlertsEnabled` in `/api/me` and `POST /api/email/unsubscribe` ([api.md](../api.md)).
- The privacy policy (`landing/src/pages/privacy.astro`) must name Microsoft ACS as a processor of the email address for alerts, the purpose, and how to opt out, before the first production email.
- `DELETE /api/me` also removes the user's pending `EmailOutbox` rows.
- Mail is one more thing that can fail silently: sends and failures are logged with OpenTelemetry (no addresses in logs, only user ids).
