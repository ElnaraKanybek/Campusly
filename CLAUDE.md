# Campusly — Campus Marketplace API

Students buy and sell used items on campus (textbooks, calculators, dorm furniture). Milestone 1 is the back end only: one ASP.NET Core Web API, one SQL Server database, no UI. Everything is exercised over HTTP via Swagger and `.http` files.

## Stack

- .NET 10, ASP.NET Core Web API (controllers, not minimal APIs — except `/health`)
- EF Core 10 + SQL Server LocalDB (`(localdb)\MSSQLLocalDB`, database `CampusMarketplace`)
- `dotnet-ef` 10.0.12 as a local tool (`.config/dotnet-tools.json`)
- Swashbuckle for Swagger (`/swagger`, with an OAuth2 code + PKCE **Authorize** button)
- Auth: the API is an OAuth2 **resource server**. Keycloak (`docker-compose.yml`, realm `deploy/keycloak/campusly-realm.json`) issues tokens; the API validates them with `AddJwtBearer` and enforces scope policies. Full write-up: `docs/authentication.md`
- Solution `CampusMarketplace.sln`, layered projects under `src/`: `CampusMarketplace.Domain` → `CampusMarketplace.Data` → `CampusMarketplace.Api` (see Architecture)

## Commands

```powershell
dotnet tool restore                                   # once, for dotnet-ef
docker compose up -d keycloak                         # identity provider on :8080 (needs .env, see .env.example)
./scripts/get-dev-token.ps1 [-Scopes "catalog.admin"] # browser sign-in, prints an access token
dotnet build CampusMarketplace.sln
dotnet test CampusMarketplace.sln                     # unit tests + integration tests (integration needs LocalDB)
dotnet run --project src/CampusMarketplace.Api        # http://localhost:5000/swagger
dotnet ef migrations add <Name> --project src/CampusMarketplace.Data --startup-project src/CampusMarketplace.Api
./scripts/reset-databases.ps1                         # drop DB + uploads; recreated on next start
```

Migrations apply automatically on startup in Development. `Authentication:Authority` and `Authentication:Audience` must be set (they are in `appsettings.Development.json`) or the app refuses to start.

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
  `InvalidOperationException`→400, `NotFoundException`→404, `ConflictException`→409, `ForbiddenException`→403, `UnauthorizedAccessException`→401, `FilterValidationFailedException`→400 with `errors`.
- Error body is always `new { error = exception.Message }`.
- Create → `CreatedAtAction` (201); update → 200; delete → 204; service returning `null`/`false` → 404.
- **Every action is explicitly `[AllowAnonymous]` or `[Authorize(Policy = Scopes.X)]`** (`Authorization/Scopes.cs`). Queries need a `.read` scope, mutations a `.write`/`.admin` scope; marketplace browsing is public. A fallback policy requires authentication for anything unmarked. New scope → add it to `Scopes.cs`, the realm export, and the table in `docs/authentication.md`.

**Application services** (`Api/Services/`)
- `public sealed class XService(...) : IXService`, primary constructors.
- Orchestrate: load via repositories, call Domain rules, persist, call other areas' service interfaces. Rule logic itself lives in Domain.

**Domain rules** (`Domain/Services/<Area>Rules.cs`)
- `public static` methods over primitives/entities; no I/O, no `DateTime.UtcNow` inside (take `DateTime now`).
- Throw `InvalidOperationException` (or a Domain exception) with a user-facing message for rule violations.
- Accept request DTOs, return **models** (never DTOs). Return `null` for "not found" on get/update, `bool` on delete.
- Multi-area writes go through `IUnitOfWork.InTransaction(...)`.
- **The caller's identity comes only from the token**: `IUserService.RequireCurrent()` (profile for the token's `sub`, via `ICurrentUser`). Never accept `sellerId`/`buyerId`/`actingUserId`/`userId`-style fields for the acting user in requests. Ownership checks (seller, participant, self) are Domain rules that throw `ForbiddenException`.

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
- `tests/CampusMarketplace.IntegrationTests/`: `WebApplicationFactory` against a throwaway LocalDB database `CampusMarketplace_IntegrationTests` (dropped and recreated each run). Use for HTTP-level behaviour. Authenticate with real RS256 tokens from `TestTokens` (the factory trusts its test key/issuer; the production JWT handler still validates them). Every new protected endpoint needs a 401 (no token) and 403 (wrong scope) check.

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
- Don't commit secrets: the API needs none for auth (public JWKS); clients are public PKCE clients (no client secrets); Keycloak admin credentials live in the git-ignored `.env`.
- Don't hand-roll token parsing/validation or add password, login, or token-issuing endpoints — the identity provider owns those.
- Don't re-split into microservices — see the rationale in `docs/architecture-notes.md` §2.

## On-demand references

Read the matching file when a task touches its topic. They are plain paths on purpose: `@` imports would load them into every session.

- `.claude/references/architecture.md` — feature areas, ownership, cross-area calls, transactions, known gaps
- `.claude/references/api-contracts.md` — every endpoint, status codes, error shapes, JSON rules
- `.claude/references/vertical-slice-walkthrough.md` — step-by-step: adding a feature end-to-end (uses Listings as the model)
- `.claude/references/data-and-migrations.md` — EF Core config, seeding, soft delete, concurrency, migration workflow
- `.claude/references/onboarding.md` — first-time setup, running, resetting, troubleshooting
- `docs/architecture-notes.md` — the authoritative Milestone 1 design write-up
- `docs/authentication.md` — sign-in flow, token validation, scopes, endpoint → policy map, auth test results

## Workflow (PIV loop)

`/prime [area]` → `/plan-feature <feature>` (writes `.claude/plans/<slug>.md`) → `/execute <plan>` (implement + validate) → `/commit`. Skills live in `.claude/skills/`.
