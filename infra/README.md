# Yuzuy Infrastructure (Azure)

Infrastructure-as-Code for deploying Yuzuy to Microsoft Azure using Bicep and Microsoft Entra External ID (CIAM).

> Resource API versions in [`main.bicep`](main.bicep) were verified against Bicep CLI `0.49.2` on `2026-12-01`.

## What `main.bicep` provisions

- **Log Analytics Workspace** + **Application Insights** for container logs and OpenTelemetry (`APPLICATIONINSIGHTS_CONNECTION_STRING`).
- **Two User-Assigned Managed Identities** (`yuzuy-<env>-api-id`, `yuzuy-<env>-worker-id`) — zero connection-string passwords or storage keys.
- **Azure Key Vault** (RBAC-enabled, soft delete, optional purge protection) + RSA 2048 **`dataprotection`** key for wrapping ASP.NET Core Data Protection keys (`DataProtection__KeyVaultKeyId`).
- **Azure SQL Server** (Entra-only authentication) + **database `yuzuydb` on the Basic DTU tier** (5 DTU, 2 GB, fixed price; `sqlSkuName` scales it to `S0`/`S1`). See [ADR 0006](../docs/adr/0006-basic-sql-and-free-plan-limits.md).
- **Azure Storage Account** (Shared Key access disabled) + **`alerts` queue** with `Storage Queue Data Contributor` RBAC assignments.
- **Azure Communication Services Email** (`emailDomainName`, default `getyuzuy.com`): an Email Communication Service with the customer-managed domain and sender `alertas@`, engagement tracking off, data in Europe, and a Communication Service the worker identity can send through (*Communication and Email Service Owner* on that resource only). See [ADR 0009](../docs/adr/0009-email-alerts-with-acs.md).
- **Azure Container Apps Environment** running:
  - **`yuzuy-<env>-api`**: external HTTPS ingress on port `8080`, `/alive` + `/health` probes, Entra JWT auth.
  - **`yuzuy-<env>-worker`**: background check engine (`workerMinReplicas`), no public ingress. Skipped entirely when `deployWorker = false`.

## 1. Bootstrap Entra External ID apps

After creating the `yuzuy` Entra External ID (CIAM) tenant and its `signup-signin` user flow in the Entra portal (**Email with password** + self-service password reset; see [ADR 0008](../docs/adr/0008-email-password-sign-in.md) for the exact steps):

```bash
az login --tenant <CIAM_TENANT_ID> --allow-no-subscriptions
./infra/scripts/bootstrap-entra-apps.sh --tenant <CIAM_TENANT_ID> --subdomain yuzuy
```

The script is idempotent and prints the exact values for `dotnet user-secrets`, `mobile/config/azure.json` (gitignored), and Bicep parameters.

## 2. Deploy Azure resources

Copy [`main.bicepparam.example`](main.bicepparam.example) to a gitignored local parameter file (for example `infra/main.prod.bicepparam` or pass parameters via CLI):

```bash
az login
az group create --name rg-yuzuy --location francecentral
az deployment group create \
  --resource-group rg-yuzuy \
  --template-file infra/main.bicep \
  --parameters infra/main.prod.bicepparam
```

### Current state

Deployed to **`rg-yuzuy`** (`francecentral`) on 2026-12-05 for Play Store closed testing. The deleted vaults of `rg-yuzuy-prod` and `rg-yuzuy-prod-fr` stay soft-deleted with purge protection until 2027-03-03, so those resource group names can't be reused before then. `rg-yuzuy-identity` holds the Entra External ID tenant.

`keyVaultOwnerObjectId` (your `az ad signed-in-user show --query id`) gives that user *Key Vault Secrets Officer* on the vault, so the owner can upload the secrets below.

### Cost

Production goes to `francecentral`. The database runs on **Azure SQL Basic** (≈ €5.6/month there, checked 2026-12-04), decided in [ADR 0006](../docs/adr/0006-basic-sql-and-free-plan-limits.md): serverless never auto-pauses under a 24/7 check worker, so the free offer runs out in days and the overage costs about €217/month.

- The free-plan limits (intervals of five minutes or more, 20 monitors per team) keep the load within Basic's 5 DTU and 2 GB.
- If it falls short, set `sqlSkuName = 'S0'` (≈ €16.8/month) and redeploy: scaling up is online, with no migration.
- The worker needs `workerMinReplicas = 1` for 24/7 checks. `deployWorker = false` parks the check engine.

## 3. One-time Azure SQL Managed Identity grants

Connect to `yuzuydb` as the Entra SQL administrator (`sqlEntraAdminLogin`) and grant the two Managed Identities access:

If an older deployment left identities with the same display name, add `WITH OBJECT_ID = '<principalId>'` to each `CREATE USER` (see `az identity show --query principalId`).

```sql
CREATE USER [yuzuy-prod-api-id] FROM EXTERNAL PROVIDER;
ALTER ROLE db_datareader ADD MEMBER [yuzuy-prod-api-id];
ALTER ROLE db_datawriter ADD MEMBER [yuzuy-prod-api-id];
ALTER ROLE db_ddladmin   ADD MEMBER [yuzuy-prod-api-id];

CREATE USER [yuzuy-prod-worker-id] FROM EXTERNAL PROVIDER;
ALTER ROLE db_datareader ADD MEMBER [yuzuy-prod-worker-id];
ALTER ROLE db_datawriter ADD MEMBER [yuzuy-prod-worker-id];
```

## 4. Serve the API at `api.getyuzuy.com`

The app's `API_BASE_URL` is `https://api.getyuzuy.com`, so it never changes when the infrastructure moves. The landing page keeps the apex domain.

