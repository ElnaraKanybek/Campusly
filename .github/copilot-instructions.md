# Campusly Copilot Instructions

## Architecture

This solution uses a strict project dependency direction:

- `CampusMarketplace.Domain` contains entities, enums, exceptions, and pure rules. It references no other project and no EF Core or ASP.NET Core package.
- `CampusMarketplace.Data` contains the EF Core context, configurations, migrations, and repositories. It references Domain only.
- `CampusMarketplace.Api` contains controllers, contracts, application services, and startup configuration. It references Domain through Data and references Data directly.

Keep dependencies one-way: Api -> Data -> Domain. Do not add a Data reference to Api.

## Project paths

- Domain entities and rules: `src/CampusMarketplace.Domain/`
- Data context, configurations, repositories, and migrations: `src/CampusMarketplace.Data/`
- API controllers, contracts, and services: `src/CampusMarketplace.Api/`
- Unit tests: `tests/CampusMarketplace.UnitTests/`
- Integration tests: `tests/CampusMarketplace.IntegrationTests/`
- EF commands use `--project src/CampusMarketplace.Data --startup-project src/CampusMarketplace.Api`.

## Conventions

Preserve existing routes, status codes, JSON shapes, and migration behavior. Keep EF configuration in one `IEntityTypeConfiguration<T>` class per entity under `CampusMarketplace.Data/Configurations/`. Put business rules that require no I/O in Domain; application services orchestrate repositories and other service interfaces.

Before completing changes, run `dotnet build CampusMarketplace.sln` and `dotnet test CampusMarketplace.sln`.
