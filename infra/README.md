# Azure Container Apps deployment (azd + Bicep)

Compute in `canadacentral` (SQL in `canadaeast`, because Canada Central refused new SQL servers), one resource group (`rg-<env>`), disposable. No secrets, subscription IDs or connection strings are committed: passwords live in the local, git-ignored `.azure/` azd environment.

## What gets created
`aca-env` (Container Apps environment), Basic ACR, Log Analytics, one Azure SQL server with three Basic databases (catalog, listings, messaging), and five Container Apps: `catalog`, `listings`, `messaging`, `client`, `keycloak`.
Images are built **in Azure** (`remoteBuild: true`), so no local Docker is needed.

Ingress: all five apps are external. Catalog and Messaging were meant to be internal, but this environment type gave internal apps no routable address (calls returned 404), so they are public and still require a valid JWT.

## Deploy
```powershell
azd auth login
azd init -e campusly-m5            # accept the existing azure.yaml
azd env set AZURE_LOCATION canadacentral
azd env set AZURE_SUBSCRIPTION_ID <your subscription id>   # local only, never commit
azd env set SQL_ADMIN_PASSWORD <strong password>
azd env set KEYCLOAK_ADMIN_PASSWORD <strong password>
azd up                              # provision + build in ACR + deploy
./scripts/azure-migrate.ps1         # create the database schemas (one time)
azd show
```
Then restart the three APIs so they connect to migrated databases: `az containerapp revision restart` per app, or just redeploy with `azd deploy`.

## Smoke check
Client and Keycloak URLs are in `azd env get-values` (`CLIENT_URL`, `KEYCLOAK_URL`, `LISTINGS_URL`).
- `<LISTINGS_URL>/alive` and `<LISTINGS_URL>/health` should return 200.
- Catalog and Messaging are internal: check them from the Container Apps console (`curl http://localhost:8080/health`).
- Fresh private window: open the client, sign up/sign in through Keycloak, create a listing, message it, sign out.
Record only outcomes in `docs/evidence/milestone-5-azure.md`.

## Known limits (state them in the deck)
- Keycloak runs in `start-dev` mode with an in-container database: users are lost on restart and the realm has no seeded passwords, so register accounts at the sign-in page. Not production-grade.
- Listing photos use local container disk, so the Listings app is pinned to one replica and photos are lost on restart.
- Internal APIs are called over HTTPS using their internal FQDN; this environment type rejects `allowInsecure`.

## Teardown
```powershell
azd down --force --purge
```
