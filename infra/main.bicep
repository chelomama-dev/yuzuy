// Yuzuy Azure infrastructure (Resource Group scope)
// Resource API versions verified against Bicep CLI 0.49.2 on 2026-12-01.

targetScope = 'resourceGroup'

@description('Azure region for all resources.')
param location string = resourceGroup().location

@description('Short environment name used in resource naming.')
@allowed(['dev', 'staging', 'prod'])
param environmentName string = 'prod'

@description('Base prefix for resource names (lowercase letters and digits, max 9 chars so Key Vault and Storage names stay <= 24 chars).')
@minLength(3)
@maxLength(9)
param baseName string = 'yuzuy'

@description('Container image for Yuzuy.Api (e.g. ghcr.io/chelomama-dev/yuzuy-api:<sha>).')
param apiImage string = 'ghcr.io/chelomama-dev/yuzuy-api:latest'

@description('Container image for Yuzuy.Worker (e.g. ghcr.io/chelomama-dev/yuzuy-worker:<sha>).')
param workerImage string = 'ghcr.io/chelomama-dev/yuzuy-worker:latest'

@description('Microsoft Entra External ID (CIAM) tenant ID (GUID).')
param entraTenantId string

@description('Microsoft Entra External ID application (client) ID for yuzuy-api.')
param entraApiClientId string

@description('Display name / UPN of the Entra ID administrator for Azure SQL (Entra-only auth).')
param sqlEntraAdminLogin string

@description('Object ID (GUID) of the Entra ID administrator for Azure SQL.')
param sqlEntraAdminObjectId string

@description('Optional Firebase project ID for FCM HTTP v1 push notifications. Leave empty to use logging sender.')
param fcmProjectId string = ''

@description('Optional Key Vault secret name holding the Firebase service account JSON (injected into yuzuy-worker as Firebase__CredentialsJson).')
param fcmServiceAccountSecretName string = ''

@description('Client ID of the yuzuy-graph app registration in the Entra External ID tenant, used by yuzuy-worker to delete the Entra users of deleted accounts (ADR 0011). Empty disables it.')
param graphClientId string = ''

@description('Key Vault secret name holding the yuzuy-graph client secret (injected into yuzuy-worker as Graph__ClientSecret).')
param graphClientSecretName string = ''

@description('Minimum replica count for yuzuy-api (0 = scale to zero while idle; use 1 in prod to avoid cold starts).')
@minValue(0)
@maxValue(5)
param apiMinReplicas int = 1

@description('Minimum replica count for yuzuy-worker (>= 1 for 24/7 checks; 0 lets the worker scale to zero and stops scheduled checks).')
@minValue(0)
@maxValue(5)
param workerMinReplicas int = 1

@description('Azure SQL DTU tier (ADR 0006): Basic is 5 DTU and 2 GB at a fixed price (about EUR 5.6/month in francecentral, checked 2026-12-04); S0 and S1 are the online scale-up path.')
@allowed(['Basic', 'S0', 'S1'])
param sqlSkuName string = 'Basic'

@description('How long yuzuy-worker sleeps when no monitor is active (TimeSpan). The database has a fixed price, so short is fine: a new first monitor waits at most this long for its first check.')
param workerIdlePollInterval string = '00:00:05'

@description('Deploy yuzuy-worker. False parks the check engine entirely (no scheduled checks).')
param deployWorker bool = true

@description('Enable Key Vault purge protection (recommended true in production).')
param enableKeyVaultPurgeProtection bool = true

@description('Object ID of a user allowed to write Key Vault secrets (Key Vault Secrets Officer), e.g. the owner who uploads the Firebase secret. Empty grants nobody.')
param keyVaultOwnerObjectId string = ''

@description('Custom domain for yuzuy-api (e.g. api.getyuzuy.com). Leave empty until the DNS records exist and the managed certificate is bound (see infra/README.md).')
param apiCustomDomainName string = ''

