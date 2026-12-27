// Yuzuy Azure Observability, Cost Guardrails & Security Panel (Resource Group scope)
// Resource API versions verified against Bicep CLI 0.49.2 on 2026-12-05.

targetScope = 'resourceGroup'

@description('Azure region for regional resources (Workbook, Dashboard).')
param location string = resourceGroup().location

@description('Short environment name used in resource naming.')
param environmentName string

@description('Prefix for resource names (e.g. yuzuy-prod).')
param namePrefix string

@description('Resource ID of the Log Analytics workspace.')
param logAnalyticsWorkspaceId string

@description('Resource ID of the Application Insights component.')
param appInsightsId string

@description('Name of the Key Vault (for Diagnostic Settings).')
param keyVaultName string

@description('Resource ID of the Azure SQL database.')
param sqlDatabaseId string

@description('Resource ID of the yuzuy-api Container App.')
param apiAppId string

@description('Resource ID of the yuzuy-worker Container App (empty if deployWorker is false).')
param workerAppId string = ''

@description('Optional email address for budget and operational alerts. Leave empty to skip Action Group, Budget, and Metric Alerts.')
param alertEmail string = ''

@description('Resource ID of the action group that stops yuzuy-api (ADR 0013), called at 150% of the budget.')
param cutoffActionGroupId string = ''

@description('Monthly cost budget cap for this Resource Group only (in your Azure billing currency, e.g. 20 EUR).')
@minValue(1)
param monthlyBudgetAmount int = 20

@description('First day of the month for the recurring monthly budget (YYYY-MM-01).')
param budgetStartDate string = utcNow('yyyy-MM-01')

var alertsEnabled = !empty(alertEmail)
var rgId = resourceGroup().id
var rgName = resourceGroup().name
var subId = subscription().subscriptionId

// ---------------------------------------------------------------------------
// Key Vault Diagnostic Settings -> Log Analytics (Security & Audit logs)
// ---------------------------------------------------------------------------

resource keyVault 'Microsoft.KeyVault/vaults@2023-07-01' existing = {
  name: keyVaultName
}

resource keyVaultDiagnostics 'Microsoft.Insights/diagnosticSettings@2021-05-01-preview' = {
  name: '${namePrefix}-kv-audit'
  scope: keyVault
  properties: {
    workspaceId: logAnalyticsWorkspaceId
    logs: [
      {
        categoryGroup: 'audit'
        enabled: true
      }
      {
        categoryGroup: 'allLogs'
        enabled: false
      }
    ]
    metrics: [
      {
        category: 'AllMetrics'
        enabled: true
      }
    ]
  }
}

// ---------------------------------------------------------------------------
// Action Group (Email alerts for budget + ops)
// ---------------------------------------------------------------------------

resource opsActionGroup 'Microsoft.Insights/actionGroups@2023-01-01' = if (alertsEnabled) {
  name: '${namePrefix}-ops-ag'
  location: 'global'
  properties: {
    groupShortName: 'yuzuyops'
    enabled: true
    emailReceivers: [
      {
        name: 'owner-email'
        emailAddress: alertEmail
        useCommonAlertSchema: true
      }
    ]
  }
}

// ---------------------------------------------------------------------------
// Resource-Group-Scoped Cost Budget (Yuzuy only, never subscription-wide)
// ---------------------------------------------------------------------------