1. In Cloudflare DNS for `getyuzuy.com`, add (both **DNS only**, grey cloud: the managed certificate is validated through the CNAME):
   - `CNAME` `api` → the `apiFqdn` deployment output.
   - `TXT` `asuid.api` → the `customDomainVerificationId` deployment output.
2. Add the hostname and let Container Apps issue a free managed certificate:

   ```bash
   az containerapp hostname add -g rg-yuzuy -n yuzuy-prod-api --hostname api.getyuzuy.com
   az containerapp hostname bind -g rg-yuzuy -n yuzuy-prod-api --hostname api.getyuzuy.com \
     --environment <CONTAINER_APPS_ENV_NAME> --validation-method CNAME
   az containerapp env certificate list -g rg-yuzuy -n <CONTAINER_APPS_ENV_NAME> --managed-certificates-only -o table
   ```

3. Set `apiCustomDomainName = 'api.getyuzuy.com'` and `apiCustomDomainCertificateName = '<certificate name>'` in the parameter file, so later deployments keep the binding instead of removing it.

## 5. Optional: Enable FCM push notifications via Key Vault

Upload the Firebase service account JSON as a Key Vault secret and re-deploy with `fcmServiceAccountSecretName = 'firebase-service-account'`:

```bash
az keyvault secret set \
  --vault-name <KEY_VAULT_NAME> \
  --name firebase-service-account \
  --file /path/to/firebase-service-account.json
```

`yuzuy-prod-worker` reads the secret via its User-Assigned Managed Identity (`Key Vault Secrets User`) and receives it as `Firebase__CredentialsJson`.

## 6. Turn on alert emails (ACS Email)

Alert emails ([ADR 0009](../docs/adr/0009-email-alerts-with-acs.md)) need `getyuzuy.com` verified in Azure Communication Services. It takes two deployments because ACS only links a domain once its DNS records check out. Until step 4 the worker only logs alert emails.

1. Deploy with the defaults (`emailDomainName = 'getyuzuy.com'`, `emailDomainVerified = false`). This creates the email service, the domain and the sender, but sends nothing.
2. Read the records ACS wants:

   ```bash
   az deployment group show -g rg-yuzuy -n main --query properties.outputs.emailDomainVerificationRecords.value
   ```

3. In Cloudflare DNS for `getyuzuy.com` add them as **DNS only**:
   - `TXT` `@` with the `Domain` value (`ms-domain-verification=...`).
   - `TXT` `@` with the `SPF` value. A domain can have **only one** SPF record: if one exists already, add `include:spf.protection.outlook.com` to it instead of creating a second.
   - The two `CNAME` records of `DKIM` and `DKIM2` (`selector1-azurecomm-prod-net._domainkey`, `selector2-...`).
   - `TXT` `_dmarc` with `v=DMARC1; p=none; rua=mailto:<your address>`. ACS doesn't check it, but Gmail and Yahoo expect it. Move to `p=quarantine` once the reports show SPF and DKIM passing.

   Then ask ACS to verify each one (needs the `communication` CLI extension) and wait until all show `Verified`:

   ```bash
   for type in Domain SPF DKIM DKIM2; do
     az communication email domain initiate-verification -g rg-yuzuy \
       --email-service-name <emailServiceName output> --domain-name getyuzuy.com --verification-type $type
   done
   az communication email domain show -g rg-yuzuy --email-service-name <emailServiceName output> \
     --domain-name getyuzuy.com --query verificationStates
   ```

4. Redeploy with `emailDomainVerified = true`. That links the domain and gives `yuzuy-<env>-worker` `Email__AcsEndpoint` and `Email__SenderAddress`, which switch it from logging to sending.

The default sending limit for a custom domain is 30 emails a minute and 100 an hour per subscription; the worker paces itself at 25 a minute. Ask for a quota increase (support request, *Service and subscription limits*) before opening the beta to more users.

Before the first real email, the privacy policy has to name ACS as a processor of the email address (ADR 0009).

## 7. Delete Entra users with deleted accounts (Microsoft Graph)

`DELETE /api/me` queues the user's Entra External ID account, and `yuzuy-<env>-worker` deletes it for good through Microsoft Graph ([ADR 0011](../docs/adr/0011-delete-the-entra-user.md)). It uses the `yuzuy-graph` app registration in the External ID tenant, with the **application** permissions `User.ReadWrite.All` and `User.DeleteRestore.All` and admin consent. Until this is set up the rows wait in `IdentityDeletions` and nothing is lost.

1. In `yuzuy-graph` → *Certificates & secrets*, create a client secret only for production (never reuse the `local-dev` one) and write down its expiry date.
2. Store it in Key Vault:

   ```bash
   az keyvault secret set --vault-name <KEY_VAULT_NAME> --name graph-client-secret \
     --expires <expiry date, e.g. 2027-06-14T00:00:00Z> --value "$(cat /path/to/secret-file)"
   ```

3. Redeploy with `graphClientId = '<yuzuy-graph client ID>'` and `graphClientSecretName = 'graph-client-secret'`. The worker gets `Graph__TenantId` (from `entraTenantId`), `Graph__ClientId` and `Graph__ClientSecret`, and logs a warning at startup while they are missing.

Before the secret expires, create a new one, update the Key Vault secret and restart the worker revision. After five failed attempts in a row each new failure is logged as an error, so an expired secret shows up in the worker alerts.

Locally, put the same three settings in the worker's user-secrets (`Graph:TenantId`, `Graph:ClientId`, `Graph:ClientSecret`).
