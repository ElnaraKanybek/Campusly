# Milestone 5 S01–S04: Containers, Azure hosting, and runtime handoff

Status: done
Created: 2026-12-06
Issues: https://github.com/ElnaraKanybek/Campusly/issues/148, https://github.com/ElnaraKanybek/Campusly/issues/149, https://github.com/ElnaraKanybek/Campusly/issues/150, https://github.com/ElnaraKanybek/Campusly/issues/151

## Goal
Make the four .NET 10 services and Razor Pages client buildable as production containers, publishable to Azure Container Apps without source edits, and operable by another team member through documented secret setup, smoke validation, and teardown.

## Decisions
- Owning area: solution infrastructure; this work does not change business APIs or schemas.
- Use multi-stage Dockerfiles with non-root runtime images and `ASPNETCORE_URLS=http://+:8080` for Container Apps.
- Keep secrets out of source, Dockerfiles, and checked-in evidence. Deployment-time environment variables and secret references are authoritative.
- Keep the AppHost as the local developer orchestrator. Azure deployment assets are parameterized and independently reproducible.
- Actual Azure smoke output is not fabricated; the evidence document contains commands, expected checks, and fields to fill after an authenticated deployment.

## API contract
No business endpoint changes. Existing `/alive` and database-aware `/health` endpoints are used for container and Azure health checks.

## Schema changes
None.

## Tasks
1. [x] Add multi-stage Dockerfiles and `.dockerignore` files for Catalog, Listings, Messaging, and Client.
2. [x] Configure forwarded HTTPS headers and container-safe URLs without weakening development behavior.
3. [x] Add parameterized Azure Container Apps deployment assets and environment/secret mapping.
4. [x] Document prerequisites, secret setup, deployment, smoke checks, evidence capture, and teardown.
5. [x] Document paired deployment/teardown and separate-device fallback recording.
6. [x] Build, test, validate container definitions, and inspect the final diff.

## Validation
- `dotnet build CampusMarketplace.sln` — zero errors and no new warnings.
- `dotnet test CampusMarketplace.sln` — all available tests pass.
- Build each container with Docker when available; otherwise validate Dockerfile project paths and publish inputs.
- Run `aspire run --project src/CampusMarketplace.AppHost` when local container prerequisites are available.
- Azure commands remain credential-dependent and must be run by an authenticated team member.

## Risks / open questions
- Aspire/Azure CLI versions may not be installed in this environment; use checked-in parameterized assets and document the required tool versions.
- Azure resource names, region, subscription, and URLs must be supplied at deployment time.