resource monthlyBudget 'Microsoft.Consumption/budgets@2023-11-01' = if (alertsEnabled) {
  name: '${namePrefix}-monthly-budget'
  properties: {
    category: 'Cost'
    amount: monthlyBudgetAmount
    timeGrain: 'Monthly'
    timePeriod: {
      startDate: budgetStartDate
    }
    notifications: {
      Actual_50: {
        enabled: true
        operator: 'GreaterThanOrEqualTo'
        threshold: 50
        thresholdType: 'Actual'
        contactEmails: [
          alertEmail
        ]
        contactGroups: [
          opsActionGroup.id
        ]
      }
      Actual_80: {
        enabled: true
        operator: 'GreaterThanOrEqualTo'
        threshold: 80
        thresholdType: 'Actual'
        contactEmails: [
          alertEmail
        ]
        contactGroups: [
          opsActionGroup.id
        ]
      }
      Actual_100: {
        enabled: true
        operator: 'GreaterThanOrEqualTo'
        threshold: 100
        thresholdType: 'Actual'
        contactEmails: [
          alertEmail
        ]
        contactGroups: [
          opsActionGroup.id
        ]
      }
      // A budget takes at most five notifications. This one stops the API (ADR 0013).
      Actual_150: {
        enabled: true
        operator: 'GreaterThanOrEqualTo'
        threshold: 150
        thresholdType: 'Actual'
        contactEmails: [
          alertEmail
        ]
        contactGroups: [
          empty(cutoffActionGroupId) ? opsActionGroup.id : cutoffActionGroupId
        ]
      }
      Forecasted_100: {
        enabled: true
        operator: 'GreaterThanOrEqualTo'
        threshold: 100
        thresholdType: 'Forecasted'
        contactEmails: [
          alertEmail
        ]
        contactGroups: [
          opsActionGroup.id
        ]
      }
    }
  }
}

// ---------------------------------------------------------------------------
// Low-cost Metric Alerts (API failures, SQL DTU saturation, container restarts)
// ---------------------------------------------------------------------------

// Both use the platform metric, which counts every request even when Application Insights gets no data or
// samples it.
resource apiServerErrorsAlert 'Microsoft.Insights/metricAlerts@2018-03-01' = if (alertsEnabled) {
  name: '${namePrefix}-api-server-errors'
  location: 'global'
  properties: {
    description: 'Triggers when yuzuy-api answers >= 10 requests with a 5xx in 5 minutes.'
    severity: 2
    enabled: true
    scopes: [
      apiAppId
    ]
    evaluationFrequency: 'PT5M'
    windowSize: 'PT5M'
    criteria: {
      'odata.type': 'Microsoft.Azure.Monitor.SingleResourceMultipleMetricCriteria'
      allOf: [
        {
          name: 'ServerErrors'
          metricName: 'Requests'
          metricNamespace: 'Microsoft.App/containerApps'
          dimensions: [
            {
              name: 'statusCodeCategory'
              operator: 'Include'
              values: [
                '5xx'
              ]
            }
          ]
          operator: 'GreaterThanOrEqual'
          threshold: 10
          timeAggregation: 'Total'
          criterionType: 'StaticThresholdCriterion'
        }
      ]
    }
    actions: [
      {
        actionGroupId: opsActionGroup.id
      }
    ]
  }
}

resource apiRejectedRequestsAlert 'Microsoft.Insights/metricAlerts@2018-03-01' = if (alertsEnabled) {
  name: '${namePrefix}-api-rejected-requests'
  location: 'global'
  properties: {
    description: 'Triggers when yuzuy-api rejects >= 300 requests (401, 404, 429...) in 15 minutes: someone probing it or a broken client.'
    severity: 2
    enabled: true
    scopes: [
      apiAppId
    ]
    evaluationFrequency: 'PT5M'
    windowSize: 'PT15M'
    criteria: {
      'odata.type': 'Microsoft.Azure.Monitor.SingleResourceMultipleMetricCriteria'
      allOf: [
        {
          name: 'RejectedRequests'
          metricName: 'Requests'
          metricNamespace: 'Microsoft.App/containerApps'
          dimensions: [
            {
              name: 'statusCodeCategory'
              operator: 'Include'
              values: [
                '4xx'
              ]
            }
          ]
          operator: 'GreaterThanOrEqual'
          threshold: 300
          timeAggregation: 'Total'
          criterionType: 'StaticThresholdCriterion'
        }
      ]
    }
    actions: [
      {
        actionGroupId: opsActionGroup.id
      }
    ]
  }
}