@description('Name of the Container Apps certificate bound to apiCustomDomainName (az containerapp env certificate list).')
param apiCustomDomainCertificateName string = ''

@description('managed: free Azure certificate, needs a DNS-only record. uploaded: Cloudflare Origin CA certificate, needed once Cloudflare proxies the record (ADR 0013).')
@allowed(['managed', 'uploaded'])
param apiCustomDomainCertificateType string = 'managed'

@description('Accept API requests only from Cloudflare (ADR 0013). Turn on only after Cloudflare proxies the custom domain, or nobody can reach the API.')
param restrictApiToCloudflare bool = false

@description('Requests in 15 minutes that stop yuzuy-api (ADR 0013).')
param cutoffRequestsPer15Minutes int = 30000

@description('Requests in 24 hours that stop yuzuy-api (ADR 0013).')
param cutoffRequestsPerDay int = 500000

@description('Comma-separated allowed CORS origins for the web SPA (e.g. https://app.getyuzuy.com).')
param corsAllowedOrigins string = 'https://app.getyuzuy.com'

@description('Daily ingestion cap in GB for Log Analytics (string decimal, e.g. "0.2" = 200 MB/day ~ 6 GB/month, keeping spend near the 5 GB free tier).')
param logAnalyticsDailyQuotaGb string = '0.2'

@description('Optional email address for Resource Group budget and operational metric alerts. Leave empty to skip alerts and budget.')
param alertEmail string = ''

@description('Custom domain alert emails are sent from (ADR 0009). Empty skips Azure Communication Services entirely.')
param emailDomainName string = 'getyuzuy.com'

@description('Set to true only after the SPF/DKIM records from the emailDomainVerificationRecords output are in DNS and ACS shows the domain as verified: it links the domain and turns sending on in yuzuy-worker (see infra/README.md).')
param emailDomainVerified bool = false

@description('Monthly cost budget cap scoped only to this Resource Group (in your Azure billing currency, e.g. 20 EUR).')
@minValue(1)
param monthlyBudgetAmount int = 20

@description('First day of the month for the recurring monthly budget (YYYY-MM-01).')
param budgetStartDate string = utcNow('yyyy-MM-01')

var uniqueSuffix = take(uniqueString(resourceGroup().id), 6)
var namePrefix = '${baseName}-${environmentName}'

// Built-in Azure RBAC role definition IDs
var keyVaultCryptoUserRoleId = '12338af0-0e69-4776-bea7-57ae8d297424'
var keyVaultSecretsUserRoleId = '4633458b-17de-408a-b874-0445c86b69e6'
var keyVaultSecretsOfficerRoleId = 'b86a8fe4-44ce-4948-aee5-eccb2c155cd7'
var storageQueueDataContributorRoleId = '974c5e8b-45b9-4653-ba55-5f855dd0fb88'
// Communication and Email Service Owner: the role Microsoft documents for sending with Entra ID (ADR 0009).
var communicationEmailServiceOwnerRoleId = '09976791-48a7-449e-bb21-39d1a415f350'

// https://www.cloudflare.com/ips-v4, checked 2026-12-23. The API has no IPv6 ingress.
var cloudflareIpRanges = [
  '173.245.48.0/20'
  '103.21.244.0/22'
  '103.22.200.0/22'
  '103.31.4.0/22'
  '141.101.64.0/18'
  '108.162.192.0/18'
  '190.93.240.0/20'
  '188.114.96.0/20'
  '197.234.240.0/22'
  '198.41.128.0/17'
  '162.158.0.0/15'
  '104.16.0.0/13'
  '104.24.0.0/14'
  '172.64.0.0/13'
  '131.0.72.0/22'
]

var deployEmail = !empty(emailDomainName)
var sendEmail = deployEmail && emailDomainVerified

// ---------------------------------------------------------------------------
// Observability: Log Analytics + Application Insights
// ---------------------------------------------------------------------------

