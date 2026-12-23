// Automatic cost cut-off for yuzuy-api (ADR 0013).
// Alerts call a Logic App that stops the API; only the owner starts it again. The worker keeps running.
// Resource API versions checked with `az provider show` on 2026-12-23.

targetScope = 'resourceGroup'

@description('Azure region for the Logic App.')
param location string = resourceGroup().location

@description('Prefix for resource names (e.g. yuzuy-prod).')
param namePrefix string

@description('Name of the yuzuy-api Container App.')
param apiAppName string

@description('Email address told about a cut-off.')
param alertEmail string

@description('Requests in 15 minutes that stop the API.')
@minValue(1000)
param maxRequestsPer15Minutes int

@description('Requests in 24 hours that stop the API: catches a slow attack that stays under the 15-minute limit.')
@minValue(10000)
param maxRequestsPerDay int

resource apiApp 'Microsoft.App/containerApps@2024-03-01' existing = {
  name: apiAppName
}

// Built-in roles that can stop an app can also change its image or read its secrets. This one can only stop it.
resource stopRole 'Microsoft.Authorization/roleDefinitions@2022-04-01' = {
  name: guid(resourceGroup().id, 'container-app-stopper')
  properties: {
    roleName: '${namePrefix} Container App Stopper'
    description: 'Can stop a Container App and nothing else.'
    type: 'CustomRole'
    permissions: [
      {
        actions: [
          'Microsoft.App/containerApps/stop/action'
        ]
        notActions: []
      }
    ]
    assignableScopes: [
      resourceGroup().id
    ]
  }
}

resource cutoffWorkflow 'Microsoft.Logic/workflows@2019-05-01' = {
  name: '${namePrefix}-api-cutoff'
  location: location
  identity: {
    type: 'SystemAssigned'
  }
  properties: {
    state: 'Enabled'
    definition: {
      '$schema': 'https://schema.management.azure.com/providers/Microsoft.Logic/schemas/2016-06-01/workflowdefinition.json#'
      contentVersion: '1.0.0.0'
      triggers: {
        alert: {
          type: 'Request'
          kind: 'Http'
          inputs: {}
        }
      }
      actions: {
        unlessResolved: {
          type: 'If'
          // Azure also calls when an alert is resolved. Budget alerts carry no monitorCondition, so only skip that one.
          expression: {
            not: {
              equals: [
                '@triggerBody()?[\'data\']?[\'essentials\']?[\'monitorCondition\']'
                'Resolved'
              ]
            }
          }
          actions: {
            stopApi: {
              type: 'Http'
              inputs: {
                method: 'POST'
                uri: '${environment().resourceManager}${substring(apiApp.id, 1)}/stop?api-version=2024-03-01'
                authentication: {
                  type: 'ManagedServiceIdentity'
                  audience: environment().resourceManager
                }
                retryPolicy: {
                  type: 'exponential'
                  count: 4
                  interval: 'PT10S'
                }
              }
              // Following the 202 would need read permission on operations.
              operationOptions: 'DisableAsyncPattern'
              runAfter: {}
            }
          }
          runAfter: {}
        }
      }
    }
  }
}

resource stopAssignment 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(apiApp.id, cutoffWorkflow.id, stopRole.id)
  scope: apiApp
  properties: {
    roleDefinitionId: stopRole.id
    principalId: cutoffWorkflow.identity.principalId
    principalType: 'ServicePrincipal'
  }
}

resource cutoffActionGroup 'Microsoft.Insights/actionGroups@2023-01-01' = {
  name: '${namePrefix}-cutoff-ag'
  location: 'global'
  properties: {
    groupShortName: 'yuzuycutoff'
    enabled: true
    logicAppReceivers: [
      {
        name: 'stop-api'
        resourceId: cutoffWorkflow.id
        callbackUrl: listCallbackUrl('${cutoffWorkflow.id}/triggers/alert', '2019-05-01').value
        useCommonAlertSchema: true
      }
    ]
    emailReceivers: [
      {
        name: 'owner-email'
        emailAddress: alertEmail
        useCommonAlertSchema: true
      }
    ]
  }
}

var floods = [
  {
    name: 'burst'
    window: 'PT15M'
    frequency: 'PT1M'
    threshold: maxRequestsPer15Minutes
  }
  {
    name: 'daily'
    window: 'P1D'
    frequency: 'PT1H'
    threshold: maxRequestsPerDay
  }
]

resource floodAlerts 'Microsoft.Insights/metricAlerts@2018-03-01' = [
  for flood in floods: {
    name: '${namePrefix}-api-flood-${flood.name}'
    location: 'global'
    properties: {
      description: 'STOPS yuzuy-api: more than ${flood.threshold} requests in ${flood.window}. Start it again as infra/README.md explains.'
      severity: 0
      enabled: true
      scopes: [
        apiApp.id
      ]
      evaluationFrequency: flood.frequency
      windowSize: flood.window
      criteria: {
        'odata.type': 'Microsoft.Azure.Monitor.SingleResourceMultipleMetricCriteria'
        allOf: [
          {
            name: 'Requests'
            metricName: 'Requests'
            metricNamespace: 'Microsoft.App/containerApps'
            operator: 'GreaterThan'
            threshold: flood.threshold
            timeAggregation: 'Total'
            criterionType: 'StaticThresholdCriterion'
          }
        ]
      }
      actions: [
        {
          actionGroupId: cutoffActionGroup.id
        }
      ]
    }
    dependsOn: [
      stopAssignment
    ]
  }
]

output actionGroupId string = cutoffActionGroup.id
output workflowName string = cutoffWorkflow.name
