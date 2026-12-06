targetScope = 'resourceGroup'

@description('Azure region for the disposable Milestone 5 environment.')
param location string = resourceGroup().location

@description('Container Apps environment name.')
param containerAppsEnvironmentName string = 'aca-env'

@description('Globally unique Azure Container Registry name.')
param containerRegistryName string = 'campusly${uniqueString(resourceGroup().id)}'

@description('Fully qualified image names pushed to the registry.')
param catalogImage string
param listingsImage string
param messagingImage string
param clientImage string

@secure()
@description('Catalog SQL connection string.')
param catalogConnectionString string
@secure()
@description('Listings SQL connection string.')
param listingsConnectionString string
@secure()
@description('Messaging SQL connection string.')
param messagingConnectionString string

@description('Keycloak issuer URL, including the campusly realm.')
param authAuthority string
@secure()
@description('Keycloak audience accepted by the APIs.')
param authAudience string
@description('Public client URL used for browser redirects and smoke checks.')
param clientPublicUrl string
@description('Catalog service URL reachable by Listings, Messaging, and Client.')
param catalogServiceUrl string
@description('Listings service URL reachable by Messaging and Client.')
param listingsServiceUrl string
@description('Messaging service URL reachable by Client.')
param messagingServiceUrl string

resource logAnalytics 'Microsoft.OperationalInsights/workspaces@2022-10-01' = {
  name: '${containerAppsEnvironmentName}-logs'
  location: location
  properties: {
	retentionInDays: 30
	sku: {
	  name: 'PerGB2018'
	}
  }
}

resource registry 'Microsoft.ContainerRegistry/registries@2023-07-01' = {
  name: containerRegistryName
  location: location
  sku: {
	name: 'Basic'
  }
  properties: {
	adminUserEnabled: false
  }
}

resource acaEnv 'Microsoft.App/managedEnvironments@2023-05-01' = {
  name: containerAppsEnvironmentName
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

var commonApiEnvironment = [
  {
	name: 'ASPNETCORE_ENVIRONMENT'
	value: 'Production'
  }
  {
	name: 'ASPNETCORE_URLS'
	value: 'http://+:8080'
  }
  {
	name: 'Authentication__Authority'
	value: authAuthority
  }
  {
	name: 'Authentication__Audience'
	value: authAudience
  }
]

resource catalog 'Microsoft.App/containerApps@2023-05-01' = {
  name: 'catalog'
  location: location
  identity: {
	type: 'SystemAssigned'
  }
  properties: {
	managedEnvironmentId: acaEnv.id
	configuration: {
	  ingress: {
		external: false
		targetPort: 8080
		transport: 'http'
	  }
	  registries: [
		{
		  server: registry.properties.loginServer
		  identity: 'system'
		}
	  ]
	  secrets: [
		{
		  name: 'catalog-connection-string'
		  value: catalogConnectionString
		}
	  ]
	}
	template: {
	  containers: [
		{
		  name: 'catalog'
		  image: catalogImage
		  resources: {
			cpu: 0.5
			memory: '1Gi'
		  }
		  env: concat(commonApiEnvironment, [
			{
			  name: 'ConnectionStrings__catalog-db'
			  secretRef: 'catalog-connection-string'
			}
		  ])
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
			  initialDelaySeconds: 10
			  periodSeconds: 30
			}
		  ]
		}
	  ]
	  scale: {
		minReplicas: 1
		maxReplicas: 2
	  }
	}
  }
}

resource listings 'Microsoft.App/containerApps@2023-05-01' = {
  name: 'listings'
  location: location
  identity: {
	type: 'SystemAssigned'
  }
  properties: {
	managedEnvironmentId: acaEnv.id
	configuration: {
	  ingress: {
		external: false
		targetPort: 8080
		transport: 'http'
	  }
	  registries: [
		{
		  server: registry.properties.loginServer
		  identity: 'system'
		}
	  ]
	  secrets: [
		{
		  name: 'listings-connection-string'
		  value: listingsConnectionString
		}
	  ]
	}
	template: {
	  containers: [
		{
		  name: 'listings'
		  image: listingsImage
		  resources: {
			cpu: 0.5
			memory: '1Gi'
		  }
		  env: concat(commonApiEnvironment, [
			{
			  name: 'ConnectionStrings__listings-db'
			  secretRef: 'listings-connection-string'
			}
			{
			  name: 'Services__Catalog'
			  value: catalogServiceUrl
			}
		  ])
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
			  initialDelaySeconds: 10
			  periodSeconds: 30
			}
		  ]
		}
	  ]
	  scale: {
		minReplicas: 1
		maxReplicas: 2
	  }
	}
  }
}

