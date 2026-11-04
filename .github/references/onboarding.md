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

## Configuration

| Key | File | Notes |
|---|---|---|
| `ConnectionStrings:CampusMarketplaceDatabase` | `appsettings.json` | LocalDB by default |
| `Authentication:*` (Authority, Audience, RequireHttpsMetadata) | `appsettings*.json` | The app **throws on startup** if Authority or Audience is empty. Development points at the local Keycloak (`deploy/keycloak/docker-compose.yml`); elsewhere set `Authentication__Authority`. |
| `Media:*` (StorageRoot, MaxFileSizeBytes, MaxImagesPerListing, AllowedContentTypes) | `appsettings.json` | uploads go to `src/CampusMarketplace.Api/App_Data/uploads`. This folder is **not** gitignored yet, so don't commit uploads. |

## A typical demo flow (via `CampusMarketplace.Api.http`)

1. Start Keycloak, get tokens with `./scripts/get-dev-token.ps1`, then `POST /api/users` as the seller and as the buyer.
2. `POST /api/listings` with `sellerId`, `categoryId` (1–6), `condition` (`New`/`LikeNew`/`Good`/`Fair`/`Poor`), `campus`. Availability is created automatically.
3. `POST /api/media/listings/{listingId}` (multipart) to attach a photo.
4. `GET /api/search?q=calculator&campus=North` to find it.
5. `POST /api/conversations` → `POST /api/conversations/{id}/messages` to talk.
6. `POST /api/inventory/{listingId}/reserve` (`buyerId`, `holdHours`), then `/sell` (`actingUserId` = seller).
7. `GET /api/inventory/{listingId}/history` to see the audit trail.

The ids at the top of the `.http` file are placeholders. Replace them, or chain with `# @name` responses.

## Troubleshooting

| Symptom | Fix |
|---|---|
| `Authentication:Authority and Authentication:Audience must be configured` | You're not in Development. Set `ASPNETCORE_ENVIRONMENT=Development` or supply `Authentication__Authority`. |
| Every request returns 401 | No or expired token (they last 5 minutes), or Keycloak isn't running on `localhost:8080`. |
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