resource sqlHighDtuAlert 'Microsoft.Insights/metricAlerts@2018-03-01' = if (alertsEnabled) {
  name: '${namePrefix}-sql-high-dtu'
  location: 'global'
  properties: {
    description: 'Triggers when Azure SQL DTU stays >= 85% for 15 minutes.'
    severity: 2
    enabled: true
    scopes: [
      sqlDatabaseId
    ]
    evaluationFrequency: 'PT5M'
    windowSize: 'PT15M'
    criteria: {
      'odata.type': 'Microsoft.Azure.Monitor.SingleResourceMultipleMetricCriteria'
      allOf: [
        {
          name: 'HighDtu'
          metricName: 'dtu_consumption_percent'
          metricNamespace: 'Microsoft.Sql/servers/databases'
          operator: 'GreaterThanOrEqual'
          threshold: 85
          timeAggregation: 'Average'
          criterionType: 'StaticThresholdCriterion'
        }
      ]
    }
    actions: [
      {
        actionGroupId: opsActionGroup.id
      }
    ]
  }
}

resource sqlStorageAlert 'Microsoft.Insights/metricAlerts@2018-03-01' = if (alertsEnabled) {
  name: '${namePrefix}-sql-storage'
  location: 'global'
  properties: {
    description: 'Triggers when Azure SQL reaches 60% of its maximum size (ADR 0015).'
    severity: 2
    enabled: true
    scopes: [
      sqlDatabaseId
    ]
    evaluationFrequency: 'PT1H'
    windowSize: 'PT1H'
    criteria: {
      'odata.type': 'Microsoft.Azure.Monitor.SingleResourceMultipleMetricCriteria'
      allOf: [
        {
          name: 'StorageUsed'
          metricName: 'storage_percent'
          metricNamespace: 'Microsoft.Sql/servers/databases'
          operator: 'GreaterThanOrEqual'
          threshold: 60
          timeAggregation: 'Maximum'
          criterionType: 'StaticThresholdCriterion'
        }
      ]
    }
    actions: [
      {
        actionGroupId: opsActionGroup.id
      }
    ]
  }
}

resource apiRestartAlert 'Microsoft.Insights/metricAlerts@2018-03-01' = if (alertsEnabled) {
  name: '${namePrefix}-api-restarts'
  location: 'global'
  properties: {
    description: 'Triggers when yuzuy-api restarts >= 3 times in 15 minutes.'
    severity: 2
    enabled: true
    scopes: [
      apiAppId
    ]
    evaluationFrequency: 'PT5M'
    windowSize: 'PT15M'
    criteria: {
      'odata.type': 'Microsoft.Azure.Monitor.SingleResourceMultipleMetricCriteria'
      allOf: [
        {
          name: 'RestartCount'
          metricName: 'RestartCount'
          metricNamespace: 'Microsoft.App/containerApps'
          operator: 'GreaterThanOrEqual'
          threshold: 3
          timeAggregation: 'Total'
          criterionType: 'StaticThresholdCriterion'
        }
      ]
    }
    actions: [
      {
        actionGroupId: opsActionGroup.id
      }
    ]
  }
}

// ---------------------------------------------------------------------------
// Azure Monitor Workbook (Errors, Logs, Security, Log Analytics Usage)
// ---------------------------------------------------------------------------

