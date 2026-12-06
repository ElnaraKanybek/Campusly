# Milestone 5 Azure smoke evidence

Status: pending authenticated deployment

This document is a capture sheet, not a substitute for running the deployment. Do not record subscription IDs, tenant IDs, SQL connection strings, Keycloak credentials, access tokens, or unredacted command output.

## Deployment metadata

| Field | Value |
|---|---|
| Date/time (UTC) | _fill after deployment_ |
| Operator 1 | _name_ |
| Operator 2 / reviewer | _name_ |
| Azure region | _region only; no subscription ID_ |
| Resource group | _name_ |
| Git commit | _short SHA_ |
| `azd` version | _version_ |
| .NET SDK version | _version_ |
| Aspire CLI version | _version or not used_ |

## Provisioning result

Commands run: `azd provision`, `azd deploy`, `azd show`.

| Check | Result | Evidence reference |
|---|---|---|
| `aca-env` exists | _pass/fail_ | _redacted screenshot or log filename_ |
| ACR exists and images deployed | _pass/fail_ | _filename_ |
| Catalog Container App healthy | _pass/fail_ | _filename_ |
| Listings Container App healthy | _pass/fail_ | _filename_ |
| Messaging Container App healthy | _pass/fail_ | _filename_ |
| Client Container App healthy | _pass/fail_ | _filename_ |
| Only client has external ingress | _pass/fail_ | _filename_ |
| No source edits were required for configuration | _pass/fail_ | _git diff reference_ |

## Health checks

Record status codes and short response summaries only. Redact hostnames if they reveal private infrastructure.

| Resource | `/alive` | `/health` | Notes |
|---|---:|---:|---|
| Catalog | _200/other_ | _200/503/other_ | _ |
| Listings | _200/other_ | _200/503/other_ | _ |
| Messaging | _200/other_ | _200/503/other_ | _ |
| Client `/` | _200/other_ | n/a | _ |

## Fresh-browser smoke journey

Run in a separate private window after clearing any previous session. Record pass/fail and the UTC time; never record credentials or tokens.

- [ ] Home loads over HTTPS.
- [ ] Search and listing detail load while signed out.
- [ ] Sign-in reaches the campusly Keycloak realm.
- [ ] Profile creation or profile loading succeeds.
- [ ] My Listings loads for the signed-in user.
- [ ] Inbox loads, and sending a message succeeds.
- [ ] Sign-out clears the session.
- [ ] A protected page after sign-out returns to sign-in.

## Pair deployment and teardown

1. Operator 1 shares the environment name and the redacted `azd show` output with Operator 2.
2. Operator 2 independently runs the health checks and repeats the fresh-browser journey.
3. Both operators confirm the evidence contains no secrets and commit only this redacted record.
4. Operator 1 runs `azd down --force --purge` (or deletes the disposable resource group) while Operator 2 watches the resource graph.
5. Both operators confirm the resource group, Container Apps environment, registry, logs, and temporary databases are gone.
6. Rotate any credentials used for the demonstration.

## Separate-device fallback recording

If the second operator cannot use the same workstation, record a short screen capture on a separate device showing: repository commit, tool versions, `azd show` with sensitive values hidden, the client URL, one health result from each service, the fresh-browser journey, and the teardown result. Do not show terminals containing environment values, browser developer tools, cookies, tokens, or subscription/tenant IDs. Store the redacted recording reference here:

- Recording filename/link: _fill after capture_
- Device/operator: _fill_
- Date/time (UTC): _fill_
