// Test-only infrastructure for validating CIMD against a remote Azure MCP Server on Azure Container Apps.
// Deploy once without `image` to create shared infrastructure, then again with `image` to create the app.

@description('Location for all resources.')
param location string = resourceGroup().location

@description('Prefix for resource names.')
@maxLength(20)
param namePrefix string

@description('Container app name. Determines the public host name.')
@maxLength(32)
param appName string

@description('Container image to deploy. Leave empty to deploy only the shared infrastructure.')
param image string = ''

@description('Tenant ID of the MCP server app registration.')
param tenantId string = tenant().tenantId

@description('Client ID of the MCP server app registration.')
param serverClientId string = ''

@description('Canonical MCP endpoint URI, used as McpServer:Resource and the Application ID URI.')
param mcpResource string = ''

@description('Authorization server identifier to advertise.')
param authorizationServer string = ''

var acrName = take('${toLower(replace(namePrefix, '-', ''))}${uniqueString(resourceGroup().id)}', 50)
var acrPullRoleId = '7f951dda-4ed3-4680-a7ca-43fe172d538d'

resource identity 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' = {
  name: '${namePrefix}-id'
  location: location
}

resource acr 'Microsoft.ContainerRegistry/registries@2023-07-01' = {
  name: acrName
  location: location
  sku: {
    name: 'Basic'
  }
  properties: {
    adminUserEnabled: false
  }
}

resource acrPull 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(acr.id, identity.id, acrPullRoleId)
  scope: acr
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', acrPullRoleId)
    principalId: identity.properties.principalId
    principalType: 'ServicePrincipal'
  }
}

resource logs 'Microsoft.OperationalInsights/workspaces@2023-09-01' = {
  name: '${namePrefix}-logs'
  location: location
  properties: {
    sku: {
      name: 'PerGB2018'
    }
    retentionInDays: 30
  }
}

resource containerEnv 'Microsoft.App/managedEnvironments@2024-03-01' = {
  name: '${namePrefix}-env'
  location: location
  properties: {
    appLogsConfiguration: {
      destination: 'log-analytics'
      logAnalyticsConfiguration: {
        customerId: logs.properties.customerId
        sharedKey: logs.listKeys().primarySharedKey
      }
    }
  }
}

resource app 'Microsoft.App/containerApps@2024-03-01' = if (!empty(image)) {
  name: appName
  location: location
  identity: {
    type: 'UserAssigned'
    userAssignedIdentities: {
      '${identity.id}': {}
    }
  }
  properties: {
    managedEnvironmentId: containerEnv.id
    configuration: {
      ingress: {
        external: true
        targetPort: 8080
        transport: 'auto'
        allowInsecure: false
      }
      registries: [
        {
          server: acr.properties.loginServer
          identity: identity.id
        }
      ]
    }
    template: {
      containers: [
        {
          name: 'azmcp'
          image: image
          args: [
            '--transport'
            'http'
            '--outgoing-auth-strategy'
            'UseHostingEnvironmentIdentity'
            '--read-only'
          ]
          env: [
            { name: 'ASPNETCORE_URLS', value: 'http://+:8080' }
            { name: 'AzureAd__Instance', value: environment().authentication.loginEndpoint }
            { name: 'AzureAd__TenantId', value: tenantId }
            { name: 'AzureAd__ClientId', value: serverClientId }
            { name: 'McpServer__Resource', value: mcpResource }
            { name: 'McpServer__AuthorizationServers__0', value: authorizationServer }
            // Container Apps ingress terminates TLS and forwards requests over HTTP.
            { name: 'AZURE_MCP_DANGEROUSLY_ENABLE_FORWARDED_HEADERS', value: 'true' }
            // Ingress already rejects plain HTTP (allowInsecure: false).
            { name: 'AZURE_MCP_DANGEROUSLY_DISABLE_HTTPS_REDIRECTION', value: 'true' }
            { name: 'AZURE_TOKEN_CREDENTIALS', value: 'ManagedIdentityCredential' }
            { name: 'AZURE_CLIENT_ID', value: identity.properties.clientId }
          ]
          resources: {
            cpu: json('1.0')
            memory: '2Gi'
          }
        }
      ]
      scale: {
        minReplicas: 1
        maxReplicas: 1
      }
    }
  }
  dependsOn: [
    acrPull
  ]
}

output appFqdn string = '${appName}.${containerEnv.properties.defaultDomain}'
output acrName string = acr.name
output acrLoginServer string = acr.properties.loginServer
output identityPrincipalId string = identity.properties.principalId
