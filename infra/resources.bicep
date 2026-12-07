targetScope = 'resourceGroup'

param environmentName string
param location string
param sqlLocation string

@secure()
param sqlAdminPassword string
@secure()
param keycloakAdminPassword string

param catalogImageName string
param listingsImageName string
param messagingImageName string
param clientImageName string
param keycloakImageName string

var token = toLower(uniqueString(subscription().id, environmentName, location))
var sqlAdminLogin = 'campuslyadmin'

// Placeholder that listens on 8080, so the first provision succeeds before any image exists.
// `azd deploy` replaces it with the real image built in ACR.
var placeholderImage = 'mcr.microsoft.com/dotnet/samples:aspnetapp'

// ---------- Observability, registry, identity ----------
resource logs 'Microsoft.OperationalInsights/workspaces@2022-10-01' = {
  name: 'log-${environmentName}'
  location: location
  properties: {
    retentionInDays: 30
    sku: { name: 'PerGB2018' }
  }
}

resource registry 'Microsoft.ContainerRegistry/registries@2023-07-01' = {
  name: 'cr${token}'
  location: location
  sku: { name: 'Basic' }
  properties: { adminUserEnabled: true }
}

resource pullIdentity 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' = {
  name: 'id-${environmentName}-pull'
  location: location
}

// Created before any Container App so the first image pull cannot race the role assignment.
resource acrPull 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(registry.id, pullIdentity.id, 'AcrPull')
  scope: registry
  properties: {
    principalId: pullIdentity.properties.principalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', '7f951dda-4ed3-4680-a7ca-43fe172d538d')
  }
}

