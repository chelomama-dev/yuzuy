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

@description('Minimum replica count for yuzuy-api (0 = scale to zero while idle; use 1 in prod to avoid cold starts).')
@minValue(0)
@maxValue(5)
param apiMinReplicas int = 1

@description('Minimum replica count for yuzuy-worker (>= 1 for 24/7 checks; 0 parks the worker so the database can auto-pause).')
@minValue(0)
@maxValue(5)
param workerMinReplicas int = 1

@description('Minutes of inactivity before the serverless database auto-pauses (minimum 15, -1 disables auto-pause). Free tier databases always use 15.')
param sqlAutoPauseDelayMinutes int = 15

@description('Create the database on the Azure SQL free tier (100,000 vCore-seconds and 32 GB per month). Only applies when the database is created: an existing database cannot be converted.')
param sqlUseFreeLimit bool = true

@description('What the free tier database does when the monthly allowance runs out: pause until next month, or keep running and bill the overage.')
@allowed(['AutoPause', 'BillOverUsage'])
param sqlFreeLimitExhaustionBehavior string = 'AutoPause'

@description('How long yuzuy-worker sleeps when no monitor is active (TimeSpan, e.g. 06:00:00). Longer than the 15-minute SQL auto-pause lets the database pause; a brand-new first monitor may wait this long for its first check.')
param workerIdlePollInterval string = '06:00:00'

@description('Deploy yuzuy-worker. False parks the check engine entirely so nothing keeps the database awake.')
param deployWorker bool = true

@description('Enable Key Vault purge protection (recommended true in production).')
param enableKeyVaultPurgeProtection bool = true

var uniqueSuffix = take(uniqueString(resourceGroup().id), 6)
var namePrefix = '${baseName}-${environmentName}'

// Built-in Azure RBAC role definition IDs
var keyVaultCryptoUserRoleId = '12338af0-0e69-4776-bea7-57ae8d297424'
var keyVaultSecretsUserRoleId = '4633458b-17de-408a-b874-0445c86b69e6'
var storageQueueDataContributorRoleId = '974c5e8b-45b9-4653-ba55-5f855dd0fb88'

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
// Azure SQL Server (Entra-only auth) + Serverless Database (yuzuydb)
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
    name: 'GP_S_Gen5'
    tier: 'GeneralPurpose'
    family: 'Gen5'
    capacity: 2 // the free tier is documented with GP_S_Gen5_2
  }
  properties: {
    autoPauseDelay: sqlUseFreeLimit ? null : sqlAutoPauseDelayMinutes // the free tier only accepts its default
    minCapacity: json('0.5')
    maxSizeBytes: 34359738368 // 32 GiB
    zoneRedundant: false
    requestedBackupStorageRedundancy: 'Local'
    useFreeLimit: sqlUseFreeLimit
    freeLimitExhaustionBehavior: sqlUseFreeLimit ? sqlFreeLimitExhaustionBehavior : null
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
        maxReplicas: 3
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
    apiQueueRole
  ]
}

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
      secrets: !empty(fcmServiceAccountSecretName)
        ? [
            {
              name: 'firebase-service-account'
              keyVaultUrl: '${keyVault.properties.vaultUri}secrets/${fcmServiceAccountSecretName}'
              identity: workerIdentity.id
            }
          ]
        : []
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
            !empty(fcmServiceAccountSecretName)
              ? [
                  {
                    name: 'Firebase__CredentialsJson'
                    secretRef: 'firebase-service-account'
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
  ]
}

// ---------------------------------------------------------------------------
// Outputs
// ---------------------------------------------------------------------------

output apiUrl string = 'https://${apiApp.properties.configuration.ingress.fqdn}'
output sqlServerFqdn string = sqlServer.properties.fullyQualifiedDomainName
output sqlDatabaseName string = sqlDatabase.name
output keyVaultName string = keyVault.name
output dataProtectionKeyUri string = dataProtectionKey.properties.keyUri
output storageAccountName string = storageAccount.name
output apiManagedIdentityName string = apiIdentity.name
output apiManagedIdentityClientId string = apiIdentity.properties.clientId
output workerManagedIdentityName string = workerIdentity.name
output workerManagedIdentityClientId string = workerIdentity.properties.clientId
