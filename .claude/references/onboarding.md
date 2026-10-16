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
| `Authentication:*` (Authority, Audience, RequireHttpsMetadata) | `appsettings.Development.json` | Points at the local Keycloak realm. The app **throws on startup** if Authority/Audience are missing. Outside Dev, supply them as env vars (`Authentication__Authority`). No secret is needed. |
| `Swagger:*` (OAuthClientId, AuthorizationUrl, TokenUrl) | `appsettings.Development.json` | Enables the Swagger **Authorize** button (code + PKCE as `campusly-swagger`). |
| `KEYCLOAK_ADMIN_USERNAME` / `KEYCLOAK_ADMIN_PASSWORD` | `.env` (git-ignored; copy `.env.example`) | Keycloak admin console only. |
| `Media:*` (StorageRoot, MaxFileSizeBytes, MaxImagesPerListing, AllowedContentTypes) | `appsettings.json` | uploads go to `src/CampusMarketplace.Api/App_Data/uploads`. This folder is **not** gitignored yet, so don't commit uploads. |

## A typical demo flow (via `CampusMarketplace.Api.http`)

0. `docker compose up -d keycloak`, register two accounts on the Keycloak sign-in page, and get a token for each with `./scripts/get-dev-token.ps1` (or use Swagger's **Authorize**). Paste them into `@sellerToken` / `@buyerToken`.
1. `POST /api/users` with each token to create the seller's and buyer's profiles.
2. `POST /api/listings` (seller token) with `categoryId` (1–6), `condition` (`New`/`LikeNew`/`Good`/`Fair`/`Poor`), `campus`. Availability is created automatically.
3. `POST /api/media/listings/{listingId}` (multipart) to attach a photo.
4. `GET /api/search?q=calculator&campus=North` to find it.
5. `POST /api/conversations` → `POST /api/conversations/{id}/messages` to talk.
6. `POST /api/inventory/{listingId}/reserve` (buyer token, `holdHours`), then `/sell` (seller token).
7. `GET /api/inventory/{listingId}/history` to see the audit trail.

The tokens and `@listingId` at the top of the `.http` file are placeholders. Tokens expire after 5 minutes.

## Troubleshooting

| Symptom | Fix |
|---|---|
| `Authentication:Authority and Authentication:Audience must be configured` | You're not in Development. Set `ASPNETCORE_ENVIRONMENT=Development` or supply them. |
| Every protected call returns 401 | Keycloak isn't running (`docker compose up -d keycloak`), the token expired (5 min), or it was issued by another realm/host. |
| 403 with no body | The token lacks the endpoint's scope; request it in Swagger's Authorize dialog or `get-dev-token.ps1 -Scopes`. |
| 403 "No marketplace profile exists..." | Call `POST /api/users` once with a `users.write` token. |
| Can't connect to `(localdb)\MSSQLLocalDB` | `sqllocaldb start MSSQLLocalDB`. If it's missing, run `sqllocaldb create MSSQLLocalDB`. |
| Pending model changes / migration errors after pulling | `dotnet build`, then restart the API. If the schema is badly out of sync, run `./scripts/reset-databases.ps1`. |
| Reset script says the DB is in use | Stop the API (and any SSMS/VS SQL connections) first. |
| `dotnet ef` not found | `dotnet tool restore` |
| 500 instead of 4xx | A service threw an exception the controller doesn't catch. Add the catch (see `api-contracts.md`). |

## Repo map

```
CampusMarketplace.sln
src/CampusMarketplace.Api/        the only project
docs/architecture-notes.md        design write-up (Milestone 1)
docs/swagger.json                 exported OpenAPI contract
scripts/reset-databases.ps1       drop DB + uploads
Campus Marketplace Context Diagram.pdf
```
