# API contract

The HTTP contract between the backend (`src/Yuzuy.Api`) and the Flutter app (`mobile/`). It changes **before** the API or the app do, and each side uses only what it describes ([AGENTS.md](../AGENTS.md)).

> **Status: Phase 1.3 (Incidents, Hourly Stats & FCM Alerts) defined.** The table below shows which endpoints the API implements. Until an endpoint is implemented, the app develops against `DEMO=true` fake repositories shaped like the examples below. Every change goes in the [changelog](#changelog).

| Endpoint | Purpose | Implemented |
|---|---|---|
| `GET /health` | Unauthenticated liveness/readiness check | Yes |
| `GET /api/me` | Signed-in user profile, teams, and pending invitations | Yes |
| `PATCH /api/me` | Update caller's language, time zone, quiet hours and email alerts | Yes |
| `DELETE /api/me` | Permanently delete the caller's account and personal data | Yes |
| `PUT /api/me/devices/{installationId}` | Register or refresh FCM push token for this device | Yes |
| `DELETE /api/me/devices/{installationId}` | Stop push notifications to this device (sign out) | Yes |
| `POST /api/email/unsubscribe` | Turn email alerts off from the link in an alert email (no sign-in) | Yes |
| `POST /api/teams` | Create a team (caller becomes `admin`) | Yes |
| `GET /api/teams/{teamId}` | Get a team and its members | Yes |
| `PATCH /api/teams/{teamId}` | Rename a team (`admin`) | Yes |
| `PATCH /api/teams/{teamId}/members/{userId}` | Change a member's role (`admin`) | Yes |
| `DELETE /api/teams/{teamId}/members/{userId}` | Remove a member (`admin`) or leave the team (yourself) | Yes |
| `GET /api/teams/{teamId}/invitations` | List open invitations of a team (`admin`) | Yes |
| `POST /api/teams/{teamId}/invitations` | Invite someone by email (`admin`, 7-day expiry) | Yes |
| `DELETE /api/teams/{teamId}/invitations/{invitationId}` | Cancel an open invitation (`admin`) | Yes |
| `POST /api/invitations/{invitationId}/accept` | Accept an invitation sent to the caller's verified email | Yes |
| `POST /api/invitations/{invitationId}/decline` | Decline an invitation | Yes |
| **Phase 1.2: Projects, Monitors & Checks** | | |
| `GET /api/teams/{teamId}/projects` | List team projects | Yes |
| `POST /api/teams/{teamId}/projects` | Create a project in the team | Yes |
| `PATCH /api/teams/{teamId}/projects/{projectId}` | Rename a project | Yes |
| `DELETE /api/teams/{teamId}/projects/{projectId}` | Delete a project (unassigns its monitors) | Yes |
| `GET /api/teams/{teamId}/monitors` | List team monitors (optional `projectId` / `status` filter) | Yes |
| `POST /api/teams/{teamId}/monitors` | Create a monitor with assertions and encrypted headers/body | Yes |
| `GET /api/teams/{teamId}/monitors/{monitorId}` | Get monitor detail (never returns plaintext secret headers/body) | Yes |
| `PATCH /api/teams/{teamId}/monitors/{monitorId}` | Update monitor config, assertions, or pause/resume | Yes |
| `DELETE /api/teams/{teamId}/monitors/{monitorId}` | Delete a monitor and its check history | Yes |
| `POST /api/teams/{teamId}/monitors/{monitorId}/check-now` | Execute an immediate SSRF-protected check from Azure | Yes |
| `GET /api/teams/{teamId}/monitors/{monitorId}/checks` | List recent check results with DNS/TCP/TLS/TTFB timings | Yes |
| **Phase 1.3: Incidents & Hourly Stats** | | |
| `GET /api/teams/{teamId}/incidents` | List team incidents (optional `monitorId` / `status` / `limit` filter) | Yes |
| `GET /api/teams/{teamId}/incidents/{incidentId}` | Get incident detail with last `OK` vs failure response snapshots | Yes |
| `POST /api/teams/{teamId}/incidents/{incidentId}/acknowledge` | Acknowledge an open incident as the current user | Yes |
| `GET /api/teams/{teamId}/monitors/{monitorId}/stats` | List hourly rollup statistics (`MonitorHourlyStats`) for a monitor | Yes |

---

## Conventions

- **Base URL:** production `https://api.getyuzuy.com`; local `http://localhost:5080` (`http://10.0.2.2:5080` from the Android emulator). All API paths start with `/api` (except `/health` and `/alive`).
- **JSON:** `camelCase`. Fields marked *nullable* may be `null`; all other fields are always present. Unknown fields must be ignored by the app so adding a field is never a breaking change.
- **IDs:** UUIDs as strings (`userId`, `teamId`, `invitationId`, `installationId`). Treat as opaque strings.
- **Timestamps:** UTC ISO-8601 (`"2026-11-30T16:00:00Z"`). Local wall times (quiet hours) use `"HH:mm"` (`"23:00"`, `"07:30"`) interpreted in the user's IANA `timeZone` (e.g. `"Europe/Madrid"`).
- **PATCH:** sends only the fields that change. To clear a nullable field, send `null` explicitly.
- **Auth** ([ADR 0001](adr/0001-authentication-with-entra-external-id.md)):
  - Every request except `/health` and `/alive` requires `Authorization: Bearer <token>` issued by Microsoft Entra External ID (`yuzuy` tenant) with scope `access_as_user`. Missing or invalid tokens return `401 Unauthorized`.
  - In `Development` when `Entra` configuration is absent, the API accepts `X-Dev-User-Id` (UUID or opaque ID), `X-Dev-User-Email`, and `X-Dev-User-Name` to simulate multiple users locally.
- **Teams** ([ADR 0002](adr/0002-teams-are-the-tenants.md)):
  - Any `/api/teams/{teamId}/...` endpoint returns `404 Not Found` if the team does not exist **or the caller is not a member** (never `403`, to prevent ID probing).
  - Endpoints marked *admin* return `403 Forbidden` to a team member whose role is `member`.
- **Errors:** RFC 9457 `ProblemDetails` (`Content-Type: application/problem+json`):
  ```json
  {
    "type": "https://tools.ietf.org/html/rfc9110#section-15.5.5",
    "title": "Not Found",
    "status": 404,
    "detail": "Team 0c9a... was not found."
  }
  ```
  - Validation errors (`400`) include an `errors` map (`field -> string[]`).
  - Business rule errors (`409 Conflict`) and free-plan rate limits (`429 Too Many Requests`) include a user-facing `detail` ready to display in the UI, in the language of the request's `Accept-Language` header (`en` or `es`; English otherwise). Clients send their current UI language in that header on every request.
- **Request rate** ([ADR 0012](adr/0012-account-and-request-limits.md)): each user can send a burst of 60 requests, refilled at 2 per second, with at most 10 in progress at once. Beyond that, any `/api` endpoint returns `429 Too Many Requests` with a `Retry-After` header (seconds) and a localized `detail` (`"Demasiadas peticiones. Espera unos segundos y vuelve a intentarlo."`).
- **Request size:** bodies over 1 MB return `413 Content Too Large`.

---

## Health

### `GET /health`
Unauthenticated liveness/readiness probe.

- `200 OK`: `Healthy`

---

## Me & Devices

### `GET /api/me`
Creates the user on first call (keyed by Entra `oid`) and refreshes `displayName` and `email` from the token on every call.

`200 OK`
```json
{
  "userId": "6b1d2c8e-5f0a-4c1e-9a7b-2d3e4f5a6b7c",
  "displayName": "Ada Lovelace",
  "email": "ada@getyuzuy.com",
  "language": "es",
  "timeZone": "Europe/Madrid",
  "timeZoneChosen": true,
  "quietHoursStart": "23:00",
  "quietHoursEnd": "07:30",
  "emailAlertsEnabled": true,
  "teams": [
    {
      "teamId": "0c9a7e52-3b1f-4d6a-8e2c-1f2a3b4c5d6e",
      "name": "Core API",
      "role": "admin",
      "memberCount": 3
    }
  ],
  "invitations": [
    {
      "invitationId": "9e8d7c6b-5a4f-4e3d-2c1b-0a9f8e7d6c5b",
      "team": {
        "teamId": "1d2e3f4a-5b6c-4d7e-8f9a-0b1c2d3e4f5a",
        "name": "Staging"
      },
      "invitedBy": "Grace",
      "expiresAt": "2026-12-07T16:00:00Z"
    }
  ]
}
```

- `displayName`, `email`, `quietHoursStart`, `quietHoursEnd`: *nullable*.
- `language`: *nullable*, `"en"` or `"es"`; the language of the UI, push notifications and alert emails ([ADR 0010](adr/0010-language-and-device-defaults.md)). `null` until chosen: the client then sends the device language once (`"es"` for Spanish, `"en"` otherwise). The server uses English while it is `null`.
- `timeZone`: IANA time zone string, never `null`: `"UTC"` until the user has one (it is what quiet hours use meanwhile).
- `timeZoneChosen`: `false` until a time zone has been set with `PATCH /api/me`; the client then sends the device time zone once. Released app versions read `timeZone` as non-nullable, which is why it stays a string.
- `emailAlertsEnabled`: whether the user gets [alert emails](#email-alerts) (defaults to `true`).
- `role`: `"admin"` or `"member"`.
- `teams`: ordered alphabetically by `name`.
- `invitations`: open (unexpired) invitations matching the caller's verified email (case-insensitive), newest first, excluding teams the caller already belongs to. `invitedBy` is *nullable* (app falls back to `"Alguien"`).

### `PATCH /api/me`
Updates personal preferences (`language`, `timeZone`, `quietHoursStart`, `quietHoursEnd`, `emailAlertsEnabled`). Every field is optional; omitted fields keep their current value.

Request:
```json
{
  "language": "en",
  "timeZone": "Europe/Madrid",
  "quietHoursStart": "23:00",
  "quietHoursEnd": "07:00",
  "emailAlertsEnabled": false
}
```
- `language`: `"en"` or `"es"`. It cannot be set back to `null`.
- `timeZone` must be a valid IANA time zone ID. Setting it, even to `"UTC"`, makes `timeZoneChosen` `true`.
- `quietHoursStart` and `quietHoursEnd` must either both be `"HH:mm"` or both be `null` (disables quiet hours).
- `emailAlertsEnabled`: optional boolean; when omitted the current value is kept.
- `200 OK`: returns the updated user profile (same shape as `GET /api/me`).
- `400 Bad Request`: invalid language, time zone or quiet hours format.

### `DELETE /api/me`
Permanently deletes the signed-in user's account and associated personal data (profile, registered push devices, team memberships, and open invitations sent by the user).

- For any team where the caller is the **last remaining member**, the team and all of its resources (projects, monitors, checks, incidents, invitations) are deleted.
- For any team where the caller is the **sole `admin`** and other members remain, the earliest-joined remaining member is automatically promoted to `admin` so account deletion is never blocked.
- Incidents previously acknowledged by the user are preserved with `acknowledgedByUserId` set to `null`.
- The user's Microsoft Entra External ID account is deleted too, permanently, by the worker shortly after the response (retried until it succeeds; [ADR 0011](adr/0011-delete-the-entra-user.md)). Signing up again with the same email creates a new account.
- `204 No Content` (idempotent; also `204` if the user record no longer exists).

### `PUT /api/me/devices/{installationId}`
Registers or rotates the FCM push token for this app installation (`installationId` is a client-generated UUID). If another user previously registered the same `installationId`, ownership moves to the caller.

Request:
```json
{
  "platform": "android",
  "pushToken": "fcm-registration-token"
}
```
- `platform`: `"android"` or `"ios"`.
- `204 No Content`.
- `400 Bad Request`: invalid platform or empty `pushToken`.
- Each user keeps the **10** most recently registered devices; registering another one removes the one unused for longest. A `pushToken` belongs to one installation: registering it again removes its earlier registration ([ADR 0012](adr/0012-account-and-request-limits.md)).

### `DELETE /api/me/devices/{installationId}`
Unregisters a device on sign out.

- `204 No Content` (idempotent; also `204` if not found or owned by another user).

---

## Teams, Members & Invitations

### `POST /api/teams`
Creates a new team and adds the caller as its first `admin`.

Request:
```json
{
  "name": "Core API"
}
```
- `name`: required, trimmed, 1–80 characters.
- `201 Created` (`Location: /api/teams/{teamId}`):
```json
{
  "teamId": "0c9a7e52-3b1f-4d6a-8e2c-1f2a3b4c5d6e",
  "name": "Core API",
  "createdAt": "2026-11-30T16:00:00Z",
  "members": [
    {
      "userId": "6b1d2c8e-5f0a-4c1e-9a7b-2d3e4f5a6b7c",
      "displayName": "Ada Lovelace",
      "email": "ada@getyuzuy.com",
      "role": "admin",
      "joinedAt": "2026-11-30T16:00:00Z"
    }
  ]
}
```
- `409 Conflict`: the caller is already in 5 teams, whatever their role (`"Has alcanzado el límite de 5 equipos. Sal de uno para crear o unirte a otro."`).

### `GET /api/teams/{teamId}`
Returns the team details and its members (ordered by `role` desc, then `displayName` / `email`).

- `200 OK`: same shape as `POST /api/teams`.
- `404 Not Found`: team does not exist or caller is not a member.

### `PATCH /api/teams/{teamId}` (*admin*)
Renames the team.

Request:
```json
{
  "name": "Platform API"
}
```
- `200 OK`: updated team details.
- `403 Forbidden`: caller is a `member`.
- `404 Not Found`: team does not exist or caller is not a member.

### `PATCH /api/teams/{teamId}/members/{userId}` (*admin*)
Changes a member's role (`"admin"` or `"member"`).

Request:
```json
{
  "role": "admin"
}
```
- Demoting an admin also cancels the open invitations they sent for this team.
- `204 No Content`.
- `409 Conflict`: cannot demote the last remaining admin of the team (`detail`: `"El equipo debe tener al menos un administrador."`).
- `403 Forbidden` / `404 Not Found`.

### `DELETE /api/teams/{teamId}/members/{userId}`
Removes a member (`admin` can remove anyone; a `member` can only remove themselves to leave).
- The open invitations that person sent for this team are cancelled.
- If the last remaining member leaves, the team and its resources are deleted.
- If other members remain and the target is the sole `admin`, returns `409 Conflict` (`detail`: `"Asigna otro administrador antes de salir del equipo."`).
- `204 No Content`.

### `GET /api/teams/{teamId}/invitations` (*admin*)
Lists open (unexpired) invitations for the team, newest first.

`200 OK`
```json
{
  "invitations": [
    {
      "invitationId": "9e8d7c6b-5a4f-4e3d-2c1b-0a9f8e7d6c5b",
      "email": "dev@getyuzuy.com",
      "invitedBy": "Ada Lovelace",
      "createdAt": "2026-11-30T16:00:00Z",
      "expiresAt": "2026-12-07T16:00:00Z"
    }
  ]
}
```

### `POST /api/teams/{teamId}/invitations` (*admin*)
Creates an email-verified invitation (normalized to trimmed lowercase, 7-day expiry).

Request:
```json
{
  "email": "dev@getyuzuy.com"
}
```
- `201 Created`: returns the created invitation object.
- `409 Conflict`: user with that email is already a member (`"Esa persona ya forma parte del equipo."`) or an open invitation already exists (`"Ya existe una invitación pendiente para ese correo."`), or the team already has 20 members and open invitations (`"El equipo ha alcanzado el límite de 20 miembros, contando las invitaciones pendientes."`).

### `DELETE /api/teams/{teamId}/invitations/{invitationId}` (*admin*)
Cancels an open invitation.

- `204 No Content`.
- `404 Not Found`.

### `POST /api/invitations/{invitationId}/accept`
Accepts an open invitation whose `email` matches the caller's verified email, adding them as `member`.

- `200 OK`: returns the joined team (`GET /api/teams/{teamId}` shape).
- `404 Not Found`: invitation does not exist, belongs to another email, or is expired.
- `409 Conflict`: the caller is already in 5 teams (`"Has alcanzado el límite de 5 equipos. Sal de uno para crear o unirte a otro."`). The invitation stays open.

### `POST /api/invitations/{invitationId}/decline`
Declines and deletes an open invitation matching the caller's verified email.

- `204 No Content`.
- `404 Not Found`: invitation does not exist, belongs to another email, or is expired.

---

## Projects

Optional grouping of monitors within a team (e.g., *Producción*, *Staging*, *Pagos*). Any team member (`admin` or `member`) may create, rename, or delete projects. Non-members always receive `404 Not Found`.

### `GET /api/teams/{teamId}/projects`
Lists projects in the team ordered alphabetically by `name`.

`200 OK`
```json
{
  "projects": [
    {
      "projectId": "3a7b2c1d-4e5f-4a6b-8c9d-0e1f2a3b4c5d",
      "name": "Producción",
      "monitorCount": 4,
      "createdAt": "2026-11-30T16:00:00Z"
    }
  ]
}
```

### `POST /api/teams/{teamId}/projects`
Request:
```json
{
  "name": "Producción"
}
```
- `name`: required, trimmed, 1–80 characters, unique within the team (case-insensitive).
- `201 Created` (`Location: /api/teams/{teamId}/projects/{projectId}`): returns the created project object.
- `409 Conflict`: `"Ya existe un proyecto con ese nombre en el equipo."`, or the team already has 20 projects (`"El equipo ha alcanzado el límite de 20 proyectos."`).

### `PATCH /api/teams/{teamId}/projects/{projectId}`
Renames a project (`name`, 1–80 characters).
- `200 OK`: updated project object.
- `404 Not Found` / `409 Conflict`.

### `DELETE /api/teams/{teamId}/projects/{projectId}`
Deletes the project and sets `projectId = null` on any monitors assigned to it (never deletes monitors).
- `204 No Content`.
- `404 Not Found`.

---

## Monitors & Assertions

All monitors belong to a `teamId`. Non-members receive `404 Not Found`.

> **Secret safety:** Custom `headers` and `body` are **write-only**. They are encrypted at rest (Data Protection / Key Vault) and **never returned in plaintext** in `GET` responses. Responses expose only `headerNames` (`string[]`) and `hasBody` (`bool`).

### Assertion object
```json
{
  "assertionId": "8f7e6d5c-4b3a-4c2d-9e1f-0a1b2c3d4e5f",
  "type": "jsonPath",
  "target": "$.status",
  "operator": "equals",
  "expectedValue": "ok",
  "severity": "down"
}
```
- `type`: `"statusCode"` | `"jsonPath"` | `"regex"` | `"header"` | `"maxLatencyMs"` | `"minSslDays"`.
- `target`: *nullable*; required for `"jsonPath"` (JSONPath expression) and `"header"` (header name).
  - A JSONPath has at most 512 characters, one `..` and four `@`, and no unions, root references in filters, or `match()`/`search()` (`400` otherwise). It is evaluated on responses of up to 20,000 JSON values; on a larger one the assertion fails ([ADR 0012](adr/0012-account-and-request-limits.md)).
- `operator`: `"equals"` | `"notEquals"` | `"contains"` | `"matches"` | `"lessThanOrEqual"` | `"greaterThanOrEqual"` | `"exists"`.
- `expectedValue`: *nullable*; omitted/null only for `"exists"`.
- `severity`: `"degraded"` | `"down"`.

### `GET /api/teams/{teamId}/monitors`
Optional query parameters:
- `projectId` (UUID)
- `status`: `"pending"` | `"up"` | `"degraded"` | `"down"` | `"paused"`

`200 OK`
```json
{
  "monitors": [
    {
      "monitorId": "7c6d5e4f-3a2b-4c1d-8e9f-0a1b2c3d4e5f",
      "projectId": "3a7b2c1d-4e5f-4a6b-8c9d-0e1f2a3b4c5d",
      "name": "API Pagos /health",
      "url": "https://api.example.com/health",
      "httpMethod": "GET",
      "intervalSeconds": 300,
      "timeoutMs": 10000,
      "status": "up",
      "isPaused": false,
      "lastCheckedAt": "2026-11-30T18:00:00Z",
      "lastTotalMs": 142,
      "uptime24hPercent": 99.9,
      "sslDaysRemaining": 45,
      "createdAt": "2026-11-30T16:00:00Z"
    }
  ]
}
```
- `projectId`, `lastCheckedAt`, `lastTotalMs`, `uptime24hPercent`, `sslDaysRemaining`: *nullable*.
- `status`: `"pending"` | `"up"` | `"degraded"` | `"down"` | `"paused"`. `"pending"` means the monitor is not paused and has no check yet (`lastCheckedAt` is `null`); a new monitor gets its first scheduled check within seconds. Clients should show it as pending, not as up, and may poll the monitor every few seconds until the first result lands.

### `POST /api/teams/{teamId}/monitors`
Request:
```json
{
  "projectId": "3a7b2c1d-4e5f-4a6b-8c9d-0e1f2a3b4c5d",
  "name": "API Pagos /health",
  "url": "https://api.example.com/health",
  "httpMethod": "GET",
  "headers": {
    "Authorization": "Bearer secret-token"
  },
  "body": null,
  "intervalSeconds": 300,
  "timeoutMs": 10000,
  "assertions": [
    {
      "type": "statusCode",
      "target": null,
      "operator": "equals",
      "expectedValue": "200",
      "severity": "down"
    },
    {
      "type": "maxLatencyMs",
      "target": null,
      "operator": "lessThanOrEqual",
      "expectedValue": "500",
      "severity": "degraded"
    }
  ]
}
```
- `name`: 1–120 characters.
- `url`: valid `http://` or `https://` absolute URL (max 2048 chars).
- `httpMethod`: `"GET"` | `"POST"` | `"PUT"` | `"PATCH"` | `"DELETE"` | `"HEAD"`.
- `intervalSeconds`: `300` to `86400` (default `300`). Five minutes is the free-plan floor ([ADR 0006](adr/0006-basic-sql-and-free-plan-limits.md)); shorter intervals are reserved for future paid plans.
- `timeoutMs`: `1000` to `30000` (default `10000`).
- `headers`: *nullable* object (`Record<string, string>`, max 20 headers and 16 KiB in total, names plus values); encrypted at rest.
- `body`: *nullable* string (max 64 KiB in UTF-8); encrypted at rest.
- `201 Created` (`Location: /api/teams/{teamId}/monitors/{monitorId}`): returns `MonitorDetail` (same shape as `GET /api/teams/{teamId}/monitors/{monitorId}`).
- `409 Conflict`: the team already has 20 monitors, paused ones included (`detail`: `"El equipo ha alcanzado el límite de 20 monitores."`).

### `GET /api/teams/{teamId}/monitors/{monitorId}`
`200 OK`
```json
{
  "monitorId": "7c6d5e4f-3a2b-4c1d-8e9f-0a1b2c3d4e5f",
  "projectId": "3a7b2c1d-4e5f-4a6b-8c9d-0e1f2a3b4c5d",
  "name": "API Pagos /health",
  "url": "https://api.example.com/health",
  "httpMethod": "GET",
  "headerNames": ["Authorization"],
  "hasBody": false,
  "intervalSeconds": 300,
  "timeoutMs": 10000,
  "status": "up",
  "isPaused": false,
  "lastCheckedAt": "2026-11-30T18:00:00Z",
  "lastTotalMs": 142,
  "uptime24hPercent": 99.9,
  "sslDaysRemaining": 45,
  "sslIssuer": "CN=R11, O=Let's Encrypt, C=US",
  "sslExpiresAt": "2027-01-14T18:00:00Z",
  "assertions": [
    {
      "assertionId": "8f7e6d5c-4b3a-4c2d-9e1f-0a1b2c3d4e5f",
      "type": "statusCode",
      "target": null,
      "operator": "equals",
      "expectedValue": "200",
      "severity": "down"
    }
  ],
  "createdAt": "2026-11-30T16:00:00Z"
}
```

### `PATCH /api/teams/{teamId}/monitors/{monitorId}`
Partial update of `projectId`, `name`, `url`, `httpMethod`, `headers` (replaces all headers if provided; `{}` clears), `body` (replaces if provided; `null` clears), `intervalSeconds`, `timeoutMs`, `isPaused`, and `assertions` (replaces full list if provided).
- Stored `headers` and `body` belong to the server they were written for. When `url` changes to another scheme, host or port, the ones not sent in the same request are deleted. Changing only the path or query keeps them.
- Pausing sets `status = "paused"`; resuming sets `nextRunAtUtc = now` so the worker picks it up immediately.
- `intervalSeconds` follows the same `300`–`86400` range as on create (`400` otherwise).
- `200 OK`: updated `MonitorDetail`.
- `404 Not Found`.

### `DELETE /api/teams/{teamId}/monitors/{monitorId}`
Deletes the monitor, its assertions, and its check history.
- `204 No Content`.
- `404 Not Found`.

---

## Checks

### `POST /api/teams/{teamId}/monitors/{monitorId}/check-now`
Executes an immediate cloud check through the SSRF-protected check engine, persists the `CheckResult`, updates the monitor's current status/SSL metadata, and returns the result.

`200 OK`
```json
{
  "checkResultId": 1042,
  "monitorId": "7c6d5e4f-3a2b-4c1d-8e9f-0a1b2c3d4e5f",
  "executedAt": "2026-11-30T18:05:00Z",
  "status": "up",
  "httpStatusCode": 200,
  "dnsMs": 12,
  "tcpMs": 18,
  "tlsMs": 34,
  "ttfbMs": 68,
  "totalMs": 142,
  "sslDaysRemaining": 45,
  "errorSummary": null
}
```
- `httpStatusCode`, `dnsMs`, `tcpMs`, `tlsMs`, `ttfbMs`, `sslDaysRemaining`, `errorSummary`: *nullable*.
- `errorSummary` is at most 120 characters in check results, here and in the list below. The incident has the full text (up to 1000).
- `404 Not Found`.
- `429 Too Many Requests`: the caller has already run 10 on-demand checks today (UTC), across all their teams and monitors ([ADR 0006](adr/0006-basic-sql-and-free-plan-limits.md)). `detail`: `"Has alcanzado el límite de 10 comprobaciones manuales al día. Se renueva a las 00:00 UTC."`. The limit is per user, not per team, so creating teams does not reset it. Scheduled checks and "Test from my device" (which runs on the phone) do not count.

### `GET /api/teams/{teamId}/monitors/{monitorId}/checks`
Lists recent check results for the monitor, newest first.
- Query parameter `limit`: `1`–`200` (default `50`).

`200 OK`
```json
{
  "checks": [
    {
      "checkResultId": 1042,
      "monitorId": "7c6d5e4f-3a2b-4c1d-8e9f-0a1b2c3d4e5f",
      "executedAt": "2026-11-30T18:05:00Z",
      "status": "up",
      "httpStatusCode": 200,
      "dnsMs": 12,
      "tcpMs": 18,
      "tlsMs": 34,
      "ttfbMs": 68,
      "totalMs": 142,
      "sslDaysRemaining": 45,
      "errorSummary": null
    }
  ]
}
```

---

## Incidents

Incidents are opened automatically when a monitor transitions from `up` to `down` or `degraded` (after confirmation retries for scheduled checks), escalated if an open `degraded` incident transitions to `down`, and resolved automatically when a subsequent check succeeds (`up`).

Each incident stores two bounded response snapshots for mobile diffing:
- `lastOkSnapshot` (*nullable*): the last `up` response observed before the incident opened (null if the monitor had never succeeded before failing, or after its retention).
- `failureSnapshot` (*nullable*): the failed response that opened (or escalated) the incident (null if the failure happened before any HTTP response was received, e.g., DNS/TLS/timeout error, or after its retention).

Snapshots contain only **response** data (status code, response headers, and response body truncated to at most 16 KiB UTF-8). Sensitive monitor request headers/bodies are never stored in snapshots. Response headers are limited to 8 KiB of JSON; the ones that don't fit are left out.

**Retention** ([ADR 0015](adr/0015-storage-retention-and-size-limits.md)): snapshots are deleted 30 days after the incident is resolved, and only the 10 newest incidents of each monitor keep them. After that both snapshots are `null` and the rest of the incident is unchanged. Each monitor keeps its 100 newest incidents; older resolved ones are deleted (`404`).

### `GET /api/teams/{teamId}/incidents`
Lists incidents belonging to the team, newest `startedAt` first.
- Optional query parameters:
  - `monitorId`: filter by monitor UUID.
  - `status`: `open` or `resolved`.
  - `limit`: `1`–`100` (default `50`).

`200 OK`
```json
{
  "incidents": [
    {
      "incidentId": "4a3b2c1d-5e6f-4a7b-8c9d-0e1f2a3b4c5d",
      "monitorId": "7c6d5e4f-3a2b-4c1d-8e9f-0a1b2c3d4e5f",
      "monitorName": "Checkout API",
      "status": "open",
      "severity": "down",
      "errorSummary": "HTTP status was 503, expected 200.",
      "startedAt": "2026-12-01T14:10:00Z",
      "resolvedAt": null,
      "acknowledgedAt": "2026-12-01T14:12:30Z",
      "acknowledgedBy": {
        "userId": "6b1d2c8e-5f0a-4c1e-9a7b-2d3e4f5a6b7c",
        "displayName": "Ada Lovelace"
      }
    }
  ]
}
```
- `status`: `open` | `resolved`.
- `severity`: `down` | `degraded`.
- `errorSummary`, `resolvedAt`, `acknowledgedAt`, `acknowledgedBy`: *nullable*.
- `404 Not Found` if the team does not exist or the caller is not a member.

### `GET /api/teams/{teamId}/incidents/{incidentId}`
Returns full incident details including the `lastOkSnapshot` and `failureSnapshot` for side-by-side diffing.

`200 OK`
```json
{
  "incidentId": "4a3b2c1d-5e6f-4a7b-8c9d-0e1f2a3b4c5d",
  "monitorId": "7c6d5e4f-3a2b-4c1d-8e9f-0a1b2c3d4e5f",
  "monitorName": "Checkout API",
  "monitorUrl": "https://api.example.com/v1/checkout/health",
  "status": "open",
  "severity": "down",
  "errorSummary": "HTTP status was 503, expected 200.",
  "startedAt": "2026-12-01T14:10:00Z",
  "resolvedAt": null,
  "acknowledgedAt": null,
  "acknowledgedBy": null,
  "lastOkSnapshot": {
    "capturedAt": "2026-12-01T14:09:00Z",
    "httpStatusCode": 200,
    "headers": {
      "content-type": "application/json",
      "x-region": "westeurope"
    },
    "body": "{\"status\":\"ok\",\"db\":\"connected\"}",
    "bodyTruncated": false
  },
  "failureSnapshot": {
    "capturedAt": "2026-12-01T14:10:00Z",
    "httpStatusCode": 503,
    "headers": {
      "content-type": "application/json",
      "retry-after": "30"
    },
    "body": "{\"status\":\"error\",\"code\":\"DB_POOL_EXHAUSTED\"}",
    "bodyTruncated": false
  }
}
```
- `lastOkSnapshot`, `failureSnapshot`, `errorSummary`, `resolvedAt`, `acknowledgedAt`, `acknowledgedBy`: *nullable*.
- Inside a snapshot, `httpStatusCode` is *nullable* (null on transport/DNS/TLS errors before an HTTP status was received), `headers` is a JSON object (`{}` if none), `body` is a string (`""` if empty), and `bodyTruncated` is a boolean.
- `404 Not Found` if the team or incident does not exist or the caller is not a member.

### `POST /api/teams/{teamId}/incidents/{incidentId}/acknowledge`
Acknowledges an open incident on behalf of the signed-in team member (both `admin` and `member` roles may acknowledge).
- Calling it on an already-acknowledged open incident is idempotent and returns `200 OK` with the existing acknowledgement unchanged.
- Calling it on a `resolved` incident returns `409 Conflict` with a localized `detail` (e.g., `"The incident is already resolved."` / `"El incidente ya está resuelto."`).
- `200 OK`: updated `IncidentDetail`.
- `404 Not Found`.

---

## Monitor Hourly Stats

### `GET /api/teams/{teamId}/monitors/{monitorId}/stats`
Returns hourly rolled-up statistics (`MonitorHourlyStats`) for a monitor, oldest `bucketStart` first, for latency and uptime charts.
- Optional query parameter `hours`: `1`–`720` (default `24`).

`200 OK`
```json
{
  "monitorId": "7c6d5e4f-3a2b-4c1d-8e9f-0a1b2c3d4e5f",
  "hours": 24,
  "buckets": [
    {
      "bucketStart": "2026-12-01T13:00:00Z",
      "totalChecks": 60,
      "upChecks": 59,
      "degradedChecks": 1,
      "downChecks": 0,
      "uptimePercent": 98.33,
      "avgTotalMs": 148,
      "p95TotalMs": 290,
      "maxTotalMs": 412
    }
  ]
}
```
- `404 Not Found` if the team or monitor does not exist or the caller is not a member.

---

## Push Notifications (FCM)

When an incident opens, escalates (`degraded` → `down`), resolves, or a monitor certificate crosses an expiry threshold (`14`, `7`, or `1` days remaining), `Yuzuy.Worker` dispatches push notifications to every team member's registered devices (`PUT /api/me/devices/{installationId}`), **skipping users whose local wall-clock time** (in their IANA `timeZone`) falls inside `[quietHoursStart, quietHoursEnd)`.

Every FCM message includes a `data` map with string values for mobile deep-linking:
```json
{
  "type": "incident_opened",
  "teamId": "0c9a7e52-3b1f-4d6a-8e2c-1f2a3b4c5d6e",
  "monitorId": "7c6d5e4f-3a2b-4c1d-8e9f-0a1b2c3d4e5f",
  "incidentId": "4a3b2c1d-5e6f-4a7b-8c9d-0e1f2a3b4c5d"
}
```
- `type`: `incident_opened` | `incident_escalated` | `incident_resolved` | `ssl_expiring`.
- `incidentId` is omitted (or empty) for `ssl_expiring`.

---

## Email alerts

The worker emails the same events as [push](#push-notifications-fcm) (`incident_opened`, `incident_escalated`, `incident_resolved`, `ssl_expiring`) to every team member whose `emailAlertsEnabled` is `true`, from `alertas@getyuzuy.com` ([ADR 0009](adr/0009-email-alerts-with-acs.md)). Quiet hours do not apply to email. Emails never include the monitor URL, headers or response bodies.

Each email carries a "Dejar de recibir alertas por email" link to `https://app.getyuzuy.com/baja?token={token}` (a web page that asks for confirmation) and the headers:

```text
List-Unsubscribe: <https://api.getyuzuy.com/api/email/unsubscribe?token={token}>
List-Unsubscribe-Post: List-Unsubscribe=One-Click
```

### `POST /api/email/unsubscribe?token={token}`
Turns email alerts off for the user the token belongs to. **No authentication**: the token is the credential, and it can only do this.

- `token`: opaque, URL-safe, issued by the API for one user. It does not expire.
- Any request body is ignored (mail clients send `List-Unsubscribe=One-Click` as a form body, RFC 8058).
- `204 No Content`: email alerts are off. Idempotent: repeating it, or a user that already turned them off, also returns `204`.
- `400 Bad Request`: missing or invalid token. A token whose user no longer exists also returns `204`, so tokens reveal nothing about accounts.

---

## Upcoming Phases (routes reserved)

- **Phase 2:** Heartbeats (`POST /hb/{token}`), external team alert channels (`/api/teams/{teamId}/alert-channels`), manual remediation webhooks.

---

## Changelog

- **2026-12-27:** `PATCH .../monitors/{monitorId}` deletes the stored `headers` and `body` not sent in the same request when `url` changes to another scheme, host or port. Removing or demoting an admin cancels the open invitations they sent for the team. No shape changes.
- **2026-12-27:** JSONPath and device limits ([ADR 0012](adr/0012-account-and-request-limits.md)): a JSONPath accepts one `..` (was two) and at most four `@`, and is evaluated on up to 20,000 JSON values; each user keeps 10 push devices and a `pushToken` belongs to one installation. No shape changes.
- **2026-12-27:** Storage retention and size limits ([ADR 0015](adr/0015-storage-retention-and-size-limits.md)): incident snapshots become `null` 30 days after the incident is resolved or beyond the 10 newest incidents of a monitor, each monitor keeps its 100 newest incidents, `errorSummary` in check results is at most 120 characters, and monitor `headers` are limited to 16 KiB in total and `body` to 64 KiB in UTF-8 (`400`). No shape changes.
- **2026-12-23:** Account and request limits ([ADR 0012](adr/0012-account-and-request-limits.md)): at most 5 teams per user (`409` on create and on accepting an invitation), 20 members plus open invitations per team and 20 projects per team (`409`), a request rate per user (`429` with `Retry-After` on any endpoint) and a 1 MB body limit (`413`). Nobody loses what they already have.
- **2026-12-14:** `DELETE /api/me` also deletes the user from Microsoft Entra External ID, permanently, through Microsoft Graph from the worker ([ADR 0011](adr/0011-delete-the-entra-user.md)). The response is unchanged.
- **2026-12-14:** `timeZone` stays a non-null string in `GET /api/me` (`"UTC"` until set) because released app versions cannot read `null`; the new `timeZoneChosen` boolean says whether the user has set one ([ADR 0010](adr/0010-language-and-device-defaults.md)).
- **2026-12-14:** Language and device defaults ([ADR 0010](adr/0010-language-and-device-defaults.md)): user-facing `409`/`429` `detail` messages follow `Accept-Language` (`en`/`es`) instead of always being Spanish; nullable `language` (`"en"`/`"es"`) in `GET /api/me` and optional in `PATCH /api/me`; `timeZone` is now nullable (new users start with `null` instead of `"UTC"`, and existing `"UTC"` users are reset to `null`) and the client sends the device value once while it is `null`. Push notifications and alert emails follow `language`.
- **2026-12-09:** Email alerts ([ADR 0009](adr/0009-email-alerts-with-acs.md)): `emailAlertsEnabled` in `GET /api/me` (default `true`) and optional in `PATCH /api/me`, plus the unauthenticated `POST /api/email/unsubscribe?token=` for the link and one-click header in each alert email.
- **2026-12-08:** Monitor `status` (list and detail) can be `"pending"` until the first check of a monitor that is not paused, and the list accepts `?status=pending`. Monitors created before this change that were never checked become pending. Clients that don't know it should treat it as unknown, not as up.
- **2026-12-07:** Removed `POST /api/auth/reviewer` and the API-issued reviewer tokens ([ADR 0005](adr/0005-store-reviewer-access.md), superseded by [ADR 0008](adr/0008-email-password-sign-in.md)). Store reviewers now sign in with an ordinary Entra email + password account.
- **2026-12-04:** `POST .../check-now` is limited to 10 calls per user per UTC day and returns `429 Too Many Requests` with a Spanish `detail` beyond that ([ADR 0006](adr/0006-basic-sql-and-free-plan-limits.md)).
- **2026-12-04:** Free-plan limits ([ADR 0006](adr/0006-basic-sql-and-free-plan-limits.md)): `intervalSeconds` is now `300`–`86400` (default `300`, was `30`–`86400`, default `60`), and a team can have at most 20 monitors (`409` on create). Existing monitors under five minutes are moved to five minutes by a migration; teams already over 20 keep their monitors but cannot create more.
- **2026-12-04:** `POST /api/auth/reviewer` now takes only `email`; the password is gone. Reviewer access stays off by default and is switched off once the store review ends.
- **2026-12-03:** Added `POST /api/auth/reviewer` (off by default) so store reviewers and closed-test testers can sign in without the Entra email code, plus its demo-data seeding.
- **2026-12-02:** Added `DELETE /api/me` for permanent in-app account deletion (Google Play User Data compliance).
- **2026-12-01:** Defined Phase 1.3 contract for Incidents (`GET /incidents`, `GET /incidents/{incidentId}` with `lastOkSnapshot`/`failureSnapshot` diff payloads, `POST /acknowledge`), Monitor Hourly Stats (`GET /monitors/{monitorId}/stats`), and FCM push notification data payload.
- **2026-11-30:** Defined full Phase 1.2 contract for Projects, Monitors, Assertions (write-only encrypted headers/body), on-demand `check-now`, and CheckResults with DNS/TCP/TLS/TTFB timings and SSL metadata.
- **2026-11-30:** Defined full Phase 1.1 contract for Auth, `GET/PATCH /api/me`, FCM device registration (`PUT/DELETE /api/me/devices/{installationId}`), Teams, Members, and email-verified Invitations.
- **2026-11-30:** Initial Phase 0 baseline contract (`GET /health`).