resource logAnalytics 'Microsoft.OperationalInsights/workspaces@2023-09-01' = {
  name: '${namePrefix}-logs-${uniqueSuffix}'
  location: location
  properties: {
    sku: {
      name: 'PerGB2018'
    }
    retentionInDays: 30
    workspaceCapping: {
      dailyQuotaGb: json(logAnalyticsDailyQuotaGb)
    }
  }
}

resource appInsights 'Microsoft.Insights/components@2020-02-02' = {
  name: '${namePrefix}-appi-${uniqueSuffix}'
  location: location
  kind: 'web'
  properties: {
    Application_Type: 'web'
    WorkspaceResourceId: logAnalytics.id
  }
}

// ---------------------------------------------------------------------------
// User-Assigned Managed Identities (least privilege, zero passwords)
// ---------------------------------------------------------------------------

resource apiIdentity 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' = {
  name: '${namePrefix}-api-id'
  location: location
}

resource workerIdentity 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' = {
  name: '${namePrefix}-worker-id'
  location: location
}

// ---------------------------------------------------------------------------
// Azure Key Vault (RBAC) + Data Protection wrapping key
// ---------------------------------------------------------------------------

resource keyVault 'Microsoft.KeyVault/vaults@2023-07-01' = {
  name: '${baseName}${environmentName}kv${uniqueSuffix}'
  location: location
  properties: {
    tenantId: subscription().tenantId
    sku: {
      family: 'A'
      name: 'standard'
    }
    enableRbacAuthorization: true
    enableSoftDelete: true
    softDeleteRetentionInDays: 90
    enablePurgeProtection: enableKeyVaultPurgeProtection ? true : null
    publicNetworkAccess: 'Enabled'
  }
}

resource dataProtectionKey 'Microsoft.KeyVault/vaults/keys@2023-07-01' = {
  parent: keyVault
  name: 'dataprotection'
  properties: {
    kty: 'RSA'
    keySize: 2048
    keyOps: [
      'wrapKey'
      'unwrapKey'
    ]
  }
}

resource apiKvCryptoRole 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(keyVault.id, apiIdentity.id, keyVaultCryptoUserRoleId)
  scope: keyVault
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', keyVaultCryptoUserRoleId)
    principalId: apiIdentity.properties.principalId
    principalType: 'ServicePrincipal'
  }
}

resource workerKvCryptoRole 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(keyVault.id, workerIdentity.id, keyVaultCryptoUserRoleId)
  scope: keyVault
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', keyVaultCryptoUserRoleId)
    principalId: workerIdentity.properties.principalId
    principalType: 'ServicePrincipal'
  }
}

resource apiKvSecretsRole 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(keyVault.id, apiIdentity.id, keyVaultSecretsUserRoleId)
  scope: keyVault
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', keyVaultSecretsUserRoleId)
    principalId: apiIdentity.properties.principalId
    principalType: 'ServicePrincipal'
  }
}

resource ownerKvSecretsOfficerRole 'Microsoft.Authorization/roleAssignments@2022-04-01' = if (!empty(keyVaultOwnerObjectId)) {
  name: guid(keyVault.id, keyVaultOwnerObjectId, keyVaultSecretsOfficerRoleId)
  scope: keyVault
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', keyVaultSecretsOfficerRoleId)
    principalId: keyVaultOwnerObjectId
    principalType: 'User'
  }
}

resource workerKvSecretsRole 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(keyVault.id, workerIdentity.id, keyVaultSecretsUserRoleId)
  scope: keyVault
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', keyVaultSecretsUserRoleId)
    principalId: workerIdentity.properties.principalId
    principalType: 'ServicePrincipal'
  }
}

// ---------------------------------------------------------------------------
// Azure SQL Server (Entra-only auth) + DTU Database (yuzuydb, ADR 0006)
// ---------------------------------------------------------------------------