resource messaging 'Microsoft.App/containerApps@2023-05-01' = {
  name: 'messaging'
  location: location
  identity: {
	type: 'SystemAssigned'
  }
  properties: {
	managedEnvironmentId: acaEnv.id
	configuration: {
	  ingress: {
		external: false
		targetPort: 8080
		transport: 'http'
	  }
	  registries: [
		{
		  server: registry.properties.loginServer
		  identity: 'system'
		}
	  ]
	  secrets: [
		{
		  name: 'messaging-connection-string'
		  value: messagingConnectionString
		}
	  ]
	}
	template: {
	  containers: [
		{
		  name: 'messaging'
		  image: messagingImage
		  resources: {
			cpu: 0.5
			memory: '1Gi'
		  }
		  env: concat(commonApiEnvironment, [
			{
			  name: 'ConnectionStrings__messaging-db'
			  secretRef: 'messaging-connection-string'
			}
			{
			  name: 'Services__Catalog'
			  value: catalogServiceUrl
			}
			{
			  name: 'Services__Listings'
			  value: listingsServiceUrl
			}
		  ])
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
			  initialDelaySeconds: 10
			  periodSeconds: 30
			}
		  ]
		}
	  ]
	  scale: {
		minReplicas: 1
		maxReplicas: 2
	  }
	}
  }
}

resource client 'Microsoft.App/containerApps@2023-05-01' = {
  name: 'client'
  location: location
  identity: {
	type: 'SystemAssigned'
  }
  properties: {
	managedEnvironmentId: acaEnv.id
	configuration: {
	  ingress: {
		external: true
		targetPort: 8080
		transport: 'http'
		allowInsecure: false
	  }
	  registries: [
		{
		  server: registry.properties.loginServer
		  identity: 'system'
		}
	  ]
	}
	template: {
	  containers: [
		{
		  name: 'client'
		  image: clientImage
		  resources: {
			cpu: 0.5
			memory: '1Gi'
		  }
		  env: [
			{
			  name: 'ASPNETCORE_ENVIRONMENT'
			  value: 'Production'
			}
			{
			  name: 'ASPNETCORE_URLS'
			  value: 'http://+:8080'
			}
			{
			  name: 'Api__CatalogBaseUrl'
			  value: catalogServiceUrl
			}
			{
			  name: 'Api__ListingsBaseUrl'
			  value: listingsServiceUrl
			}
			{
			  name: 'Api__MessagingBaseUrl'
			  value: messagingServiceUrl
			}
			{
			  name: 'Auth__Authority'
			  value: authAuthority
			}
			{
			  name: 'Auth__ClientId'
			  value: 'campusly-client'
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
		  ]
		}
	  ]
	  scale: {
		minReplicas: 1
		maxReplicas: 2
	  }
	}
  }
}

resource catalogAcrPull 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(registry.id, catalog.id, 'AcrPull')
  scope: registry
  properties: {
	principalId: catalog.identity.principalId
	principalType: 'ServicePrincipal'
	roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', '7f951dda-4ed3-4680-a7ca-43fe172d538d')
  }
}

resource listingsAcrPull 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(registry.id, listings.id, 'AcrPull')
  scope: registry
  properties: {
	principalId: listings.identity.principalId
	principalType: 'ServicePrincipal'
	roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', '7f951dda-4ed3-4680-a7ca-43fe172d538d')
  }
}

resource messagingAcrPull 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(registry.id, messaging.id, 'AcrPull')
  scope: registry
  properties: {
	principalId: messaging.identity.principalId
	principalType: 'ServicePrincipal'
	roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', '7f951dda-4ed3-4680-a7ca-43fe172d538d')
  }
}

resource clientAcrPull 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(registry.id, client.id, 'AcrPull')
  scope: registry
  properties: {
	principalId: client.identity.principalId
	principalType: 'ServicePrincipal'
	roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', '7f951dda-4ed3-4680-a7ca-43fe172d538d')
  }
}

output containerRegistryLoginServer string = registry.properties.loginServer
output clientUrl string = 'https://${client.name}.${acaEnv.properties.defaultDomain}'
output expectedClientPublicUrl string = clientPublicUrl
