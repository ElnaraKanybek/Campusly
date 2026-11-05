# Campusly — Campus Marketplace API

Students buy and sell used items on campus (textbooks, calculators, dorm furniture). Milestone 1 is the back end only: one ASP.NET Core Web API, one SQL Server database, no UI. Everything is exercised over HTTP via Swagger and `.http` files.

## Stack

- .NET 10, ASP.NET Core Web API (controllers, not minimal APIs — except `/health`)
- EF Core 10 + SQL Server LocalDB (`(localdb)\MSSQLLocalDB`, database `CampusMarketplace`)
- `dotnet-ef` 10.0.12 as a local tool (`.config/dotnet-tools.json`)
- Swashbuckle for Swagger (`/swagger`); the API is an OAuth2 resource server validating Keycloak-issued JWTs (`Api/Authorization/`)
- Solution `CampusMarketplace.sln`, layered projects under `src/`: `CampusMarketplace.Domain` → `CampusMarketplace.Data` → `CampusMarketplace.Api` (see Architecture)

## Commands

```powershell
dotnet tool restore                                   # once, for dotnet-ef
dotnet build CampusMarketplace.sln
dotnet test CampusMarketplace.sln                     # unit tests + integration tests (integration needs LocalDB)
dotnet run --project src/CampusMarketplace.Api        # http://localhost:5000/swagger
dotnet ef migrations add <Name> --project src/CampusMarketplace.Data --startup-project src/CampusMarketplace.Api
./scripts/reset-databases.ps1                         # drop DB + uploads; recreated on next start
```

Migrations apply automatically on startup in Development. `Authentication:Authority` and `Authentication:Audience` must be set (Development points at the local Keycloak in `deploy/keycloak/`) or the app refuses to start. Get a token with `./scripts/get-dev-token.ps1`.

## Architecture (one-paragraph version)

Three projects, dependencies strictly one-way **Api → Data → Domain**:

- `CampusMarketplace.Domain` — `Entities/`, `Enums/`, `Exceptions/`, `Services/` (pure static rule classes such as `ListingRules`, `AvailabilityRules`). **Zero package or project references**: no EF Core, no ASP.NET Core.
- `CampusMarketplace.Data` — `Context/` (DbContext), `Configurations/` (`IEntityTypeConfiguration<T>` per entity), `Repositories/` (interfaces + EF implementations, `IUnitOfWork`, `IFileStorage`), `Migrations/`. References Domain only; never ASP.NET Core.
- `CampusMarketplace.Api` — `Controllers/`, `Contracts/` (DTOs), `Services/` (application services), `Program.cs`, appsettings.

Within that, code is organised by **feature area**: Controller → Service interface → Repository → `CampusMarketplaceDbContext`. Areas: Users, Categories, Listings, Inventory, Filters, Search, Media, Messaging (Conversations). Each area owns its controller, service, repositories, and tables. **Another area may only call it through its service interface — never its repository or DbSet.** The single sanctioned exception: `SearchRepository` reads `Listings` directly (read-only).

## Conventions — follow these exactly

**Controllers** (`Controllers/`)
- `[ApiController]` + `[Route("api/[controller]")]`, primary-constructor injection of the service interface only.
- Map models → DTOs with `ToDto()` extensions in `Controllers/DtoMappings.cs`. Never return models.
- Translate exceptions with explicit `try/catch` per action (no global filter/middleware):
  `InvalidOperationException`→400, `NotFoundException`→404, `ConflictException`→409, `ForbiddenException`→403, `UnauthorizedAccessException`→401, `LockedException`→423, `FilterValidationFailedException`→400 with `errors`.
- Error body is always `new { error = exception.Message }`.
- Create → `CreatedAtAction` (201); update → 200; delete → 204; service returning `null`/`false` → 404.

**Authorization** (`Api/Authorization/`)
- A fallback policy requires an authenticated caller; mark public actions `[AllowAnonymous]` and protected ones `[Authorize(Policy = Scopes.X)]` (policy name = scope name).
- The caller is only the token `sub`, read through `ICurrentUser` in services. Never take a user id from the body, query or a header.

**Application services** (`Api/Services/`)
- `public sealed class XService(...) : IXService`, primary constructors.
- Orchestrate: load via repositories, call Domain rules, persist, call other areas' service interfaces. Rule logic itself lives in Domain.

