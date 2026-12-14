# ADR 0011: Delete the Entra user with the account

- **Status:** Accepted
- **Date:** 2026-12-14

## Context

`DELETE /api/me` deletes the profile and its data from the database, but the user still exists in the Microsoft Entra External ID tenant (`yuzuy`): their email, display name and sign-in history stay there. Google Play's account deletion policy, and our own privacy policy, promise that deleting the account deletes the user's data, so the Entra user has to go too.

Only Microsoft Graph can delete Entra users. Checked on Microsoft Learn on 2026-12-14:

| Call | What it does | Application permission (least privileged) |
|---|---|---|
| `DELETE /users/{id}` | Soft delete: the user goes to the recycle bin for 30 days | `User.ReadWrite.All` |
| `DELETE /directory/deletedItems/{id}` | Permanent delete from the recycle bin | `User.DeleteRestore.All` |

`User.ReadWrite.All` alone cannot delete users with admin roles. That is fine here, because Yuzuy users never have directory roles.

The user's `id` in Graph is the `oid` claim we already store as `Users.EntraOid`.

## Decision

- **App registration `yuzuy-graph`** in the External ID tenant, separate from `yuzuy-api` and `yuzuy-android`, with only the two application permissions above and admin consent. It is used only by the worker.
- **Client credentials with a client secret.** A managed identity can't be used directly: it lives in the Azure subscription's workforce tenant, not in the External ID tenant.
  - Local: one secret per developer machine (`local-dev`), stored in `dotnet user-secrets` of `Yuzuy.Worker` as `Graph:TenantId`, `Graph:ClientId` and `Graph:ClientSecret`.
  - Azure: a separate secret, stored in Key Vault and injected into `yuzuy-worker` as `Graph__ClientSecret` through a Key Vault reference (managed identity), like the Firebase service account. The tenant and client IDs are Bicep parameters.
  - Secrets expire (24 months at most). The expiry date goes in the infra README. A certificate, or federating a managed identity with a multi-tenant app, can replace the secret later without changing this design.
- **Outbox, not a synchronous call.** `DELETE /api/me` writes an `IdentityDeletions` row (`EntraOid`, attempts, next attempt) in the same transaction that removes the user, and still answers `204` at once. The worker sends both Graph calls and removes the row when they succeed. A `404` from either call counts as done, so a retry after a partial success is safe. On a failure it retries with backoff (1 min, then doubling up to 6 h) and logs an error after 5 attempts, but keeps trying. Graph being down never blocks or fails an account deletion, and no deletion is lost if the worker restarts.
- **Without `Graph` configuration** (tests, local runs without the secret) the worker doesn't send anything and the rows stay pending, so a developer machine never deletes real Entra users by accident.
- **Signing in again before the worker runs** (seconds to minutes) creates a fresh, empty profile. The worker then deletes the Entra user anyway, so that session ends at the next token renewal. This is accepted: the user asked to delete the account.

## Consequences

- Deleting the account removes the user's data from both our database and Entra. Signing up again with the same email starts from scratch.
- One more secret to rotate, kept in Key Vault and never in git or app settings.
- `yuzuy-graph` can delete any user in the External ID tenant. Only the worker holds its secret, and the worker only deletes `oid`s that a signed-in user asked to delete for themselves.
