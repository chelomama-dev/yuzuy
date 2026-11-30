# Yuzuy HTTP API Contract

> **Contract-first rule:** Every endpoint, status code, or field change lands here (with a changelog entry) before changing `Yuzuy.Api` or `mobile/`.

## Conventions

- **Base URL:** `https://api.getyuzuy.com` (local Android emulator: `http://10.0.2.2:5080`)
- **Authentication:** `Authorization: Bearer <access_token>` (Microsoft Entra External ID v2 JWT with scope `access_as_user`) on all endpoints except `GET /health`.
  - In `Development` when `Entra` config is absent, the API accepts `X-Dev-User-Id`, `X-Dev-User-Email`, and `X-Dev-User-Name`.
- **Multi-tenancy:** all team-scoped endpoints live under `/api/teams/{teamId}/...`. Non-members **always** receive `404 Not Found` (never `403`).
- **Timestamps:** ISO-8601 UTC (`2026-11-30T16:00:00Z`).
- **Errors:** RFC 7807 `application/problem+json`.

---

## Health

### `GET /health`
Unauthenticated liveness/readiness check.

- **200 OK:** `{"status":"Healthy"}`

---

## Identity & Invitations

### `GET /api/me`
Upserts the authenticated user by Entra `oid`, returns profile, teams, and pending email-verified invitations.

- **200 OK:**
```json
{
  "id": "usr_01...",
  "email": "dev@getyuzuy.com",
  "displayName": "Ada Lovelace",
  "timeZone": "Europe/Madrid",
  "teams": [
    {
      "id": "team_01...",
      "name": "Core API",
      "role": "Admin"
    }
  ],
  "pendingInvitations": [
    {
      "id": "inv_01...",
      "teamId": "team_02...",
      "teamName": "Staging",
      "expiresAtUtc": "2026-12-07T16:00:00Z"
    }
  ]
}
```

### `PUT /api/me/devices`
Registers or refreshes an FCM push token for the current user's device.

---

## Teams (Phase 1)

- `POST /api/teams` — create a team (caller becomes `Admin`)
- `PATCH /api/teams/{teamId}` — rename team (`Admin`)
- `GET /api/teams/{teamId}/members` — list members and roles
- `POST /api/teams/{teamId}/invitations` — invite by email (`Admin`, 7-day expiry)
- `POST /api/invitations/{invitationId}/accept` — accept pending invitation for caller's verified email
- `POST /api/invitations/{invitationId}/decline` — decline pending invitation
- `DELETE /api/teams/{teamId}/members/{userId}` — remove member or leave team

---

## Projects, Monitors & Incidents (Phase 1)

- `GET /api/teams/{teamId}/projects` / `POST /api/teams/{teamId}/projects`
- `GET /api/teams/{teamId}/monitors` / `POST /api/teams/{teamId}/monitors`
- `GET /api/teams/{teamId}/monitors/{monitorId}` / `PATCH` / `DELETE`
- `POST /api/teams/{teamId}/monitors/{monitorId}/check-now` — trigger an immediate cloud check
- `GET /api/teams/{teamId}/monitors/{monitorId}/checks` — recent check results with DNS/TCP/TLS/TTFB timings
- `GET /api/teams/{teamId}/incidents` / `GET /api/teams/{teamId}/incidents/{incidentId}`
- `POST /api/teams/{teamId}/incidents/{incidentId}/acknowledge`

---

## Changelog

- **2026-11-30:** Initial Phase 0 baseline contract (`GET /health`, `GET /api/me`, and Phase 1 route map).