**Domain rules** (`Domain/Services/<Area>Rules.cs`)
- `public static` methods over primitives/entities; no I/O, no `DateTime.UtcNow` inside (take `DateTime now`).
- Throw `InvalidOperationException` (or a Domain exception) with a user-facing message for rule violations.
- Accept request DTOs, return **models** (never DTOs). Return `null` for "not found" on get/update, `bool` on delete.
- Multi-area writes go through `IUnitOfWork.InTransaction(...)`.

**Repositories** (`Data/Repositories/`)
- Data access only, no rules. Each method calls `SaveChangesAsync` itself. Use `AsNoTracking()` for list reads.
- `IFileStorage` is the only place that touches the file system.

**Entities / DTOs**
- Entities in `Domain/Entities/` with data annotations; Fluent config, indexes, and seed data in `Data/Configurations/<Entity>Configuration.cs`.
- DTOs in `Api/Contracts/<Area>Request.cs` as `sealed record`s — both request and response records live in the same file.

**General C#**
- Block-scoped `namespace X { }` (not file-scoped), matching the existing code.
- Nullable enabled, implicit usings, braces on every `if`, `is null` / `is not null`.
- All times `DateTime.UtcNow`. Money is `decimal` with `HasPrecision(10, 2)`. Enums persist as strings (`HasConversion<string>()`).
- Comments are rare and explain *why*, not what.

## Testing norms

- `tests/CampusMarketplace.UnitTests/` (xUnit + NSubstitute): application services under `Services/` (substitute repositories and other areas' service interfaces, one `<Name>ServiceTests.cs` per service) and Domain rules under `Domain/` (`<Area>RulesTests.cs`). Named `Method_Scenario_Outcome`.
- `tests/CampusMarketplace.IntegrationTests/`: `WebApplicationFactory` against a throwaway LocalDB database `CampusMarketplace_IntegrationTests` (dropped and recreated each run). Use for HTTP-level behaviour.

Before calling work done:
1. `dotnet build CampusMarketplace.sln` with zero new warnings.
2. `dotnet test CampusMarketplace.sln` passes; add or update tests for any business rule you add or change.
3. Run the API and exercise the change via `src/CampusMarketplace.Api/CampusMarketplace.Api.http` or Swagger.
4. Add/update requests in the `.http` file for any new endpoint.
5. If the public API changed, regenerate `docs/swagger.json` from `/swagger/v1/swagger.json`.

## Don'ts

- Don't inject another area's repository or query another area's DbSet (except Search → Listings).
- Don't add hard FKs to `Listings` from Inventory/Media/Messaging — listings are soft-deleted (query filter).
- Don't edit an applied migration; add a new one.
- Don't commit secrets; the API holds none (Keycloak signs tokens) and the dev realm export is dev-only.
- Don't re-split into microservices — see the rationale in `docs/architecture-notes.md` §2.

## On-demand references

Read the matching file when a task touches its topic.

- `.github/references/architecture.md` — feature areas, ownership, cross-area calls, transactions, known gaps
- `.github/references/api-contracts.md` — every endpoint, status codes, error shapes, JSON rules
- `.github/references/vertical-slice-walkthrough.md` — step-by-step: adding a feature end-to-end (uses Listings as the model)
- `.github/references/data-and-migrations.md` — EF Core config, seeding, soft delete, concurrency, migration workflow
- `.github/references/onboarding.md` — first-time setup, running, resetting, troubleshooting
- `docs/architecture-notes.md` — the authoritative Milestone 1 design write-up

## Workflow (R-PIV with Copilot agent mode)

Research → Plan → Implement → Validate. Never implement without an approved plan.

1. `researcher` agent (skill `prime`): read the GitHub issue and the code, restate the problem. No edits.
2. `planner` agent (skill `plan-feature`): write `docs/plans/<slug>.md`. No source edits.
3. `implementer` agent (skill `execute`): build from the approved plan, checking in after each task.
4. `reviewer` agent (skill `validate`): build, test, review the diff, record each finding as Fixed or Deferred.

**Milestone 3 layer agents.** In step 3 use the agent that owns the layer you are changing: `domain-dev` (Domain), `data-persistence` (Data), `api-service` (Api), `frontend-dev` (Client), `testing` (tests, skill `test-layers`). In step 4 add the `code-review` agent (skill `review-layers`): layer boundaries, a scope policy on every endpoint, user id from token claims only, and 401/403 test coverage. `api-layer` and `data-layer` are superseded.
5. Commit with the `commit` skill, using the college Git account, on branch `Milestone2`. Never push straight to the integration branch.
