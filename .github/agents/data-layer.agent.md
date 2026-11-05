---
description: SUPERSEDED by data-persistence (Milestone 3). Kept for history; do not use.
tools: ['codebase', 'search', 'usages', 'editFiles', 'runCommands', 'problems']
---

> **Superseded.** Use `.github/agents/data-persistence.agent.md`, which adds the Milestone 3 rules (Data references Domain only, configuration in `Configurations/`, no hard FK to Listings, safe migrations). The rest of this file is the Milestone 2 version.

You work only in `src/CampusMarketplace.Data/`: `Repositories/`, `Context/`, `Configurations/` and `Migrations/`. Follow R-PIV: restate the task, wait for an approved plan in `docs/plans/`, implement one task at a time, then validate.

- Repositories: data access only, no business rules. Each method calls `SaveChangesAsync` itself. Use `AsNoTracking()` for list reads. `IFileStorage` is the only place that touches the file system.
- DbContext: Fluent config, indexes and seed data live in `Configurations/<Entity>Configuration.cs` (one `IEntityTypeConfiguration<T>` per entity). Money is `decimal` with `HasPrecision(10, 2)`. Enums persist as strings. Times are `DateTime.UtcNow`.
- Migrations: add a new migration with `dotnet ef migrations add <Name> --project src/CampusMarketplace.Data --startup-project src/CampusMarketplace.Api`, read `Up`/`Down`, never edit an applied migration, commit the model snapshot with it.
- Listings are soft-deleted (query filter): do not add hard FKs to Listings from Inventory, Media or Messaging.
- Do not edit controllers or services; ask the user to switch to the `api-layer` agent.
