# Yuzuy Infrastructure (Azure)

Infrastructure-as-Code for deploying Yuzuy to Microsoft Azure using Bicep and Microsoft Entra External ID (CIAM).

> Resource API versions in [`main.bicep`](main.bicep) were verified against Bicep CLI `0.49.2` on `2026-12-01`.

## What `main.bicep` provisions

- **Log Analytics Workspace** + **Application Insights** for container logs and OpenTelemetry (`APPLICATIONINSIGHTS_CONNECTION_STRING`).
- **Two User-Assigned Managed Identities** (`yuzuy-<env>-api-id`, `yuzuy-<env>-worker-id`) — zero connection-string passwords or storage keys.
- **Azure Key Vault** (RBAC-enabled, soft delete, optional purge protection) + RSA 2048 **`dataprotection`** key for wrapping ASP.NET Core Data Protection keys (`DataProtection__KeyVaultKeyId`).
- **Azure SQL Server** (Entra-only authentication) + **database `yuzuydb` on the Basic DTU tier** (5 DTU, 2 GB, fixed price; `sqlSkuName` scales it to `S0`/`S1`). See [ADR 0006](../docs/adr/0006-basic-sql-and-free-plan-limits.md).
- **Azure Storage Account** (Shared Key access disabled) + **`alerts` queue** with `Storage Queue Data Contributor` RBAC assignments.
- **Azure Container Apps Environment** running:
  - **`yuzuy-<env>-api`**: external HTTPS ingress on port `8080`, `/alive` + `/health` probes, Entra JWT auth.
  - **`yuzuy-<env>-worker`**: background check engine (`workerMinReplicas`), no public ingress. Skipped entirely when `deployWorker = false`.

## 1. Bootstrap Entra External ID apps

After creating the `yuzuy` Entra External ID (CIAM) tenant and its `signup-signin` (email + OTP) user flow in the Entra portal:

```bash
az login --tenant <CIAM_TENANT_ID> --allow-no-subscriptions
./infra/scripts/bootstrap-entra-apps.sh --tenant <CIAM_TENANT_ID> --subdomain yuzuy
```

The script is idempotent and prints the exact values for `dotnet user-secrets`, `mobile/config/azure.json` (gitignored), and Bicep parameters.

## 2. Deploy Azure resources

Copy [`main.bicepparam.example`](main.bicepparam.example) to a gitignored local parameter file (for example `infra/main.prod.bicepparam` or pass parameters via CLI):

```bash
az login
az group create --name rg-yuzuy-prod-fr --location francecentral
az deployment group create \
  --resource-group rg-yuzuy-prod-fr \
  --template-file infra/main.bicep \
  --parameters infra/main.prod.bicepparam
```

### Current state and next deployment

**Nothing is deployed** (since 2026-12-03) until the app goes to Play Store testing. Only `rg-yuzuy-identity` (the Entra External ID tenant) is kept. When redeploying:

- **Use a new resource group name** (for example `rg-yuzuy`). Key Vault names derive from the resource group ID, and the deleted vaults of `rg-yuzuy-prod` and `rg-yuzuy-prod-fr` stay soft-deleted with purge protection for 90 days, so their names can't be reused until then.
- **Serve the API at `api.getyuzuy.com`** (Cloudflare DNS, DNS-only CNAME plus the `asuid` TXT record, Container Apps managed certificate), so the app's `API_BASE_URL` never changes again when the infrastructure moves. The landing page keeps the apex domain.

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

## 4. Optional: Enable FCM push notifications via Key Vault

Upload the Firebase service account JSON as a Key Vault secret and re-deploy with `fcmServiceAccountSecretName = 'firebase-service-account'`:

```bash
az keyvault secret set \
  --vault-name <KEY_VAULT_NAME> \
  --name firebase-service-account \
  --file /path/to/firebase-service-account.json
```

`yuzuy-prod-worker` reads the secret via its User-Assigned Managed Identity (`Key Vault Secrets User`) and receives it as `Firebase__CredentialsJson`.
