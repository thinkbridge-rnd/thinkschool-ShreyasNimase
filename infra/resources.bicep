@description('The location used for all deployed resources')
param location string = resourceGroup().location

@description('Tags that will be applied to all resources')
param tags object = {}


param quotesApiExists bool

@description('Id of the user or app to assign application roles')
param principalId string

@description('Principal type of user or app')
param principalType string

@description('Email of the login user seeded at startup; from azd env SEED_USER_EMAIL')
param seedUserEmail string

var abbrs = loadJsonContent('./abbreviations.json')
var resourceToken = uniqueString(subscription().id, resourceGroup().id, location)

// Monitor application with Azure Monitor
module monitoring 'br/public:avm/ptn/azd/monitoring:0.1.0' = {
  name: 'monitoring'
  params: {
    logAnalyticsName: '${abbrs.operationalInsightsWorkspaces}${resourceToken}'
    applicationInsightsName: '${abbrs.insightsComponents}${resourceToken}'
    applicationInsightsDashboardName: '${abbrs.portalDashboards}${resourceToken}'
    location: location
    tags: tags
  }
}
// Container registry
module containerRegistry 'br/public:avm/res/container-registry/registry:0.1.1' = {
  name: 'registry'
  params: {
    name: '${abbrs.containerRegistryRegistries}${resourceToken}'
    location: location
    tags: tags
    publicNetworkAccess: 'Enabled'
    roleAssignments:[
      {
        principalId: quotesApiIdentity.outputs.principalId
        principalType: 'ServicePrincipal'
        roleDefinitionIdOrName: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', '7f951dda-4ed3-4680-a7ca-43fe172d538d')
      }
    ]
  }
}

// Subscription allows 1 Container Apps environment per region: reuse Day 5 Piece 3's thinkschool-env
resource containerAppsEnvironment 'Microsoft.App/managedEnvironments@2024-03-01' existing = {
  name: 'thinkschool-env'
  scope: resourceGroup('thinkschool-rg')
}

module quotesApiIdentity 'br/public:avm/res/managed-identity/user-assigned-identity:0.2.1' = {
  name: 'quotesApiidentity'
  params: {
    name: '${abbrs.managedIdentityUserAssignedIdentities}quotesApi-${resourceToken}'
    location: location
  }
}
module quotesApiFetchLatestImage './modules/fetch-container-image.bicep' = {
  name: 'quotesApi-fetch-image'
  params: {
    exists: quotesApiExists
    name: 'quotes-api'
  }
}

// Key Vault (RBAC): holds jwt-key and seed-user-password. Container Apps reads them with the app's identity.
resource keyVault 'Microsoft.KeyVault/vaults@2023-07-01' = {
  name: '${abbrs.keyVaultVaults}${resourceToken}'
  location: location
  tags: tags
  properties: {
    tenantId: subscription().tenantId
    sku: {
      family: 'A'
      name: 'standard'
    }
    enableRbacAuthorization: true     // Azure roles, not access policies
    enableSoftDelete: true
    softDeleteRetentionInDays: 7      // shortest; purge protection off so azd down --purge can clean up
    publicNetworkAccess: 'Enabled'
  }
}

// The app's identity may READ secrets (Key Vault Secrets User)
resource kvSecretsUserApp 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(keyVault.id, 'quotesApi', 'kv-secrets-user')
  scope: keyVault
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', '4633458b-17de-408a-b874-0445c86b69e6')
    principalId: quotesApiIdentity.outputs.principalId
    principalType: 'ServicePrincipal'
  }
}

// You may WRITE secrets (Key Vault Secrets Officer), for the one-time az keyvault secret set
resource kvSecretsOfficerMe 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(keyVault.id, principalId, 'kv-secrets-officer')
  scope: keyVault
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', 'b86a8fe4-44ce-4948-aee5-eccb2c155cd7')
    principalId: principalId
    principalType: principalType
  }
}

// Azure SQL: data outlives the container. Entra-only auth: no SQL passwords anywhere.
resource sqlServer 'Microsoft.Sql/servers@2023-08-01-preview' = {
  name: '${abbrs.sqlServers}${resourceToken}'
  location: location
  tags: tags
  properties: {
    minimalTlsVersion: '1.2'
    publicNetworkAccess: 'Enabled'
    administrators: {
      administratorType: 'ActiveDirectory'
      azureADOnlyAuthentication: true
      login: 'quotes-sql-admin'
      sid: principalId              // you (azd fills AZURE_PRINCIPAL_ID)
      principalType: principalType  // 'User'
      tenantId: subscription().tenantId
    }
  }
}