resource sqlServer 'Microsoft.Sql/servers@2023-08-01-preview' = {
  name: '${namePrefix}-sql-${uniqueSuffix}'
  location: location
  properties: {
    version: '12.0'
    minimalTlsVersion: '1.2'
    publicNetworkAccess: 'Enabled'
    administrators: {
      administratorType: 'ActiveDirectory'
      azureADOnlyAuthentication: true
      login: sqlEntraAdminLogin
      principalType: 'User'
      sid: sqlEntraAdminObjectId
      tenantId: subscription().tenantId
    }
  }
}

resource sqlFirewallAllowAzure 'Microsoft.Sql/servers/firewallRules@2023-08-01-preview' = {
  parent: sqlServer
  name: 'AllowAllWindowsAzureIps'
  properties: {
    startIpAddress: '0.0.0.0'
    endIpAddress: '0.0.0.0'
  }
}

resource sqlDatabase 'Microsoft.Sql/servers/databases@2023-08-01' = {
  parent: sqlServer
  name: 'yuzuydb'
  location: location
  sku: {
    name: sqlSkuName
    tier: sqlSkuName == 'Basic' ? 'Basic' : 'Standard'
  }
  properties: {
    maxSizeBytes: sqlSkuName == 'Basic' ? 2147483648 : 268435456000 // 2 GiB is the Basic maximum; 250 GiB is included in S0/S1
    zoneRedundant: false
    requestedBackupStorageRedundancy: 'Local'
  }
}

// ---------------------------------------------------------------------------
// Azure Storage Account + Queue Service (Managed Identity only, no shared keys)
// ---------------------------------------------------------------------------

resource storageAccount 'Microsoft.Storage/storageAccounts@2023-05-01' = {
  name: '${baseName}${environmentName}st${uniqueSuffix}'
  location: location
  sku: {
    name: 'Standard_LRS'
  }
  kind: 'StorageV2'
  properties: {
    accessTier: 'Hot'
    allowBlobPublicAccess: false
    allowSharedKeyAccess: false
    minimumTlsVersion: 'TLS1_2'
    supportsHttpsTrafficOnly: true
  }
}

resource queueService 'Microsoft.Storage/storageAccounts/queueServices@2023-05-01' = {
  parent: storageAccount
  name: 'default'
}

resource alertsQueue 'Microsoft.Storage/storageAccounts/queueServices/queues@2023-05-01' = {
  parent: queueService
  name: 'alerts'
}

resource apiQueueRole 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(storageAccount.id, apiIdentity.id, storageQueueDataContributorRoleId)
  scope: storageAccount
  properties: {
    roleDefinitionId: subscriptionResourceId(
      'Microsoft.Authorization/roleDefinitions',
      storageQueueDataContributorRoleId
    )
    principalId: apiIdentity.properties.principalId
    principalType: 'ServicePrincipal'
  }
}

resource workerQueueRole 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(storageAccount.id, workerIdentity.id, storageQueueDataContributorRoleId)
  scope: storageAccount
  properties: {
    roleDefinitionId: subscriptionResourceId(
      'Microsoft.Authorization/roleDefinitions',
      storageQueueDataContributorRoleId
    )
    principalId: workerIdentity.properties.principalId
    principalType: 'ServicePrincipal'
  }
}

// ---------------------------------------------------------------------------
// Alert emails: Azure Communication Services Email (ADR 0009)
// API version 2025-09-01 checked with `az provider show -n Microsoft.Communication` on 2026-12-09.
// ---------------------------------------------------------------------------

resource emailService 'Microsoft.Communication/emailServices@2025-09-01' = if (deployEmail) {
  name: '${namePrefix}-email-${uniqueSuffix}'
  location: 'global'
  properties: {
    dataLocation: 'Europe'
  }
}

resource emailDomain 'Microsoft.Communication/emailServices/domains@2025-09-01' = if (deployEmail) {
  parent: emailService
  name: emailDomainName
  location: 'global'
  properties: {
    domainManagement: 'CustomerManaged'
    userEngagementTracking: 'Disabled'
  }
}

