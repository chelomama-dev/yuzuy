# Yuzuy Infrastructure (Azure)

Infrastructure-as-Code for deploying Yuzuy to Microsoft Azure using Bicep and Microsoft Entra External ID (CIAM).

> Resource API versions in [`main.bicep`](main.bicep) were verified against Bicep CLI `0.49.2` on `2026-12-01`.

## What `main.bicep` provisions

- **Log Analytics Workspace** + **Application Insights** for container logs and OpenTelemetry (`APPLICATIONINSIGHTS_CONNECTION_STRING`).
- **Two User-Assigned Managed Identities** (`yuzuy-<env>-api-id`, `yuzuy-<env>-worker-id`) — zero connection-string passwords or storage keys.
- **Azure Key Vault** (RBAC-enabled, soft delete, optional purge protection) + RSA 2048 **`dataprotection`** key for wrapping ASP.NET Core Data Protection keys (`DataProtection__KeyVaultKeyId`).
- **Azure SQL Server** (Entra-only authentication) + **Serverless database `yuzuydb`** (`GP_S_Gen5_1`, auto-pause after `sqlAutoPauseDelayMinutes`, default 15 min).
- **Azure Storage Account** (Shared Key access disabled) + **`alerts` queue** with `Storage Queue Data Contributor` RBAC assignments.
- **Azure Container Apps Environment** running:
  - **`yuzuy-<env>-api`**: external HTTPS ingress on port `8080`, `/alive` + `/health` probes, Entra JWT auth.
  - **`yuzuy-<env>-worker`**: background check engine (`workerMinReplicas`), no public ingress.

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
az group create --name rg-yuzuy-prod --location westeurope
az deployment group create \
  --resource-group rg-yuzuy-prod \
  --template-file infra/main.bicep \
  --parameters infra/main.prod.bicepparam
```

### Cost: parked vs. live

The worker polls SQL every 2 seconds, so while it runs the serverless database never auto-pauses and bills compute 24/7. The Azure SQL free offer does not help here: it is not available in `spaincentral` (checked 2026-12-03), and its 100,000 vCore-seconds per month would run out in a few days with a 24/7 poller anyway.

- **Parked (current prod setting):** `apiMinReplicas = 0`, `workerMinReplicas = 0`. No checks run, the API scales to zero, and the database pauses after 15 idle minutes, so you only pay for storage. The first API call after a pause wakes the database, which takes about a minute, so that request may time out once.
- **Live (real monitoring):** `apiMinReplicas = 1`, `workerMinReplicas = 1`. Expect roughly 0.5 vCore of serverless SQL compute billed 24/7.

To switch without a full redeploy:

```bash
az containerapp update -g rg-yuzuy-prod -n yuzuy-prod-worker --min-replicas 1   # 0 to park
az containerapp update -g rg-yuzuy-prod -n yuzuy-prod-api    --min-replicas 1   # 0 to park
```

Keep the parameter file in sync so the next `az deployment group create` does not revert it.

## 3. One-time Azure SQL Managed Identity grants

Connect to `yuzuydb` as the Entra SQL administrator (`sqlEntraAdminLogin`) and grant the two Managed Identities access:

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