resource acaEnv 'Microsoft.App/managedEnvironments@2024-03-01' = {
  name: 'aca-env'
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

// ---------- Azure SQL: one server, one database per service ----------
resource sql 'Microsoft.Sql/servers@2023-08-01-preview' = {
  name: 'sql-${environmentName}-${token}'
  location: sqlLocation
  properties: {
    administratorLogin: sqlAdminLogin
    administratorLoginPassword: sqlAdminPassword
    minimalTlsVersion: '1.2'
    publicNetworkAccess: 'Enabled'
  }
}

// 0.0.0.0 means "Azure services" (the Container Apps). Your own IP is added temporarily by scripts/azure-migrate.ps1.
resource sqlAllowAzure 'Microsoft.Sql/servers/firewallRules@2023-08-01-preview' = {
  parent: sql
  name: 'AllowAzureServices'
  properties: { startIpAddress: '0.0.0.0', endIpAddress: '0.0.0.0' }
}

var dbNames = ['catalog', 'listings', 'messaging']

resource dbs 'Microsoft.Sql/servers/databases@2023-08-01-preview' = [for name in dbNames: {
  parent: sql
  name: name
  location: sqlLocation
  sku: { name: 'Basic', tier: 'Basic' }
  properties: { maxSizeBytes: 2147483648 }
}]

var sqlHost = sql.properties.fullyQualifiedDomainName
var baseConnection = 'Server=tcp:${sqlHost},1433;User ID=${sqlAdminLogin};Password=${sqlAdminPassword};Encrypt=True;TrustServerCertificate=False;MultipleActiveResultSets=True;Connection Timeout=30;'

// ---------- Endpoints derived from the environment domain (no circular references) ----------
var domain = acaEnv.properties.defaultDomain
var clientUrl = 'https://client.${domain}'
var keycloakUrl = 'https://keycloak.${domain}'
var listingsPublicUrl = 'https://listings.${domain}'
var authority = '${keycloakUrl}/realms/campusly'

// Service-to-service URLs use each app's own FQDN over HTTPS. This environment type rejects
// allowInsecure, so plain-HTTP short names would be redirected to HTTPS.
var catalogInternal = 'https://${catalog.properties.configuration.ingress.fqdn}'
var listingsInternal = 'https://${listings.properties.configuration.ingress.fqdn}'
var messagingInternal = 'https://${messaging.properties.configuration.ingress.fqdn}'

// Image pulls use the registry admin login. Managed-identity pulls were silently dropped on this
// environment type (registries came back null), so the credential is declared with each app instead.
var acrSecret = { name: 'acr-password', value: registry.listCredentials().passwords[0].value }
var registryConfig = [
  {
    server: registry.properties.loginServer
    username: registry.listCredentials().username
    passwordSecretRef: 'acr-password'
  }
]

var apiCommonEnv = [
  { name: 'ASPNETCORE_ENVIRONMENT', value: 'Production' }
  { name: 'ASPNETCORE_URLS', value: 'http://+:8080' }
  { name: 'Authentication__Authority', value: authority }
  { name: 'Authentication__Audience', value: 'campusly-api' }
]

// ---------- Keycloak (disposable dev-mode instance with the campusly realm baked into its image) ----------
resource keycloak 'Microsoft.App/containerApps@2024-03-01' = {
  name: 'keycloak'
  location: location
  tags: { 'azd-service-name': 'keycloak' }
    properties: {
    managedEnvironmentId: acaEnv.id
    configuration: {
      ingress: { external: true, targetPort: 8080, transport: 'auto', allowInsecure: false }
      registries: registryConfig
      secrets: [acrSecret, { name: 'kc-admin-password', value: keycloakAdminPassword }]
    }
    template: {
      containers: [
        {
          name: 'keycloak'
          image: empty(keycloakImageName) ? placeholderImage : keycloakImageName
          args: empty(keycloakImageName) ? [] : ['start-dev', '--import-realm']
          resources: { cpu: json('1.0'), memory: '2Gi' }
          env: [
            { name: 'KC_BOOTSTRAP_ADMIN_USERNAME', value: 'admin' }
            { name: 'KC_BOOTSTRAP_ADMIN_PASSWORD', secretRef: 'kc-admin-password' }
            { name: 'KC_HOSTNAME', value: keycloakUrl }
            { name: 'KC_PROXY_HEADERS', value: 'xforwarded' }
            { name: 'KC_HTTP_ENABLED', value: 'true' }
            { name: 'KC_HEALTH_ENABLED', value: 'true' }
            { name: 'CLIENT_URL', value: clientUrl }
          ]
        }
      ]
      // One replica only: dev mode keeps users in an in-container database.
      scale: { minReplicas: 1, maxReplicas: 1 }
    }
  }
}

// ---------- Catalog (external ingress: this environment type gave internal apps no routable address; JWT is still required) ----------
resource catalog 'Microsoft.App/containerApps@2024-03-01' = {
  name: 'catalog'
  location: location
  tags: { 'azd-service-name': 'catalog' }
  dependsOn: [dbs]
  properties: {
    managedEnvironmentId: acaEnv.id
    configuration: {
      ingress: { external: true, targetPort: 8080, transport: 'http', allowInsecure: false }
      registries: registryConfig
      secrets: [acrSecret, { name: 'catalog-db', value: '${baseConnection}Initial Catalog=catalog;' }]
    }
    template: {
      containers: [
        {
          name: 'catalog'
          image: empty(catalogImageName) ? placeholderImage : catalogImageName
          resources: { cpu: json('0.5'), memory: '1Gi' }
          env: concat(apiCommonEnv, [
            { name: 'ConnectionStrings__catalog-db', secretRef: 'catalog-db' }
          ])
        }
      ]
      scale: { minReplicas: 1, maxReplicas: 1 }
    }
  }
}

// ---------- Listings (external: the browser loads listing photos from it) ----------
resource listings 'Microsoft.App/containerApps@2024-03-01' = {
  name: 'listings'
  location: location
  tags: { 'azd-service-name': 'listings' }
  dependsOn: [dbs]
  properties: {
    managedEnvironmentId: acaEnv.id
    configuration: {
      ingress: { external: true, targetPort: 8080, transport: 'http', allowInsecure: false }
      registries: registryConfig
      secrets: [acrSecret, { name: 'listings-db', value: '${baseConnection}Initial Catalog=listings;' }]
    }
    template: {
      containers: [
        {
          name: 'listings'
          image: empty(listingsImageName) ? placeholderImage : listingsImageName
          resources: { cpu: json('0.5'), memory: '1Gi' }
          env: concat(apiCommonEnv, [
            { name: 'ConnectionStrings__listings-db', secretRef: 'listings-db' }
            { name: 'Services__Catalog', value: catalogInternal }
          ])
        }
      ]
      // Photos are stored on the container's local disk, so keep a single replica.
      scale: { minReplicas: 1, maxReplicas: 1 }
    }
  }
}

// ---------- Messaging (external ingress, same reason as Catalog; JWT is still required) ----------
resource messaging 'Microsoft.App/containerApps@2024-03-01' = {
  name: 'messaging'
  location: location
  tags: { 'azd-service-name': 'messaging' }
  dependsOn: [dbs]
  properties: {
    managedEnvironmentId: acaEnv.id
    configuration: {
      ingress: { external: true, targetPort: 8080, transport: 'http', allowInsecure: false }
      registries: registryConfig
      secrets: [acrSecret, { name: 'messaging-db', value: '${baseConnection}Initial Catalog=messaging;' }]
    }
    template: {
      containers: [
        {
          name: 'messaging'
          image: empty(messagingImageName) ? placeholderImage : messagingImageName
          resources: { cpu: json('0.5'), memory: '1Gi' }
          env: concat(apiCommonEnv, [
            { name: 'ConnectionStrings__messaging-db', secretRef: 'messaging-db' }
            { name: 'Services__Catalog', value: catalogInternal }
            { name: 'Services__Listings', value: listingsInternal }
          ])
        }
      ]
      scale: { minReplicas: 1, maxReplicas: 1 }
    }
  }
}

// ---------- Client (external) ----------
resource client 'Microsoft.App/containerApps@2024-03-01' = {
  name: 'client'
  location: location
  tags: { 'azd-service-name': 'client' }
    properties: {
    managedEnvironmentId: acaEnv.id
    configuration: {
      ingress: { external: true, targetPort: 8080, transport: 'http', allowInsecure: false }
      registries: registryConfig
      secrets: [acrSecret]
    }
    template: {
      containers: [
        {
          name: 'client'
          image: empty(clientImageName) ? placeholderImage : clientImageName
          resources: { cpu: json('0.5'), memory: '1Gi' }
          env: [
            { name: 'ASPNETCORE_ENVIRONMENT', value: 'Production' }
            { name: 'ASPNETCORE_URLS', value: 'http://+:8080' }
            { name: 'Api__CatalogBaseUrl', value: catalogInternal }
            // Public on purpose: ApiLocation builds photo URLs that the browser loads directly.
            { name: 'Api__ListingsBaseUrl', value: listingsPublicUrl }
            { name: 'Api__MessagingBaseUrl', value: messagingInternal }
            { name: 'Auth__Authority', value: authority }
            { name: 'Auth__ClientId', value: 'campusly-client' }
          ]
        }
      ]
      scale: { minReplicas: 1, maxReplicas: 1 }
    }
  }
}

output registryLoginServer string = registry.properties.loginServer
output environmentName string = acaEnv.name
output sqlServerName string = sql.name
output sqlServerFqdn string = sqlHost
output clientUrl string = clientUrl
output keycloakUrl string = keycloakUrl
output listingsUrl string = listingsPublicUrl