resource emailSender 'Microsoft.Communication/emailServices/domains/senderUsernames@2025-09-01' = if (deployEmail) {
  parent: emailDomain
  name: 'alertas'
  properties: {
    username: 'alertas'
    displayName: 'Yuzuy'
  }
}

resource communicationService 'Microsoft.Communication/communicationServices@2025-09-01' = if (deployEmail) {
  name: '${namePrefix}-acs-${uniqueSuffix}'
  location: 'global'
  properties: {
    dataLocation: 'Europe'
    // ACS only links a domain once its DNS records are verified.
    linkedDomains: sendEmail ? [emailDomain.id] : []
  }
}

resource workerEmailRole 'Microsoft.Authorization/roleAssignments@2022-04-01' = if (deployEmail) {
  name: guid(communicationService.id, workerIdentity.id, communicationEmailServiceOwnerRoleId)
  scope: communicationService
  properties: {
    roleDefinitionId: subscriptionResourceId(
      'Microsoft.Authorization/roleDefinitions',
      communicationEmailServiceOwnerRoleId
    )
    principalId: workerIdentity.properties.principalId
    principalType: 'ServicePrincipal'
  }
}

// ---------------------------------------------------------------------------
// Azure Container Apps Environment + yuzuy-api + yuzuy-worker
// ---------------------------------------------------------------------------

resource containerAppsEnv 'Microsoft.App/managedEnvironments@2024-03-01' = {
  name: '${namePrefix}-cae-${uniqueSuffix}'
  location: location
  properties: {
    appLogsConfiguration: {
      destination: 'log-analytics'
      logAnalyticsConfiguration: {
        customerId: logAnalytics.properties.customerId
        sharedKey: logAnalytics.listKeys().primarySharedKey
      }
    }
  }
}

var apiSqlConnectionString = 'Server=tcp:${sqlServer.properties.fullyQualifiedDomainName},1433;Initial Catalog=${sqlDatabase.name};Authentication=Active Directory Managed Identity;User Id=${apiIdentity.properties.clientId};Encrypt=True;TrustServerCertificate=False;Connection Timeout=30;'
var workerSqlConnectionString = 'Server=tcp:${sqlServer.properties.fullyQualifiedDomainName},1433;Initial Catalog=${sqlDatabase.name};Authentication=Active Directory Managed Identity;User Id=${workerIdentity.properties.clientId};Encrypt=True;TrustServerCertificate=False;Connection Timeout=30;'

