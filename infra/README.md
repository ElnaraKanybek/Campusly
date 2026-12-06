# Azure Container Apps deployment

This deployment is intentionally parameterized. Do not put subscription IDs, passwords, tokens, SQL connection strings, or Keycloak client secrets in this repository.

## Prerequisites

- .NET 10 SDK and Docker Desktop
- Azure CLI, Azure Developer CLI (`azd`), and permission to create resources, role assignments, and managed identities
- An Azure subscription and one disposable resource group
- A Keycloak realm reachable from the deployed client and APIs
- Three SQL Server databases, or connection strings to existing disposable databases

## Provision and deploy

Run from the repository root. Choose a short, disposable environment name and region first.

```powershell
azd auth login
azd init --environment campusly-m5
azd env set AZURE_LOCATION eastus
azd env set AZURE_RESOURCE_GROUP campusly-m5-rg
azd env set AZURE_SUBSCRIPTION_ID '<set locally; never commit>'
azd env set catalogConnectionString '<set locally; never commit>'
azd env set listingsConnectionString '<set locally; never commit>'
azd env set messagingConnectionString '<set locally; never commit>'
azd env set authAuthority 'https://<keycloak-host>/realms/campusly'
azd env set authAudience '<deployment audience>'
azd env set clientPublicUrl 'https://<client-fqdn>'
azd env set catalogServiceUrl 'http://catalog'
azd env set listingsServiceUrl 'http://listings'
azd env set messagingServiceUrl 'http://messaging'
azd provision
azd deploy
azd show
```

The Bicep template creates `aca-env`, a Basic ACR, a Log Analytics workspace, and four Container Apps. Only `client` has external ingress. The API apps use internal HTTP ingress and must be assigned URLs that resolve inside the Container Apps environment. If the deployment uses different internal DNS names, change only the local `azd env set` values and redeploy; do not edit application source.

`azd deploy` builds the four Dockerfiles and pushes the images to the provisioned registry. Review `azd show` and the portal resource graph before sharing any output; redact subscription IDs, tenant IDs, registry credentials, connection strings, and tokens.

## Secret handling

- Store deployment values in the local `azd` environment or an approved CI secret store.
- Use Key Vault references or managed secret injection for a long-lived environment; do not use checked-in `appsettings.Production.json` for secrets.
- Rotate temporary SQL and Keycloak credentials after the demonstration.
- Never paste `azd env get-values`, raw deployment JSON, or browser access tokens into the repository.

## Health and smoke checks

Use the client URL from `azd show`. The APIs are internal, so check their `/alive` and `/health` endpoints from a temporary diagnostic container or the Container Apps console. Expected results are HTTP 200 and a healthy database status.

```powershell
$clientUrl = '<client URL from azd show>'
Invoke-WebRequest "$clientUrl/" -UseBasicParsing
Invoke-WebRequest "$clientUrl/search" -UseBasicParsing
# From an authenticated diagnostic shell inside the environment:
Invoke-WebRequest 'http://catalog/alive' -UseBasicParsing
Invoke-WebRequest 'http://catalog/health' -UseBasicParsing
Invoke-WebRequest 'http://listings/alive' -UseBasicParsing
Invoke-WebRequest 'http://listings/health' -UseBasicParsing
Invoke-WebRequest 'http://messaging/alive' -UseBasicParsing
Invoke-WebRequest 'http://messaging/health' -UseBasicParsing
```

Complete the browser journey in a fresh private window: open home, search, listing detail, sign in through Keycloak, create or view the profile, open My Listings, open Inbox, send a message, sign out, and verify that a protected page sends the browser back to sign-in. Record only outcomes and redacted URLs in `docs/evidence/milestone-5-azure.md`.
