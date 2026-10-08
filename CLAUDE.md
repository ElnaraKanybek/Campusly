# Campusly — Campus Marketplace API

Students buy and sell used items on campus (textbooks, calculators, dorm furniture). Milestone 1 is the back end only: one ASP.NET Core Web API, one SQL Server database, no UI. Everything is exercised over HTTP via Swagger and `.http` files.

## Stack

- .NET 10, ASP.NET Core Web API (controllers, not minimal APIs — except `/health`)
- EF Core 10 + SQL Server LocalDB (`(localdb)\MSSQLLocalDB`, database `CampusMarketplace`)
- `dotnet-ef` 10.0.12 as a local tool (`.config/dotnet-tools.json`)
- Swashbuckle for Swagger (`/swagger`), JWT issued by the Auth area (not yet enforced on endpoints)
- Single project: `src/CampusMarketplace.Api/`, solution `CampusMarketplace.sln`

## Commands

```powershell
dotnet tool restore                                   # once, for dotnet-ef
dotnet build CampusMarketplace.sln
dotnet test CampusMarketplace.sln                     # unit tests, no database needed
dotnet run --project src/CampusMarketplace.Api        # http://localhost:5000/swagger
dotnet ef migrations add <Name> --project src/CampusMarketplace.Api
./scripts/reset-databases.ps1                         # drop DB + uploads; recreated on next start
```

Migrations apply automatically on startup in Development. `Jwt:SigningKey` must be set (it is in `appsettings.Development.json`) or the app refuses to start.

## Architecture (one-paragraph version)

Layered, organised by **feature area**: Controller → Service interface → Repository → `CampusMarketplaceDbContext`. Areas: Users, Auth, Categories, Listings, Inventory, Filters, Search, Media, Messaging (Conversations). Each area owns its controller, service, repositories, and tables. **Another area may only call it through its service interface — never its repository or DbSet.** The single sanctioned exception: `SearchRepository` reads `Listings` directly (read-only).

## Conventions — follow these exactly

**Controllers** (`Controllers/`)
- `[ApiController]` + `[Route("api/[controller]")]`, primary-constructor injection of the service interface only.
- Map models → DTOs with `ToDto()` extensions in `Controllers/DtoMappings.cs`. Never return models.
- Translate exceptions with explicit `try/catch` per action (no global filter/middleware):
  `InvalidOperationException`→400, `NotFoundException`→404, `ConflictException`→409, `ForbiddenException`→403, `UnauthorizedAccessException`→401, `LockedException`→423, `FilterValidationFailedException`→400 with `errors`.
- Error body is always `new { error = exception.Message }`.
- Create → `CreatedAtAction` (201); update → 200; delete → 204; service returning `null`/`false` → 404.

**Services** (`Services/`)
- `public sealed class XService(...) : IXService`, primary constructors.
- All validation and business rules live here. Throw `InvalidOperationException` with a user-facing message for rule violations.
- Accept request DTOs, return **models** (never DTOs). Return `null` for "not found" on get/update, `bool` on delete.
- Multi-area writes go through `IUnitOfWork.InTransaction(...)`.

**Repositories** (`Repositories/`)
- Data access only, no rules. Each method calls `SaveChangesAsync` itself. Use `AsNoTracking()` for list reads.
- `IFileStorage` is the only place that touches the file system.

**Models / DTOs**
- Models in `Models/` with data annotations; Fluent config, indexes, and seed data in `Data/CampusMarketplaceDbContext.cs`.
- DTOs in `DTOs/<Area>Request.cs` as `sealed record`s — both request and response records live in the same file.

**General C#**
- Block-scoped `namespace X { }` (not file-scoped), matching the existing code.
- Nullable enabled, implicit usings, braces on every `if`, `is null` / `is not null`.
- All times `DateTime.UtcNow`. Money is `decimal` with `HasPrecision(10, 2)`. Enums persist as strings (`HasConversion<string>()`).
- Comments are rare and explain *why*, not what.

## Testing norms

Unit tests live in `tests/CampusMarketplace.Api.Tests/` (xUnit + NSubstitute). They cover **services only**: substitute the repositories and other areas' service interfaces, one `<Name>ServiceTests.cs` per service under `Services/`, named `Method_Scenario_Outcome`. Controllers and repositories are not unit-tested; exercise them over HTTP.

Before calling work done:
1. `dotnet build CampusMarketplace.sln` with zero new warnings.
2. `dotnet test CampusMarketplace.sln` passes; add or update tests for any business rule you add or change in a service.
3. Run the API and exercise the change via `src/CampusMarketplace.Api/CampusMarketplace.Api.http` or Swagger.
4. Add/update requests in the `.http` file for any new endpoint.
5. If the public API changed, regenerate `docs/swagger.json` from `/swagger/v1/swagger.json`.

## Don'ts

- Don't inject another area's repository or query another area's DbSet (except Search → Listings).
- Don't add hard FKs to `Listings` from Inventory/Media/Messaging — listings are soft-deleted (query filter).
- Don't edit an applied migration; add a new one.
- Don't commit secrets; the dev signing key is dev-only.
- Don't re-split into microservices — see the rationale in `docs/architecture-notes.md` §2.

## On-demand references

Read the matching file when a task touches its topic. They are plain paths on purpose: `@` imports would load them into every session.

- `.claude/references/architecture.md` — feature areas, ownership, cross-area calls, transactions, known gaps
- `.claude/references/api-contracts.md` — every endpoint, status codes, error shapes, JSON rules
- `.claude/references/vertical-slice-walkthrough.md` — step-by-step: adding a feature end-to-end (uses Listings as the model)
- `.claude/references/data-and-migrations.md` — EF Core config, seeding, soft delete, concurrency, migration workflow
- `.claude/references/onboarding.md` — first-time setup, running, resetting, troubleshooting
- `docs/architecture-notes.md` — the authoritative Milestone 1 design write-up

## Workflow (PIV loop)

`/prime [area]` → `/plan-feature <feature>` (writes `.claude/plans/<slug>.md`) → `/execute <plan>` (implement + validate) → `/commit`. Skills live in `.claude/skills/`.