resource apiApp 'Microsoft.App/containerApps@2024-03-01' = {
  name: '${namePrefix}-api'
  location: location
  identity: {
    type: 'UserAssigned'
    userAssignedIdentities: {
      '${apiIdentity.id}': {}
    }
  }
  properties: {
    managedEnvironmentId: containerAppsEnv.id
    configuration: {
      activeRevisionsMode: 'Single'
      ingress: {
        external: true
        targetPort: 8080
        transport: 'auto'
        allowInsecure: false
        ipSecurityRestrictions: restrictApiToCloudflare
          ? map(range(0, length(cloudflareIpRanges)), i => {
              name: 'cloudflare-${i}'
              action: 'Allow'
              ipAddressRange: cloudflareIpRanges[i]
            })
          : []
        customDomains: !empty(apiCustomDomainName)
          ? [
              {
                name: apiCustomDomainName
                bindingType: 'SniEnabled'
                certificateId: '${containerAppsEnv.id}/${apiCustomDomainCertificateType == 'managed' ? 'managedCertificates' : 'certificates'}/${apiCustomDomainCertificateName}'
              }
            ]
          : []
      }
    }
    template: {
      containers: [
        {
          name: 'yuzuy-api'
          image: apiImage
          resources: {
            cpu: json('0.25')
            memory: '0.5Gi'
          }
          env: [
            {
              name: 'ASPNETCORE_ENVIRONMENT'
              value: environmentName == 'prod' ? 'Production' : 'Staging'
            }
            {
              name: 'AZURE_CLIENT_ID'
              value: apiIdentity.properties.clientId
            }
            {
              name: 'ConnectionStrings__yuzuydb'
              value: apiSqlConnectionString
            }
            {
              name: 'Entra__TenantId'
              value: entraTenantId
            }
            {
              name: 'Entra__ClientId'
              value: entraApiClientId
            }
            {
              name: 'DataProtection__KeyVaultKeyId'
              value: dataProtectionKey.properties.keyUri
            }
            {
              name: 'APPLICATIONINSIGHTS_CONNECTION_STRING'
              value: appInsights.properties.ConnectionString
            }
            {
              name: 'Cors__AllowedOrigins'
              value: corsAllowedOrigins
            }
          ]
          probes: [
            {
              type: 'Liveness'
              httpGet: {
                path: '/alive'
                port: 8080
              }
              initialDelaySeconds: 10
              periodSeconds: 30
            }
            {
              type: 'Readiness'
              httpGet: {
                path: '/health'
                port: 8080
              }
              initialDelaySeconds: 5
              periodSeconds: 15
            }
          ]
        }
      ]
      scale: {
        minReplicas: apiMinReplicas
        maxReplicas: 2
        rules: [
          {
            name: 'http-scaling'
            http: {
              metadata: {
                concurrentRequests: '50'
              }
            }
          }
        ]
      }
    }
  }
  dependsOn: [
    apiKvCryptoRole
    apiKvSecretsRole
    apiQueueRole
  ]
}

var deleteEntraUsers = !empty(graphClientId) && !empty(graphClientSecretName)

resource workerApp 'Microsoft.App/containerApps@2024-03-01' = if (deployWorker) {
  name: '${namePrefix}-worker'
  location: location
  identity: {
    type: 'UserAssigned'
    userAssignedIdentities: {
      '${workerIdentity.id}': {}
    }
  }
  properties: {
    managedEnvironmentId: containerAppsEnv.id
    configuration: {
      activeRevisionsMode: 'Single'
      secrets: concat(
        !empty(fcmServiceAccountSecretName)
          ? [
              {
                name: 'firebase-service-account'
                keyVaultUrl: '${keyVault.properties.vaultUri}secrets/${fcmServiceAccountSecretName}'
                identity: workerIdentity.id
              }
            ]
          : [],
        deleteEntraUsers
          ? [
              {
                name: 'graph-client-secret'
                keyVaultUrl: '${keyVault.properties.vaultUri}secrets/${graphClientSecretName}'
                identity: workerIdentity.id
              }
            ]
          : []
      )
    }
    template: {
      containers: [
        {
          name: 'yuzuy-worker'
          image: workerImage
          resources: {
            cpu: json('0.25')
            memory: '0.5Gi'
          }
          env: concat(
            [
              {
                name: 'DOTNET_ENVIRONMENT'
                value: environmentName == 'prod' ? 'Production' : 'Staging'
              }
              {
                name: 'AZURE_CLIENT_ID'
                value: workerIdentity.properties.clientId
              }
              {
                name: 'ConnectionStrings__yuzuydb'
                value: workerSqlConnectionString
              }
              {
                name: 'DataProtection__KeyVaultKeyId'
                value: dataProtectionKey.properties.keyUri
              }
              {
                name: 'Scheduler__IdlePollInterval'
                value: workerIdlePollInterval
              }
              {
                name: 'Fcm__ProjectId'
                value: fcmProjectId
              }
              {
                name: 'APPLICATIONINSIGHTS_CONNECTION_STRING'
                value: appInsights.properties.ConnectionString
              }
            ],
            // Without Email__AcsEndpoint the worker only logs alert emails.
            sendEmail
              ? [
                  {
                    name: 'Email__AcsEndpoint'
                    value: 'https://${communicationService!.properties.hostName}'
                  }
                  {
                    name: 'Email__SenderAddress'
                    value: 'alertas@${emailDomainName}'
                  }
                ]
              : [],
            !empty(fcmServiceAccountSecretName)
              ? [
                  {
                    name: 'Firebase__CredentialsJson'
                    secretRef: 'firebase-service-account'
                  }
                ]
              : [],
            // Without Graph__* the worker keeps deleted accounts' Entra users queued (ADR 0011).
            deleteEntraUsers
              ? [
                  {
                    name: 'Graph__TenantId'
                    value: entraTenantId
                  }
                  {
                    name: 'Graph__ClientId'
                    value: graphClientId
                  }
                  {
                    name: 'Graph__ClientSecret'
                    secretRef: 'graph-client-secret'
                  }
                ]
              : []
          )
        }
      ]
      scale: {
        minReplicas: workerMinReplicas
        maxReplicas: 2
      }
    }
  }
  dependsOn: [
    workerKvCryptoRole
    workerKvSecretsRole
    workerQueueRole
    workerEmailRole
  ]
}

