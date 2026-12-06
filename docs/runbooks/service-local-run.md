# Service-Local Runbook (Direct `dotnet run`)

- **Issue:** #143 (`M5-F04`)
- **Architecture map:** [`docs/milestone-5-architecture.md`](../milestone-5-architecture.md)

This runbook lets any team member run the split Campusly services **directly from their own projects** with `dotnet run` (without requiring the Aspire AppHost), verify every `/health` endpoint, and run the solution build/test gate.

---

## 1. Prerequisites

- .NET 10 SDK (`dotnet --version` -> `10.0.x`)
- SQL Server (Windows LocalDB `(localdb)\MSSQLLocalDB` or a local SQL Server container via `ConnectionStrings__<service>-db`)
- Docker (for local Keycloak in `deploy/keycloak/`)
- Local EF Core tool restored once:
  ```bash
  dotnet tool restore
  ```

---

## 2. Start Keycloak (Identity Provider)

Start the local Keycloak realm (`campusly`) on `http://localhost:8080`:

```bash
cd deploy/keycloak
KEYCLOAK_ADMIN_PASSWORD=<choose-local-dev-password> docker compose up -d
```

Verify Keycloak discovery is reachable:
```bash
curl -s http://localhost:8080/realms/campusly/.well-known/openid-configuration | head -c 200
```

---

## 3. Run Each Service Independently (`dotnet run`)

Each service has its own `Program.cs`, database, migrations, and port. Start them in separate terminals (or run any single service on its own to prove independence):

| Service | Command | Base URL | Health URL | Swagger URL |
|---|---|---|---|---|
| **Catalog** (Users, Categories, Filters) | `dotnet run --project src/CampusMarketplace.Catalog.Api` | `http://localhost:5101` | `http://localhost:5101/health` | `http://localhost:5101/swagger` |
| **Listings** (Listings, Inventory, Search, Media) | `dotnet run --project src/CampusMarketplace.Listings.Api` | `http://localhost:5102` | `http://localhost:5102/health` | `http://localhost:5102/swagger` |
| **Messaging** (Conversations, Messages) | `dotnet run --project src/CampusMarketplace.Messaging.Api` | `http://localhost:5103` | `http://localhost:5103/health` | `http://localhost:5103/swagger` |
| **Client** (Razor Pages UI) | `dotnet run --project src/CampusMarketplace.Client` | `http://localhost:5100` | `http://localhost:5100/health` | — |

### Overriding SQL Server on macOS / Linux (Docker SQL Server)

If LocalDB is not available, supply per-service connection strings via environment variables (never commit credentials to `appsettings*.json`):

```bash
export ConnectionStrings__catalog-db="Server=localhost,1433;Database=CampusMarketplace_Catalog;User Id=sa;Password=<your-local-sa-password>;TrustServerCertificate=True;"
export ConnectionStrings__listings-db="Server=localhost,1433;Database=CampusMarketplace_Listings;User Id=sa;Password=<your-local-sa-password>;TrustServerCertificate=True;"
export ConnectionStrings__messaging-db="Server=localhost,1433;Database=CampusMarketplace_Messaging;User Id=sa;Password=<your-local-sa-password>;TrustServerCertificate=True;"
```

---

## 4. Verify Health Endpoints

```bash
curl -i http://localhost:5101/health   # Catalog   -> 200 {"service":"catalog","status":"Healthy","database":"Up",...}
curl -i http://localhost:5102/health   # Listings  -> 200 {"service":"listings","status":"Healthy","database":"Up",...}
curl -i http://localhost:5103/health   # Messaging -> 200 {"service":"messaging","status":"Healthy","database":"Up",...}
curl -i http://localhost:5100/health   # Client    -> 200 {"service":"client","status":"Healthy",...}
```

> If a service's database is stopped or unreachable, its `/health` endpoint returns `503 Service Unavailable` with `"status": "Unhealthy", "database": "Down"`.

---

## 5. Per-Service EF Core Migrations

Migrations apply automatically on startup in `Development`. To add a new migration for a specific service:

```bash
# Catalog (catalog-db)
dotnet ef migrations add <Name> --project src/CampusMarketplace.Catalog.Data --startup-project src/CampusMarketplace.Catalog.Api --context CatalogDbContext

# Listings (listings-db)
dotnet ef migrations add <Name> --project src/CampusMarketplace.Listings.Data --startup-project src/CampusMarketplace.Listings.Api --context ListingsDbContext

# Messaging (messaging-db)
dotnet ef migrations add <Name> --project src/CampusMarketplace.Messaging.Data --startup-project src/CampusMarketplace.Messaging.Api --context MessagingDbContext
```

---

## 6. Build & Test Quality Gate

Run from the repository root:

```bash
dotnet build CampusMarketplace.sln
dotnet test CampusMarketplace.sln
```

Expected result:
- `dotnet build CampusMarketplace.sln`: **0 Warnings, 0 Errors**
- `dotnet test CampusMarketplace.sln`: all unit, domain, service, authorization, client routing, and HTTP boundary tests pass across:
  - `tests/CampusMarketplace.Catalog.UnitTests`
  - `tests/CampusMarketplace.Listings.UnitTests`
  - `tests/CampusMarketplace.Messaging.UnitTests`
