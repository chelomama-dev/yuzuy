# Yuzuy Infrastructure (Azure)

Infrastructure-as-Code for deploying Yuzuy to Microsoft Azure using Bicep and Microsoft Entra External ID (CIAM).

> Resource API versions in [`main.bicep`](main.bicep) were verified against Bicep CLI `0.49.2` on `2026-12-01`.

## What `main.bicep` provisions

- **Log Analytics Workspace** + **Application Insights** for container logs and OpenTelemetry (`APPLICATIONINSIGHTS_CONNECTION_STRING`).
- **Two User-Assigned Managed Identities** (`yuzuy-<env>-api-id`, `yuzuy-<env>-worker-id`) — zero connection-string passwords or storage keys.
- **Azure Key Vault** (RBAC-enabled, soft delete, optional purge protection) + RSA 2048 **`dataprotection`** key for wrapping ASP.NET Core Data Protection keys (`DataProtection__KeyVaultKeyId`).
- **Azure SQL Server** (Entra-only authentication) + **Serverless database `yuzuydb`** (`GP_S_Gen5_2` on the **Azure SQL free tier** by default: 100,000 vCore-seconds and 32 GB per month, auto-pause after 15 idle minutes).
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

### Cost: free tier, parked and live

Production goes to `francecentral`. That is the region of this subscription's other free tier databases, and Azure keeps all free tier databases of a subscription in one region. The free tier can only be chosen when a database is **created**: an existing database cannot be converted (checked 2026-12-03).

A serverless database only pauses after 15 minutes without any query, and the allowance only covers about 55 hours a month at the minimum 0.5 vCore. So the bill depends on how often something touches SQL:

- **Parked (current prod setting):** `deployWorker = false`, `apiMinReplicas = 0`. The API wakes the database only while someone uses the app. Cost is about zero.
- **Worker on, no active monitors:** the scheduler sleeps until the next due check (at most 1 minute while monitors are active) and for `workerIdlePollInterval` (default 6 h) when none is, so the database can still pause. A brand-new first monitor may wait that long for its first scheduled check.
- **Live monitoring:** any active monitor keeps the database awake 24/7, and the free allowance runs out in a few days. With `sqlFreeLimitExhaustionBehavior = 'AutoPause'` the database then stops until the next month. For real 24/7 monitoring, move the database to a fixed-price tier (for example Basic DTU) or switch to `BillOverUsage` knowingly.

To deploy the worker, set `deployWorker = true` and redeploy. The Firebase secret must already be in this Key Vault.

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
