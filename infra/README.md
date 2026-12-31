# Yuzuy Infrastructure (Azure)

Infrastructure-as-Code for deploying Yuzuy to Microsoft Azure using Bicep and Microsoft Entra External ID (CIAM).

> Resource API versions in [`main.bicep`](main.bicep) were verified against Bicep CLI `0.49.2` on `2026-12-01`.

## What `main.bicep` provisions

- **Log Analytics Workspace** + **Application Insights** for container logs, and for the requests, dependencies and warnings the apps send with OpenTelemetry (`APPLICATIONINSIGHTS_CONNECTION_STRING`). Traces are capped at one every two seconds per replica, so the request counts in the workbook are partial under load; the `Requests` platform metric counts them all.
- **Metric alerts** by email (with `alertEmail`): API 5xx, rejected (4xx) requests, restarts, SQL DTU, and SQL storage.
- **Two User-Assigned Managed Identities** (`yuzuy-<env>-api-id`, `yuzuy-<env>-worker-id`) — zero connection-string passwords or storage keys.
- **Azure Key Vault** (RBAC-enabled, soft delete, optional purge protection) + RSA 2048 **`dataprotection`** key for wrapping ASP.NET Core Data Protection keys (`DataProtection__KeyVaultKeyId`).
- **Azure SQL Server** (Entra-only authentication) + **database `yuzuydb` on the Basic DTU tier** (5 DTU, 2 GB, fixed price; `sqlSkuName` scales it to `S0`/`S1`).
- **Azure Storage Account** (Shared Key access disabled) + **`alerts` queue**, reserved for Phase 3. Nothing uses it, so no identity has access to it.
- **Azure Communication Services Email** (`emailDomainName`, default `getyuzuy.com`): an Email Communication Service with the customer-managed domain and sender `alertas@`, engagement tracking off, data in Europe, and a Communication Service the worker identity can send through (*Communication and Email Service Owner* on that resource only).
- **Delete locks** on the database and the Key Vault.
- **Azure Container Apps Environment** running:
  - **`yuzuy-<env>-api`**: external HTTPS ingress on port `8080`, `/alive` + `/health` probes, Entra JWT auth.
  - **`yuzuy-<env>-worker`**: background check engine (`workerMinReplicas`), no public ingress. Skipped entirely when `deployWorker = false`.

## 1. Bootstrap Entra External ID apps

After creating the `yuzuy` Entra External ID (CIAM) tenant and its `signup-signin` user flow in the Entra portal:

1. **User flows > `signup-signin` > Identity providers:** *Email with password*. Not the one-time passcode: its refresh tokens last 24 hours instead of 90 days, so app users would sign in every day.
2. **Authentication methods > Policies > Email OTP:** on for all users. Self-service password reset needs it.
3. **Company Branding > Default sign-in > Sign-in form:** turn on *Show self-service password reset*.

Then register the apps:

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

### Deploy a new version

Every merge that touches `src/` publishes both images tagged `sha-<first 7 characters of the commit>`. Production runs one of those tags, not `:latest`, so what runs is always known and going back is choosing the previous tag. Nothing is deployed until you do it:

1. Set `apiImage` and `workerImage` in your parameter file to the new tag. A later deployment with an old tag there would bring the old version back.
2. Update the API first, because it runs the database migrations when it starts, and then the worker:

   ```bash
   TAG=sha-1234567
   az containerapp update -g rg-yuzuy -n yuzuy-prod-api --image ghcr.io/chelomama-dev/yuzuy-api:$TAG
   az containerapp update -g rg-yuzuy -n yuzuy-prod-worker --image ghcr.io/chelomama-dev/yuzuy-worker:$TAG
   ```

### Current state

Deployed to **`rg-yuzuy`** (`francecentral`) on 2026-12-05 for Play Store closed testing. The deleted vaults of `rg-yuzuy-prod` and `rg-yuzuy-prod-fr` stay soft-deleted with purge protection until 2027-03-03, so those resource group names can't be reused before then. `rg-yuzuy-identity` holds the Entra External ID tenant.

`keyVaultOwnerObjectId` (your `az ad signed-in-user show --query id`) gives that user *Key Vault Secrets Officer* on the vault, so the owner can upload the secrets below.

### Cost

Production goes to `francecentral`. The database runs on **Azure SQL Basic** (≈ €5.6/month there, checked 2026-12-04): serverless never auto-pauses under a 24/7 check worker, so the free offer runs out in days and the overage costs about €217/month.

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

### Put Cloudflare in front of the API

Do it in this order; each step keeps the API reachable. Managed certificates don't renew behind a proxy, so the certificate changes first.

1. Create the private key and CSR on your machine, sign the CSR in Cloudflare (**SSL/TLS → Origin Server → Create certificate → Use my private key and CSR**) and save the result as `origin.pem`:

   ```bash
   umask 077
   openssl req -new -newkey rsa:2048 -nodes -keyout origin.key -out origin.csr \
     -subj '/CN=api.getyuzuy.com' -addext 'subjectAltName=DNS:api.getyuzuy.com'
   ```