var workbookContent = {
  version: 'Notebook/1.0'
  items: [
    {
      type: 1
      content: {
        json: '# Yuzuy — Panel de Operaciones, Logs y Seguridad (${environmentName})\nVista centralizada de errores, logs de contenedores, seguridad (Key Vault + auth 401/403) y consumo de telemetría para el Resource Group `${rgName}`.'
      }
      name: 'header'
    }
    {
      type: 9
      content: {
        version: 'KqlParameterItem/1.0'
        parameters: [
          {
            id: 'time-range'
            version: 'KqlParameterItem/1.0'
            name: 'TimeRange'
            label: 'Rango de tiempo'
            type: 4
            isRequired: true
            value: {
              durationMs: 86400000
            }
            typeSettings: {
              selectableValues: [
                { durationMs: 3600000 }
                { durationMs: 21600000 }
                { durationMs: 86400000 }
                { durationMs: 604800000 }
                { durationMs: 2592000000 }
              ]
            }
          }
          {
            id: 'container-filter'
            version: 'KqlParameterItem/1.0'
            name: 'ContainerApp'
            label: 'Contenedor'
            type: 2
            isRequired: true
            value: 'all'
            jsonData: '[{"value":"all","label":"Todos"},{"value":"${namePrefix}-api","label":"${namePrefix}-api"},{"value":"${namePrefix}-worker","label":"${namePrefix}-worker"}]'
          }
        ]
      }
      name: 'parameters'
    }
    {
      type: 11
      content: {
        version: 'LinkItem/1.0'
        style: 'tabs'
        links: [
          {
            id: 'tab-overview'
            cellValue: 'selectedTab'
            linkTarget: 'parameter'
            linkLabel: 'Salud y Errores'
            subTarget: 'overview'
            style: 'link'
          }
          {
            id: 'tab-logs'
            cellValue: 'selectedTab'
            linkTarget: 'parameter'
            linkLabel: 'Logs de Contenedores'
            subTarget: 'logs'
            style: 'link'
          }
          {
            id: 'tab-security'
            cellValue: 'selectedTab'
            linkTarget: 'parameter'
            linkLabel: 'Seguridad y Auditoría'
            subTarget: 'security'
            style: 'link'
          }
          {
            id: 'tab-costs'
            cellValue: 'selectedTab'
            linkTarget: 'parameter'
            linkLabel: 'Consumo y Costes'
            subTarget: 'costs'
            style: 'link'
          }
        ]
      }
      name: 'tabs'
    }
    {
      type: 12
      content: {
        version: 'NotebookGroup/1.0'
        groupType: 'editable'
        items: [
          {
            type: 3
            content: {
              version: 'KqlItem/1.0'
              query: 'AppRequests\n| summarize Total = count(), Errors5xx = countif(toint(ResultCode) >= 500), Errors4xx = countif(toint(ResultCode) >= 400 and toint(ResultCode) < 500), P95_ms = round(percentile(DurationMs, 95), 1) by bin(TimeGenerated, 1h)\n| order by TimeGenerated asc'
              size: 0
              title: 'Peticiones HTTP, errores 4xx/5xx y latencia P95 (ms)'
              timeContextFromParameter: 'TimeRange'
              queryType: 0
              resourceType: 'microsoft.operationalinsights/workspaces'
              crossComponentResources: [
                logAnalyticsWorkspaceId
              ]
              visualization: 'timechart'
            }
            name: 'requests-chart'
          }
          {
            type: 3
            content: {
              version: 'KqlItem/1.0'
              query: 'AppExceptions\n| project TimeGenerated, AppRoleName, ProblemId, ExceptionType, OuterMessage, OperationName\n| order by TimeGenerated desc\n| take 50'
              size: 0
              title: 'Últimas excepciones (Application Insights)'
              timeContextFromParameter: 'TimeRange'
              queryType: 0
              resourceType: 'microsoft.operationalinsights/workspaces'
              crossComponentResources: [
                logAnalyticsWorkspaceId
              ]
              visualization: 'table'
            }
            name: 'recent-exceptions'
          }
          {
            type: 3
            content: {
              version: 'KqlItem/1.0'
              query: 'AppRequests\n| where toint(ResultCode) >= 500\n| project TimeGenerated, Name, Url, ResultCode, DurationMs, OperationId\n| order by TimeGenerated desc\n| take 50'
              size: 0
              title: 'Últimas peticiones con error 5xx'
              timeContextFromParameter: 'TimeRange'
              queryType: 0
              resourceType: 'microsoft.operationalinsights/workspaces'
              crossComponentResources: [
                logAnalyticsWorkspaceId
              ]
              visualization: 'table'
            }
            name: 'recent-5xx'
          }
        ]
      }
      conditionalVisibility: {
        parameterName: 'selectedTab'
        comparison: 'isEqualTo'
        value: 'overview'
      }
      name: 'group-overview'
    }
    {
      type: 12
      content: {
        version: 'NotebookGroup/1.0'
        groupType: 'editable'
        items: [
          {
            type: 3
            content: {
              version: 'KqlItem/1.0'
              query: 'ContainerAppConsoleLogs_CL\n| where "{ContainerApp}" == "all" or ContainerAppName_s == "{ContainerApp}"\n| project TimeGenerated, ContainerAppName_s, RevisionName_s, Stream_s, Log_s\n| order by TimeGenerated desc\n| take 200'
              size: 0
              title: 'Logs de consola (Container Apps)'
              timeContextFromParameter: 'TimeRange'
              queryType: 0
              resourceType: 'microsoft.operationalinsights/workspaces'
              crossComponentResources: [
                logAnalyticsWorkspaceId
              ]
              visualization: 'table'
            }
            name: 'container-console-logs'
          }
          {
            type: 3
            content: {
              version: 'KqlItem/1.0'
              query: 'ContainerAppSystemLogs_CL\n| where "{ContainerApp}" == "all" or ContainerAppName_s == "{ContainerApp}"\n| project TimeGenerated, ContainerAppName_s, Type_s, Reason_s, Log_s\n| order by TimeGenerated desc\n| take 100'
              size: 0
              title: 'Eventos del sistema (escalado, probes, reinicios)'
              timeContextFromParameter: 'TimeRange'
              queryType: 0
              resourceType: 'microsoft.operationalinsights/workspaces'
              crossComponentResources: [
                logAnalyticsWorkspaceId
              ]
              visualization: 'table'
            }
            name: 'container-system-logs'
          }
        ]
      }
      conditionalVisibility: {
        parameterName: 'selectedTab'
        comparison: 'isEqualTo'
        value: 'logs'
      }
      name: 'group-logs'
    }
    {
      type: 12
      content: {
        version: 'NotebookGroup/1.0'
        groupType: 'editable'
        items: [
          {
            type: 3
            content: {
              version: 'KqlItem/1.0'
              query: 'AppRequests\n| where toint(ResultCode) in (401, 403, 429)\n| summarize Count = count() by bin(TimeGenerated, 1h), ResultCode, Name\n| order by TimeGenerated desc'
              size: 0
              title: 'Respuestas 401 / 403 / 429 (autenticación y rate limiting)'
              timeContextFromParameter: 'TimeRange'
              queryType: 0
              resourceType: 'microsoft.operationalinsights/workspaces'
              crossComponentResources: [
                logAnalyticsWorkspaceId
              ]
              visualization: 'table'
            }
            name: 'security-auth-errors'
          }
          {
            type: 3
            content: {
              version: 'KqlItem/1.0'
              query: 'AzureDiagnostics\n| where ResourceProvider == "MICROSOFT.KEYVAULT"\n| project TimeGenerated, OperationName, ResultType, ResultSignature, CallerIPAddress, identity_claim_appid_g\n| order by TimeGenerated desc\n| take 100'
              size: 0
              title: 'Auditoría de Key Vault (accesos a secretos y claves)'
              timeContextFromParameter: 'TimeRange'
              queryType: 0
              resourceType: 'microsoft.operationalinsights/workspaces'
              crossComponentResources: [
                logAnalyticsWorkspaceId
              ]
              visualization: 'table'
            }
            name: 'keyvault-audit'
          }
        ]
      }
      conditionalVisibility: {
        parameterName: 'selectedTab'
        comparison: 'isEqualTo'
        value: 'security'
      }
      name: 'group-security'
    }
    {
      type: 12
      content: {
        version: 'NotebookGroup/1.0'
        groupType: 'editable'
        items: [
          {
            type: 1
            content: {
              json: '### Costes y previsiones del Resource Group `${rgName}`\nLos datos de facturación y previsión mensual se consultan en **Cost Analysis** y en el **Dashboard principal de Azure Portal** (`${namePrefix}-dashboard`).\n- Presupuesto configurado para este Resource Group: **${monthlyBudgetAmount} / mes** (alertas al 50 %, 80 %, 100 % y 150 % real, y 100 % previsto).\n- Los primeros **5 GB/mes** de ingesta en Log Analytics son gratuitos por cuenta de facturación.'
            }
            name: 'cost-info'
          }
          {
            type: 3
            content: {
              version: 'KqlItem/1.0'
              query: 'Usage\n| where IsBillable == true\n| summarize BillableGB = round(sum(Quantity) / 1000.0, 4) by bin(TimeGenerated, 1d), DataType\n| order by TimeGenerated asc'
              size: 0
              title: 'Ingesta facturable de Log Analytics por día (GB)'
              timeContextFromParameter: 'TimeRange'
              queryType: 0
              resourceType: 'microsoft.operationalinsights/workspaces'
              crossComponentResources: [
                logAnalyticsWorkspaceId
              ]
              visualization: 'barchart'
            }
            name: 'la-ingestion'
          }
        ]
      }
      conditionalVisibility: {
        parameterName: 'selectedTab'
        comparison: 'isEqualTo'
        value: 'costs'
      }
      name: 'group-costs'
    }
  ]
}

