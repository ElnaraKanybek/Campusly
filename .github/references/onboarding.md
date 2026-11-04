# Onboarding Reference

Read this when setting up the project, when the app won't start, or when explaining how to run things.

## Prerequisites

- .NET 10 SDK
- SQL Server LocalDB (comes with Visual Studio's "Data storage and processing" workload, or install SqlLocalDB separately). Check with `sqllocaldb info`.
- Visual Studio 2022+ or VS Code with C# Dev Kit (the `.http` file runs in both)

## First run

```powershell
git clone <repo>; cd Campusly
dotnet tool restore
dotnet run --project src/CampusMarketplace.Api --launch-profile http
```

Then open `http://localhost:5000/swagger`. The `https` profile also listens on `https://localhost:7000`. On first start in Development the app creates the `CampusMarketplace` database, applies migrations, and seeds the reference data.

Check `GET /health`. It should return `{ "status": "Healthy", "database": "Up" }`.

## Running tests

```powershell
dotnet test CampusMarketplace.sln
```

- `CampusMarketplace.UnitTests` need nothing external.
- `CampusMarketplace.IntegrationTests` boot the API with `WebApplicationFactory` (`Infrastructure/CampusApiFactory.cs`) against a throwaway `CampusMarketplace_IntegrationTests` database, dropped on start and reset with Respawn before each test (seed rows are kept).
- Tokens come from `Infrastructure/TestTokenIssuer.cs`, which signs RS256 tokens with a key generated per run. Tests never call Keycloak. Use `factory.CreateClient(TestTokenIssuer.Valid(userId, "listings.write"))` or `factory.CreateAnonymousClient()`.

**macOS / Linux (no LocalDB):** run SQL Server in Docker and point the tests at it with `CAMPUSLY_TEST_SQL` (a connection string without a database name). Pick your own local password; it's never committed.

```bash
docker run -d --name campusly-sql -e ACCEPT_EULA=Y -e MSSQL_SA_PASSWORD='<local-password>' -p 1433:1433 mcr.microsoft.com/mssql/server:2022-latest
export CAMPUSLY_TEST_SQL="Server=localhost,1433;User Id=sa;Password=<local-password>;TrustServerCertificate=True"
dotnet test CampusMarketplace.sln
```

## Configuration

| Key | File | Notes |
|---|---|---|
| `ConnectionStrings:CampusMarketplaceDatabase` | `appsettings.json` | LocalDB by default |
| `Jwt:*` (Issuer, Audience, SigningKey, AccessTokenMinutes, RefreshTokenDays) | `appsettings.Development.json` | The app **throws on startup** if `SigningKey` is missing. Outside Dev, use user-secrets or env vars (`Jwt__SigningKey`). |
| `Media:*` (StorageRoot, MaxFileSizeBytes, MaxImagesPerListing, AllowedContentTypes) | `appsettings.json` | uploads go to `src/CampusMarketplace.Api/App_Data/uploads`. This folder is **not** gitignored yet, so don't commit uploads. |

## A typical demo flow (via `CampusMarketplace.Api.http`)

Paste seller, buyer and admin tokens from `./scripts/get-dev-token.ps1` into the variables at the top of the file. The caller is always the token's `sub`.

1. `POST /api/users` once with each token to create the seller's and buyer's profiles.
2. `POST /api/listings` (seller token) with `categoryId` (1–6), `condition` (`New`/`LikeNew`/`Good`/`Fair`/`Poor`), `campus`. Availability is created automatically.
3. `POST /api/media/listings/{listingId}` (multipart) to attach a photo.
4. `GET /api/search?q=calculator&campus=North` to find it.
5. `POST /api/conversations` → `POST /api/conversations/{id}/messages` to talk.
6. `POST /api/inventory/{listingId}/reserve` (buyer token, `holdHours`), then `/sell` (seller token).
7. `GET /api/inventory/{listingId}/history` to see the audit trail.

The ids and tokens at the top of the `.http` file are placeholders. Replace them, or chain with `# @name` responses.

## Troubleshooting

| Symptom | Fix |
|---|---|
| `Jwt:SigningKey is not configured` | You're not in Development. Set `ASPNETCORE_ENVIRONMENT=Development` or supply the key. |
| Can't connect to `(localdb)\MSSQLLocalDB` | `sqllocaldb start MSSQLLocalDB`. If it's missing, run `sqllocaldb create MSSQLLocalDB`. |
| Pending model changes / migration errors after pulling | `dotnet build`, then restart the API. If the schema is badly out of sync, run `./scripts/reset-databases.ps1`. |
| Reset script says the DB is in use | Stop the API (and any SSMS/VS SQL connections) first. |
| `dotnet ef` not found | `dotnet tool restore` |
| 500 instead of 4xx | A service threw an exception the controller doesn't catch. Add the catch (see `api-contracts.md`). |

## Repo map

```
CampusMarketplace.sln
src/CampusMarketplace.Domain/     domain entities and pure rules
src/CampusMarketplace.Data/       EF Core context, configurations, migrations, repositories
src/CampusMarketplace.Api/        controllers, contracts, application services
docs/architecture-notes.md        design write-up (Milestone 1)
docs/swagger.json                 exported OpenAPI contract
scripts/reset-databases.ps1       drop DB + uploads
Campus Marketplace Context Diagram.pdf
```