2. Upload it, then delete the local key and PFX:

   ```bash
   openssl pkcs12 -export -inkey origin.key -in origin.pem -out origin.pfx -passout pass:
   az containerapp env certificate upload -g rg-yuzuy -n <CONTAINER_APPS_ENV_NAME> \
     --certificate-file origin.pfx --certificate-name api-origin
   ```

3. In Cloudflare, set the SSL/TLS mode to **Full (strict)** and add the rules:
   - **Rate limiting:** 100 requests per IP address in 10 seconds, blocked for 10 seconds. The free plan allows one rule, so it covers every host.
   - **Configuration rule** for `api.getyuzuy.com`: *Browser Integrity Check* off and *Security Level* essentially off. The mobile app and mail clients can't solve a browser challenge.
4. Turn the `api` record to **Proxied** (orange cloud). The managed certificate is still valid behind Cloudflare, so nothing breaks. Once `curl -sI https://api.getyuzuy.com/alive` answers with `server: cloudflare`, wait at least five minutes for the old DNS answer to expire.
5. Deploy with `apiCustomDomainCertificateType = 'uploaded'` and `apiCustomDomainCertificateName = 'api-origin'`. From here only Cloudflare trusts the certificate.
6. Deploy with `restrictApiToCloudflare = true`. The `azurecontainerapps.io` name must then answer `403`.

## Know when production is down

- `/alive` and `/health` are the container's probes and only say that the process answers.
- `/health/database` also runs a query, at most once every 30 seconds per replica.
- `/health/worker` fails when an active monitor has been due for more than 15 minutes, so nobody is checking.
- `.github/workflows/watchdog.yml` calls the last two from GitHub twice an hour, because Yuzuy can't alert about its own database or worker. GitHub emails when a run fails.

If only `/health/worker` fails, see what the worker says and restart it:

```bash
az containerapp logs show -g rg-yuzuy -n yuzuy-prod-worker --tail 100
az containerapp revision restart -g rg-yuzuy -n yuzuy-prod-worker \
  --revision "$(az containerapp show -g rg-yuzuy -n yuzuy-prod-worker --query properties.latestRevisionName -o tsv)"
```

## The API stopped by itself

With `alertEmail` set, too many requests or 150% of the budget stop `yuzuy-api`. You get an email from the `yuzuy-<env>-cutoff-ag` action group. The worker keeps checking monitors and sending alerts.

1. See where the traffic comes from: **Security → Events** and **Analytics** in Cloudflare. Block it there first.
2. Start the API again:

   ```bash
   az rest --method post --url "$(az containerapp show -g rg-yuzuy -n yuzuy-prod-api --query id -o tsv)/start?api-version=2024-03-01"
   ```

3. If the traffic was legitimate, raise `cutoffRequestsPer15Minutes` or `cutoffRequestsPerDay`.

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

Alert emails need `getyuzuy.com` verified in Azure Communication Services. It takes two deployments because ACS only links a domain once its DNS records check out. Until step 4 the worker only logs alert emails.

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

Before the first real email, the privacy policy has to name ACS as a processor of the email address.

## Addresses blocked in Spain

The worker reads the lists of hayahora.futbol every 5 minutes. To stop it (they ask us to, or the data is wrong), set `SpainBlocks__Enabled=false` in the worker: monitors go back to "unknown" within two hours.

## 7. Delete Entra users with deleted accounts (Microsoft Graph)

`DELETE /api/me` queues the user's Entra External ID account, and `yuzuy-<env>-worker` deletes it for good through Microsoft Graph. It uses the `yuzuy-graph` app registration in the External ID tenant, with the **application** permissions `User.ReadWrite.All` and `User.DeleteRestore.All` and admin consent. Until this is set up the rows wait in `IdentityDeletions` and nothing is lost.

1. In `yuzuy-graph` → *Certificates & secrets*, create a client secret only for production (never reuse the `local-dev` one) and write down its expiry date.
2. Store it in Key Vault:

   ```bash
   az keyvault secret set --vault-name <KEY_VAULT_NAME> --name graph-client-secret \
     --expires <expiry date, e.g. 2027-06-14T00:00:00Z> --value "$(cat /path/to/secret-file)"
   ```

3. Redeploy with `graphClientId = '<yuzuy-graph client ID>'` and `graphClientSecretName = 'graph-client-secret'`. The worker gets `Graph__TenantId` (from `entraTenantId`), `Graph__ClientId` and `Graph__ClientSecret`, and logs a warning at startup while they are missing.

Before the secret expires, create a new one, update the Key Vault secret and restart the worker revision. After five failed attempts in a row each new failure is logged as an error, so an expired secret shows up in the worker alerts.

Locally, put the same three settings in the worker's user-secrets (`Graph:TenantId`, `Graph:ClientId`, `Graph:ClientSecret`).
