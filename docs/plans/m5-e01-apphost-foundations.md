# Milestone 5 E01: ServiceDefaults and AppHost foundations

Status: done
Created: 2026-11-06
Issue: https://github.com/ElnaraKanybek/Campusly/issues/144

## Goal
Add shared .NET Aspire service defaults and a .NET 10 AppHost for the split Campusly services. The AppHost will compose the Razor Pages client, Catalog, Listings, and Messaging APIs with stable resource names and persistent local SQL Server resources; every runnable web project will expose consistent Aspire health and telemetry endpoints.

## Decisions
- Owning area: solution infrastructure — AppHost and ServiceDefaults are cross-cutting infrastructure for all service hosts, not a business capability.
- Use the standard `Microsoft.NET.Sdk` AppHost project with `Aspire.Hosting.AppHost` and `Aspire.Hosting.Dotnet`; do not use the obsolete Aspire AppHost SDK or generic type-based project registration.
- Use `AddDotnetProject(resourceName, projectPath)` with stable logical names `client`, `catalog`, `listings`, and `messaging`.
- Use one SQL Server container resource per service database (`catalog-db`, `listings-db`, `messaging-db`) with named persistent volumes and `AddDatabase` logical names matching the service connection-string keys.
- Add `ServiceDefaults` as a shared project referenced by each API and the Razor Pages client. Each host calls `AddServiceDefaults()` during registration and `MapDefaultEndpoints()` after building. Existing database-aware `/health` routes remain intact; the shared extension adds `/alive` to avoid route collisions.
- Keep database resources local to the AppHost. Cross-service HTTP references and service-discovery configuration are left for issue #145; this issue only establishes the foundations and database references needed for independent startup.

## API contract
No public API routes or DTOs change. Each host gains the standard Aspire health endpoints through `MapDefaultEndpoints()`; existing `/health` behavior remains available until the service-specific health mapping is consolidated by the implementation.

## Schema changes
None. Database schemas and migrations remain owned by their existing service projects.

## Tasks
1. [x] Add `src/CampusMarketplace.ServiceDefaults/CampusMarketplace.ServiceDefaults.csproj` with .NET 10-compatible Aspire support packages, OpenTelemetry, health checks, resilience, and service discovery registration.
2. [x] Add the ServiceDefaults extension implementation under `src/CampusMarketplace.ServiceDefaults/Extensions.cs`, exposing `AddServiceDefaults()` and `MapDefaultEndpoints()` with shared `/alive` liveness checks while preserving service database `/health` routes.
3. [x] Add `src/CampusMarketplace.AppHost/CampusMarketplace.AppHost.csproj` using `Microsoft.NET.Sdk`, `Aspire.Hosting.AppHost`, `Aspire.Hosting.Dotnet`, and the SQL Server hosting integration without obsolete APIs.
4. [x] Add `src/CampusMarketplace.AppHost/Program.cs` with stable `AddSqlServer`/`AddDatabase` resources, persistent volumes, `AddDotnetProject` registrations, and project references for the client and three APIs.
5. [x] Add the AppHost and ServiceDefaults projects to `CampusMarketplace.sln`; add project references from each runnable API and the Razor Pages client to ServiceDefaults.
6. [x] Update each host `Program.cs` (`Catalog.Api`, `Listings.Api`, `Messaging.Api`, and `Client`) to call `AddServiceDefaults()` and `MapDefaultEndpoints()`.
7. [x] Keep local configuration secret-free; database references are supplied by AppHost and existing per-environment configuration remains unchanged.
8. [x] Update README/startup documentation with `aspire run`, direct service startup, stable resource names, persistence, and health endpoints.
9. [x] Build the solution and AppHost successfully with no compiler errors or new warnings from the Aspire foundation.

## Validation
- `dotnet build CampusMarketplace.sln` — zero errors and no new warnings, including Aspire deprecation warnings.
- `dotnet test CampusMarketplace.sln` — existing tests pass.
- `dotnet run --project src/CampusMarketplace.Catalog.Api` — service remains independently runnable and its health endpoint responds.
- `dotnet run --project src/CampusMarketplace.Listings.Api` — service remains independently runnable and its health endpoint responds.
- `dotnet run --project src/CampusMarketplace.Messaging.Api` — service remains independently runnable and its health endpoint responds.
- `dotnet run --project src/CampusMarketplace.Client` — Razor Pages client remains independently runnable.
- `aspire run --project src/CampusMarketplace.AppHost` — dashboard lists `client`, `catalog`, `listings`, `messaging`, `catalog-db`, `listings-db`, and `messaging-db`; resources become healthy when local container prerequisites are available.

## Risks / open questions
- Aspire package versions and the exact `AddSqlServer` overload must match the installed .NET 10/Aspire SDK; verify with package restore and compiler errors rather than using obsolete examples.
- Existing service-specific `/health` mappings may overlap with `MapDefaultEndpoints()`; preserve the existing response contract or remove only redundant mappings after confirming all health tests and callers.
- Issue #145 will add service discovery references and cross-service client routing; avoid duplicating those decisions in this foundation change.
