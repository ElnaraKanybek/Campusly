targetScope = 'subscription'

@minLength(1)
@maxLength(20)
@description('azd environment name, used in resource names (for example campusly-m5).')
param environmentName string

@description('Azure region for every resource.')
param location string = 'canadacentral'

@description('Region for Azure SQL only. Canada Central refused new SQL servers on the student subscription. Override with: azd env set SQL_LOCATION <region>.')
param sqlLocation string = 'canadaeast'

@secure()
@description('Azure SQL administrator password. Set with: azd env set SQL_ADMIN_PASSWORD <value>. Never commit.')
param sqlAdminPassword string

@secure()
@description('Keycloak bootstrap admin password. Set with: azd env set KEYCLOAK_ADMIN_PASSWORD <value>. Never commit.')
param keycloakAdminPassword string

@description('Image names azd writes to the environment after each deploy. Empty on the first provision.')
param catalogImageName string = ''
param listingsImageName string = ''
param messagingImageName string = ''
param clientImageName string = ''
param keycloakImageName string = ''

resource rg 'Microsoft.Resources/resourceGroups@2024-03-01' = {
  name: 'rg-${environmentName}'
  location: location
  tags: { 'azd-env-name': environmentName }
}

module resources 'resources.bicep' = {
  name: 'resources'
  scope: rg
  params: {
    environmentName: environmentName
    location: location
    sqlLocation: empty(sqlLocation) ? 'canadaeast' : sqlLocation
    sqlAdminPassword: sqlAdminPassword
    keycloakAdminPassword: keycloakAdminPassword
    catalogImageName: catalogImageName
    listingsImageName: listingsImageName
    messagingImageName: messagingImageName
    clientImageName: clientImageName
    keycloakImageName: keycloakImageName
  }
}

output AZURE_LOCATION string = location
output AZURE_RESOURCE_GROUP string = rg.name
output AZURE_CONTAINER_REGISTRY_ENDPOINT string = resources.outputs.registryLoginServer
output AZURE_CONTAINER_ENVIRONMENT_NAME string = resources.outputs.environmentName
output SQL_SERVER_NAME string = resources.outputs.sqlServerName
output SQL_SERVER_FQDN string = resources.outputs.sqlServerFqdn
output CLIENT_URL string = resources.outputs.clientUrl
output KEYCLOAK_URL string = resources.outputs.keycloakUrl
output LISTINGS_URL string = resources.outputs.listingsUrl