// ---------------------------------------------------------------------------
// Observability Panel, Resource-Group Budget & Alerts
// ---------------------------------------------------------------------------

module costCutoff './cost-cutoff.bicep' = if (!empty(alertEmail)) {
  name: '${namePrefix}-cost-cutoff'
  params: {
    location: location
    namePrefix: namePrefix
    apiAppName: apiApp.name
    alertEmail: alertEmail
    maxRequestsPer15Minutes: cutoffRequestsPer15Minutes
    maxRequestsPerDay: cutoffRequestsPerDay
  }
}

module observability './observability.bicep' = {
  name: '${namePrefix}-observability'
  params: {
    location: location
    environmentName: environmentName
    namePrefix: namePrefix
    logAnalyticsWorkspaceId: logAnalytics.id
    appInsightsId: appInsights.id
    keyVaultName: keyVault.name
    sqlDatabaseId: sqlDatabase.id
    apiAppId: apiApp.id
    workerAppId: deployWorker ? workerApp.id : ''
    alertEmail: alertEmail
    cutoffActionGroupId: !empty(alertEmail) ? costCutoff!.outputs.actionGroupId : ''
    monthlyBudgetAmount: monthlyBudgetAmount
    budgetStartDate: budgetStartDate
  }
}

// ---------------------------------------------------------------------------
// Outputs
// ---------------------------------------------------------------------------

output apiUrl string = 'https://${apiApp.properties.configuration.ingress.fqdn}'
output apiFqdn string = apiApp.properties.configuration.ingress.fqdn
output customDomainVerificationId string = containerAppsEnv.properties.customDomainConfiguration.customDomainVerificationId
output sqlServerFqdn string = sqlServer.properties.fullyQualifiedDomainName
output sqlDatabaseName string = sqlDatabase.name
output keyVaultName string = keyVault.name
output dataProtectionKeyUri string = dataProtectionKey.properties.keyUri
output storageAccountName string = storageAccount.name
output apiManagedIdentityName string = apiIdentity.name
output apiManagedIdentityClientId string = apiIdentity.properties.clientId
output workerManagedIdentityName string = workerIdentity.name
output workerManagedIdentityClientId string = workerIdentity.properties.clientId
output dashboardPortalUrl string = observability.outputs.dashboardPortalUrl
output workbookPortalUrl string = observability.outputs.workbookPortalUrl
@description('DNS records to add for the email domain (Domain, SPF, DKIM, DKIM2, DMARC as ACS reports them).')
output emailDomainVerificationRecords object = deployEmail ? emailDomain!.properties.verificationRecords : {}
output communicationServiceName string = deployEmail ? communicationService.name : ''
output emailServiceName string = deployEmail ? emailService.name : ''
