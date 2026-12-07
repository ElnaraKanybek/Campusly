# Milestone 5 Azure smoke evidence

Status: deployed to Azure Container Apps; journey verified by Operator 1; second-operator verification and teardown still pending.

No subscription IDs, tenant IDs, connection strings, credentials or tokens are recorded here. Hostnames are omitted.

## Deployment metadata

| Field | Value |
|---|---|
| Date/time (UTC) | 2026-12-07 09:31 (health checks) |
| Operator 1 | Semen |
| Operator 2 / reviewer | Fanuel, Elnara |
| Azure region | canadacentral (apps, registry, logs); westus3 (Azure SQL only, see deviations) |
| Resource group | rg-campusly-m5b |
| Git commit | bb38469e |
| `azd` version | 1.40.1 |
| .NET SDK version | 10.0.400 |
| Aspire CLI version | not used |

## Provisioning result

Commands run: `azd provision`, `azd deploy`, `azd show`, plus manual `az containerapp` registry and ingress commands (see deviations).

| Check | Result | Evidence |
|---|---|---|
| `aca-env` exists | pass | `az resource list -g rg-campusly-m5b` lists `aca-env` |
| ACR exists and images deployed | pass | `az acr repository list` shows catalog, client, keycloak, listings, messaging repositories |
| Catalog Container App healthy | pass | `/health` returned 200 |
| Listings Container App healthy | pass | `/health` returned 200 (`"database":"Up"`) |
| Messaging Container App healthy | pass | `/health` returned 200 |
| Client Container App healthy | pass | `GET /` returned 200 |
| Only client has external ingress | **fail** | All five apps have external ingress. Internal ingress gave Catalog and Messaging no routable address in this environment type (calls returned 404), so they were made external. They still require a valid JWT. |
| No source edits were required for configuration | **fail** | `azure.yaml` and `infra/*.bicep` were rewritten; a Keycloak Dockerfile, an Azure realm file and `scripts/azure-migrate.ps1` were added. |

## Resource inventory (rg-campusly-m5b)

Log Analytics workspace, Container Registry, managed identity, Container Apps environment `aca-env`, Azure SQL server with databases `catalog`, `listings`, `messaging` (and `master`), and Container Apps `catalog`, `listings`, `messaging`, `client`, `keycloak`.

## Health checks

| Resource | `/alive` | `/health` | Notes |
|---|---:|---:|---|
| Catalog | 401 | 200 | `/alive` requires authentication in the deployed app |
| Listings | 401 | 200 | `/health` body: service listings, status Healthy, database Up |
| Messaging | 401 | 200 | |
| Client `/` | 200 | n/a | |

`/alive` is mapped by the shared ServiceDefaults but sits behind the default authorization, so it returns 401 to anonymous callers. `/health` is anonymous and is the health endpoint used as evidence. Container Apps use their default TCP probes.

## Fresh-browser smoke journey

Run in a private window by Operator 1 (Semen) on 2026-12-07.

- [x] Home loads over HTTPS.
- [x] Search and listing detail load while signed out.
- [x] Sign-in reaches the campusly Keycloak realm.
- [x] Profile creation succeeds.
- [x] My Listings loads for the signed-in user.
- [x] Inbox loads, and sending a message succeeds.
- [x] Sign-out clears the session.
- [x] A protected page after sign-out returns to sign-in.

## Deviations and trade-offs

1. **SQL in westus3.** canadacentral, then canadaeast and eastus2 and northcentralus, refused new SQL servers for the student subscription (region capacity or policy). Everything else stays in canadacentral.
2. **Images built locally.** ACR Tasks (cloud builds) are not permitted on the student subscription, so `azd` builds with local Docker and pushes to ACR.
3. **Registry pull uses the registry admin login,** stored as a Container App secret. Managed-identity pulls were silently dropped on this environment type.
4. **Catalog and Messaging are public** (JWT required) because internal ingress was not routable here.
5. **Keycloak runs in dev mode** with an in-container database: users reset if it restarts, and the realm has no seeded passwords.
6. **Listing photos use container disk,** so Listings is pinned to one replica.
7. **Databases are migrated by `scripts/azure-migrate.ps1`** from the operator's machine, because the APIs only migrate in Development.

## Pair deployment and teardown

1. Operator 1 shares the environment name and redacted `azd show` output with Operator 2. _pending_
2. Operator 2 independently runs the health checks and repeats the journey. _pending_
3. Both confirm this record contains no secrets. _pending_
4. Operator 1 runs `azd down --force --purge` after grading while Operator 2 watches the resource graph. _pending_
5. Both confirm the resource group and its contents are gone. _pending_
6. Rotate credentials used for the demonstration (SQL admin, Keycloak admin, registry admin password). _pending_

Also delete the unused first group: `az group delete -n rg-campusly-m5 --yes`.

## Separate-device fallback recording

- Recording filename/link: _fill after capture_
- Device/operator: _fill_
- Date/time (UTC): _fill_