resource opsWorkbook 'Microsoft.Insights/workbooks@2023-06-01' = {
  name: guid(rgId, '${namePrefix}-ops-workbook')
  location: location
  kind: 'shared'
  properties: {
    displayName: 'Yuzuy — Operaciones, Logs y Seguridad (${environmentName})'
    category: 'workbook'
    sourceId: logAnalyticsWorkspaceId
    serializedData: string(workbookContent)
  }
}

// ---------------------------------------------------------------------------
// Azure Portal Dashboard (Cost Analysis + Forecast + Metrics + Quick Links)
// ---------------------------------------------------------------------------

var costAnalysisUrl = 'https://portal.azure.com/#blade/Microsoft_Azure_CostManagement/Menu/open/costanalysis/scope/${uriComponent(rgId)}'
var budgetsUrl = 'https://portal.azure.com/#blade/Microsoft_Azure_CostManagement/Menu/open/budgets/scope/${uriComponent(rgId)}'
var defenderUrl = 'https://portal.azure.com/#view/Microsoft_Azure_Security/SecurityMenuBlade/~/0'
var workbookUrl = 'https://portal.azure.com/#@/resource${opsWorkbook.id}/workbook'

var dashboardParts = [
  {
    position: { x: 0, y: 0, colSpan: 6, rowSpan: 4 }
    metadata: {
      type: 'Extension/Microsoft_Azure_CostManagement/PartType/CostAnalysisPinPart'
      inputs: [
        { name: 'scope', value: rgId }
        { name: 'viewName', value: 'AccumulatedCosts' }
        { name: 'chartType', value: 'Area' }
        { name: 'timeframe', value: 'BillingMonthToDate' }
        { name: 'granularity', value: 'Accumulated' }
        { name: 'showForecast', value: true }
      ]
    }
  }
  {
    position: { x: 6, y: 0, colSpan: 6, rowSpan: 4 }
    metadata: {
      type: 'Extension/HubsExtension/PartType/MarkdownPart'
      settings: {
        content: {
          settings: {
            title: 'Yuzuy (${environmentName}) — Accesos rápidos'
            subtitle: 'Resource Group: ${rgName}'
            content: '### Paneles clave\n- [Cost Analysis + Previsión (solo Yuzuy)](${costAnalysisUrl})\n- [Presupuesto mensual (${monthlyBudgetAmount} / mes)](${budgetsUrl})\n- [Workbook: Errores, Logs y Seguridad](${workbookUrl})\n- [Microsoft Defender for Cloud](${defenderUrl})\n\n### Guardrails activos\n- Presupuesto acotado solo a `${rgName}`\n- Tope diario en Log Analytics para evitar sobrecostes por picos de logs\n- Auditoría de Key Vault enviada a Log Analytics'
          }
        }
      }
    }
  }
  {
    position: { x: 0, y: 4, colSpan: 6, rowSpan: 4 }
    metadata: {
      type: 'Extension/HubsExtension/PartType/MonitorChartPart'
      inputs: [
        {
          name: 'options'
          value: {
            chart: {
              metrics: [
                {
                  resourceMetadata: { id: appInsightsId }
                  name: 'requests/count'
                  aggregationType: 1
                  namespace: 'microsoft.insights/components'
                  metricVisualization: { displayName: 'Total Requests' }
                }
                {
                  resourceMetadata: { id: appInsightsId }
                  name: 'requests/failed'
                  aggregationType: 1
                  namespace: 'microsoft.insights/components'
                  metricVisualization: { displayName: 'Failed Requests' }
                }
              ]
              title: 'yuzuy-api — Peticiones y Errores'
              visualization: { chartType: 2 }
              timespan: { relative: { duration: 86400000 } }
            }
          }
        }
      ]
    }
  }
  {
    position: { x: 6, y: 4, colSpan: 6, rowSpan: 4 }
    metadata: {
      type: 'Extension/HubsExtension/PartType/MonitorChartPart'
      inputs: [
        {
          name: 'options'
          value: {
            chart: {
              metrics: [
                {
                  resourceMetadata: { id: appInsightsId }
                  name: 'requests/duration'
                  aggregationType: 4
                  namespace: 'microsoft.insights/components'
                  metricVisualization: { displayName: 'Avg Response Time (ms)' }
                }
              ]
              title: 'yuzuy-api — Latencia media (ms)'
              visualization: { chartType: 2 }
              timespan: { relative: { duration: 86400000 } }
            }
          }
        }
      ]
    }
  }
  {
    position: { x: 0, y: 8, colSpan: 6, rowSpan: 4 }
    metadata: {
      type: 'Extension/HubsExtension/PartType/MonitorChartPart'
      inputs: [
        {
          name: 'options'
          value: {
            chart: {
              metrics: [
                {
                  resourceMetadata: { id: sqlDatabaseId }
                  name: 'dtu_consumption_percent'
                  aggregationType: 4
                  namespace: 'Microsoft.Sql/servers/databases'
                  metricVisualization: { displayName: 'DTU %' }
                }
              ]
              title: 'Azure SQL — Consumo DTU (%)'
              visualization: { chartType: 2 }
              timespan: { relative: { duration: 86400000 } }
            }
          }
        }
      ]
    }
  }
  {
    position: { x: 6, y: 8, colSpan: 6, rowSpan: 4 }
    metadata: {
      type: 'Extension/HubsExtension/PartType/MonitorChartPart'
      inputs: [
        {
          name: 'options'
          value: {
            chart: {
              metrics: concat(
                [
                  {
                    resourceMetadata: { id: apiAppId }
                    name: 'Replicas'
                    aggregationType: 4
                    namespace: 'Microsoft.App/containerApps'
                    metricVisualization: { displayName: 'API Replicas' }
                  }
                ],
                !empty(workerAppId)
                  ? [
                      {
                        resourceMetadata: { id: workerAppId }
                        name: 'Replicas'
                        aggregationType: 4
                        namespace: 'Microsoft.App/containerApps'
                        metricVisualization: { displayName: 'Worker Replicas' }
                      }
                    ]
                  : []
              )
              title: 'Container Apps — Réplicas activas'
              visualization: { chartType: 2 }
              timespan: { relative: { duration: 86400000 } }
            }
          }
        }
      ]
    }
  }
]

resource portalDashboard 'Microsoft.Portal/dashboards@2020-09-01-preview' = {
  name: '${namePrefix}-dashboard'
  location: location
  tags: {
    'hidden-title': 'Yuzuy (${environmentName})'
  }
  properties: {
    lenses: [
      {
        order: 0
        // Portal dashboard schema only lists MarkdownPart in Bicep types; CostAnalysisPinPart and MonitorChartPart are valid runtime portal parts.
        #disable-next-line BCP036
        parts: dashboardParts
      }
    ]
    metadata: {
      model: {
        timeRange: {
          value: {
            relative: {
              duration: 24
              timeUnit: 1
            }
          }
          type: 'MsPortalFx.Composition.Configuration.ValueTypes.TimeRange'
        }
      }
    }
  }
}

output workbookId string = opsWorkbook.id
output dashboardId string = portalDashboard.id
output dashboardPortalUrl string = 'https://portal.azure.com/#@/dashboard/arm/subscriptions/${subId}/resourceGroups/${rgName}/providers/Microsoft.Portal/dashboards/${portalDashboard.name}'
output workbookPortalUrl string = workbookUrl