// 0.0.0.0-0.0.0.0 is Azure's special rule for "Allow Azure services": the Container App has no fixed IP
resource sqlAllowAzure 'Microsoft.Sql/servers/firewallRules@2023-08-01-preview' = {
  parent: sqlServer
  name: 'AllowAzureServices'   // the 0.0.0.0 range is what means "Azure services"; the name is free
  properties: {
    startIpAddress: '0.0.0.0'
    endIpAddress: '0.0.0.0'
  }
}

resource sqlDb 'Microsoft.Sql/servers/databases@2023-08-01-preview' = {
  parent: sqlServer
  name: 'quotes'
  location: location
  tags: tags
  sku: {
    name: 'Basic'
    tier: 'Basic'
  }
}

module quotesApi 'br/public:avm/res/app/container-app:0.8.0' = {
  name: 'quotesApi'
  dependsOn: [
    kvSecretsUserApp   // the identity must be allowed to read the vault before the app fetches its secrets
  ]
  params: {
    name: 'quotes-api'
    ingressTargetPort: 8080
    scaleMinReplicas: 1
    scaleMaxReplicas: 10
    secrets: {
      // Key Vault references: Container Apps fetches the values with the app's identity; no value in Bicep
      secureList:  [
        {
          name: 'jwt-key'
          keyVaultUrl: '${keyVault.properties.vaultUri}secrets/jwt-key'
          identity: quotesApiIdentity.outputs.resourceId
        }
        {
          name: 'seed-user-password'
          keyVaultUrl: '${keyVault.properties.vaultUri}secrets/seed-user-password'
          identity: quotesApiIdentity.outputs.resourceId
        }
      ]
    }
    containers: [
      {
        image: quotesApiFetchLatestImage.outputs.?containers[?0].?image ?? 'mcr.microsoft.com/azuredocs/containerapps-helloworld:latest'
        name: 'main'
        resources: {
          cpu: json('0.5')
          memory: '1.0Gi'
        }
        env: [
          {
            name: 'APPLICATIONINSIGHTS_CONNECTION_STRING'
            value: monitoring.outputs.applicationInsightsConnectionString
          }
          {
            // App reads ApplicationInsights:ConnectionString; "__" becomes ":" in .NET config
            name: 'ApplicationInsights__ConnectionString'
            value: monitoring.outputs.applicationInsightsConnectionString
          }
          {
            name: 'AZURE_CLIENT_ID'
            value: quotesApiIdentity.outputs.clientId
          }
          {
            name: 'PORT'
            value: '8080'
          }
          {
            name: 'Jwt__Key'
            secretRef: 'jwt-key'
          }
          {
            // Picks SqlServerQuoteDbContext + the SQL Server migrations (InfrastructureExtensions)
            name: 'Database__Provider'
            value: 'SqlServer'
          }
          {
            // The app's identity needs the Service Bus Data Sender and Receiver roles, assigned by hand
            name: 'ServiceBus__Namespace'
            value: 'sb-quotes-sn01.servicebus.windows.net'
          }
          {
            // Passwordless: SqlClient gets an Entra token for the user-assigned identity named by User Id
            name: 'ConnectionStrings__Quotes'
            value: 'Server=tcp:${sqlServer.properties.fullyQualifiedDomainName},1433;Database=${sqlDb.name};Authentication=Active Directory Managed Identity;User Id=${quotesApiIdentity.outputs.clientId};Encrypt=True;TrustServerCertificate=False;Connection Timeout=30'
          }
          {
            name: 'SeedUser__Email'
            value: seedUserEmail
          }
          {
            name: 'SeedUser__Password'
            secretRef: 'seed-user-password'
          }
        ]
      }
    ]
    managedIdentities:{
      systemAssigned: false
      userAssignedResourceIds: [quotesApiIdentity.outputs.resourceId]
    }
    registries:[
      {
        server: containerRegistry.outputs.loginServer
        identity: quotesApiIdentity.outputs.resourceId
      }
    ]
    environmentResourceId: containerAppsEnvironment.id
    location: location
    tags: union(tags, { 'azd-service-name': 'quotes-api' })
  }
}
output AZURE_CONTAINER_REGISTRY_ENDPOINT string = containerRegistry.outputs.loginServer
output AZURE_RESOURCE_QUOTES_API_ID string = quotesApi.outputs.resourceId
output AZURE_SQL_SERVER_NAME string = sqlServer.name
output AZURE_SQL_SERVER_FQDN string = sqlServer.properties.fullyQualifiedDomainName
output AZURE_SQL_IDENTITY_NAME string = quotesApiIdentity.outputs.name
output AZURE_KEY_VAULT_NAME string = keyVault.name
output AZURE_KEY_VAULT_ENDPOINT string = keyVault.properties.vaultUri
