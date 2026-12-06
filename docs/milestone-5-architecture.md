# Milestone 5 Architecture: Service Boundaries & Migration Map

- **Issue:** #140 (`M5-F01`)
- **Branch:** `feature/milestone-5-aspire-azure`
- **Supersedes:** `docs/architecture-notes.md` §2 (Milestone 1 single-application consolidation)

Milestone 5 evolves Campusly from a single modular ASP.NET Core Web API into **three independently runnable .NET 10 services** (`Catalog`, `Listings`, and `Messaging`), a shared DTO contract library (`CampusMarketplace.Contracts`), and the existing Razor Pages frontend (`CampusMarketplace.Client`). This map defines the agreed project names, database ownership, cross-service HTTP boundaries, Aspire logical names, local ports, Azure placeholders, and migration/rollback steps so parallel work on Aspire (`M5-E01`–`M5-E04`) and Azure Container Apps (`M5-S01`–`M5-S04`) stays aligned.

---

## 1. Deployment & Service Topology Diagram

```mermaid
flowchart TB
    Browser["Student Browser (HTTPS)"]

    subgraph External["Identity Provider"]
        KC["Keycloak (realm: campusly)\nOAuth2 / OIDC / RS256 JWTs"]
    end

    subgraph ACA["Azure Container Apps Environment (aca-env) / Local Aspire AppHost"]
        Client["CampusMarketplace.Client\nResource: client | Local: 5100\nIngress: External"]

        Catalog["CampusMarketplace.Catalog.Api\nResource: catalog | Local: 5101\nUsers, Categories, Filters\nIngress: External (demoed)"]
        Listings["CampusMarketplace.Listings.Api\nResource: listings | Local: 5102\nListings, Inventory, Search, Media\nIngress: External (demoed)"]
        Messaging["CampusMarketplace.Messaging.Api\nResource: messaging | Local: 5103\nConversations, Messages\nIngress: External (demoed)"]

        subgraph SQL["SQL Server Container (Resource: sql)"]
            CatalogDb[("catalog-db\nUsers, Categories,\nFilterOptions, PriceRanges")]
            ListingsDb[("listings-db\nListings, Availabilities,\nAvailabilityHistory, MediaAssets")]
            MessagingDb[("messaging-db\nConversations, Messages")]
        end

        ProfileFiles[("Private Storage\nApp_Data/profile-pictures")]
        ListingFiles[("Media Storage\nApp_Data/uploads")]
    end

    ACR["Azure Container Registry (Basic)\nContainer Images"]

    Browser -->|HTTPS| Client
    Browser -->|OIDC PKCE| KC
    Client -->|HTTP + Bearer JWT| Catalog
    Client -->|HTTP + Bearer JWT| Listings
    Client -->|HTTP + Bearer JWT| Messaging

    Listings -->|"https+http://catalog\n(categories, users/me, filters/validate)"| Catalog
    Messaging -->|"https+http://catalog\n(users/{id})"| Catalog
    Messaging -->|"https+http://listings\n(listings/{id})"| Listings

    Catalog --> CatalogDb
    Catalog --> ProfileFiles
    Listings --> ListingsDb
    Listings --> ListingFiles
    Messaging --> MessagingDb

    ACR -.->|Pull via Managed Identity| ACA
```

---

## 2. Service Capabilities, Projects & Database Ownership

Every existing feature area from Milestones 1–4 has **exactly one** owning service. No service references another service's `Domain`, `Data`, `Api`, `DbContext`, or repositories. Inside each service, dependencies remain strictly one-way: `Api -> Data -> Domain`. Services may reference `CampusMarketplace.Contracts` (DTOs only) and `CampusMarketplace.ServiceDefaults` (added in `M5-E01`).

| Service | Owned Feature Areas | Projects | DbContext & Database | Owned Tables & Storage | Routes |
|---|---|---|---|---|---|
| **Catalog** | Users (incl. profile pictures), Categories, Filters | `CampusMarketplace.Catalog.Domain`<br>`CampusMarketplace.Catalog.Data`<br>`CampusMarketplace.Catalog.Api` | `CatalogDbContext`<br>`catalog-db` | `Users`, `Categories`, `FilterOptions`, `PriceRanges`<br>Storage: `App_Data/profile-pictures` (private) | `/api/users`<br>`/api/categories`<br>`/api/filters`<br>`/health` |
| **Listings** | Listings, Inventory, Search, Media | `CampusMarketplace.Listings.Domain`<br>`CampusMarketplace.Listings.Data`<br>`CampusMarketplace.Listings.Api` | `ListingsDbContext`<br>`listings-db` | `Listings`, `Availabilities`, `AvailabilityHistory`, `MediaAssets`<br>Storage: `App_Data/uploads` (listing photos) | `/api/listings`<br>`/api/inventory`<br>`/api/search`<br>`/api/media`<br>`/health` |
| **Messaging** | Conversations, Messages | `CampusMarketplace.Messaging.Domain`<br>`CampusMarketplace.Messaging.Data`<br>`CampusMarketplace.Messaging.Api` | `MessagingDbContext`<br>`messaging-db` | `Conversations`, `Messages` | `/api/conversations`<br>`/health` |
| **Contracts** | Shared cross-service DTOs only | `CampusMarketplace.Contracts` | None | None (zero EF Core / ASP.NET Core refs) | None |
| **Client** | Razor Pages frontend | `CampusMarketplace.Client` | None | None (HTTP only) | `/`, `/signin`, `/signout`, Razor Pages |

### Why these boundaries

1. **Catalog is a leaf service (zero outgoing service calls).** `Users`, `Categories`, and `Filters` are reference/profile data (`FilterService -> ICategoryService` remains in-process). Placing them together avoids circular dependencies.
2. **Listings keeps its transactional and read-coupled neighbors together.** `ListingService` and `InventoryService` share an EF Core transaction (`IUnitOfWork`) on create/delete; `SearchRepository` reads `Listings` directly; `MediaService` validates listing ownership and stores listing photos. Keeping them in `Listings` avoids distributed transactions and extra network hops.
3. **Messaging is naturally decoupled.** `Conversations` already copied `SellerId` at creation time and only checks that a listing and buyer exist when starting a conversation.
4. **Acyclic call graph:** `Messaging -> Listings -> Catalog` and `Messaging -> Catalog`.

---

## 3. Cross-Service HTTP Boundaries & Shared Contracts

All cross-service calls go over HTTP using typed `HttpClient` implementations behind service interfaces, serialized with DTOs in `CampusMarketplace.Contracts`.

| Caller Service | Target Service | Logical URL | Endpoint Called | Auth Forwarding | Contract DTOs | Error Mapping |
|---|---|---|---|---|---|---|
| `Listings` (`ListingService`) | `Catalog` | `https+http://catalog` | `GET /api/categories/{id}` | None (public) | `CategoryContractDto` | 404 or inactive -> `InvalidOperationException` (400); timeout/5xx -> `DependencyUnavailableException` (503) |
| `Listings` (`ListingService`) | `Catalog` | `https+http://catalog` | `GET /api/users/me` | Forward incoming `Authorization` Bearer header | `UserContractDto` | 404 -> `NotFoundException` (404); 401 -> `UnauthorizedAccessException` (401); 403 -> `ForbiddenException` (403); timeout/5xx -> `DependencyUnavailableException` (503) |
| `Listings` (`SearchService`) | `Catalog` | `https+http://catalog` | `POST /api/filters/validate` | None (public) | `FilterValidationRequestDto`, `FilterValidationResultDto` | Invalid -> `FilterValidationFailedException` (400); timeout/5xx -> `DependencyUnavailableException` (503) |
| `Messaging` (`ConversationService`) | `Listings` | `https+http://listings` | `GET /api/listings/{id}` | None (public) | `ListingContractDto` | 404 -> `NotFoundException` (404); timeout/5xx -> `DependencyUnavailableException` (503) |
| `Messaging` (`ConversationService`) | `Catalog` | `https+http://catalog` | `GET /api/users/{id}` | Forward incoming `Authorization` Bearer header | `UserContractDto` | 404 -> `NotFoundException` (404); 401 -> `UnauthorizedAccessException` (401); 403 -> `ForbiddenException` (403); timeout/5xx -> `DependencyUnavailableException` (503) |

### Security across service boundaries
- Every service validates RS256 Keycloak JWTs independently (`Authentication:Authority`, `Authentication:Audience`, 30-second clock skew, `MapInboundClaims = false`, fallback policy requiring an authenticated user).
- Protected cross-service calls (`GET /api/users/me`, `GET /api/users/{id}`) forward the caller's existing Bearer token via a `ForwardBearerTokenHandler` rather than introducing a shared admin key or trusting user IDs from headers/bodies.
- Failure messages on 503 (`DependencyUnavailableException`) return a fixed safe error envelope (`{ "error": "..." }`) and never leak internal URLs, connection strings, or stack traces.

---

## 4. Agreed Aspire Resource Names, Local Ports & Configuration Keys

| Logical Aspire Name | Project / Resource | Local HTTP Port | Connection String / Service Config Key | Health Endpoint |
|---|---|---|---|---|
| `sql` | SQL Server container (with persistent volume) | 1433 (container) | — | Container health |
| `catalog-db` | Database on `sql` | — | `ConnectionStrings:catalog-db` | Via `catalog /health` |
| `listings-db` | Database on `sql` | — | `ConnectionStrings:listings-db` | Via `listings /health` |
| `messaging-db` | Database on `sql` | — | `ConnectionStrings:messaging-db` | Via `messaging /health` |
| `keycloak` | Keycloak container (`deploy/keycloak/realm-export.json`) | 8080 | `Authentication:Authority` | `/realms/campusly/.well-known/openid-configuration` |
| `catalog` | `src/CampusMarketplace.Catalog.Api` | `http://localhost:5101` | `Services:Catalog` (`https+http://catalog`) | `GET /health` |
| `listings` | `src/CampusMarketplace.Listings.Api` | `http://localhost:5102` | `Services:Listings` (`https+http://listings`) | `GET /health` |
| `messaging` | `src/CampusMarketplace.Messaging.Api` | `http://localhost:5103` | `Services:Messaging` (`https+http://messaging`) | `GET /health` |
| `client` | `src/CampusMarketplace.Client` | `http://localhost:5100` | `Api:CatalogBaseUrl`, `Api:ListingsBaseUrl`, `Api:MessagingBaseUrl` | `GET /health` |

> **Connection string fallback:** Each API reads `ConnectionStrings:<service>-db` first (injected by Aspire `WithReference`), falling back to `ConnectionStrings:CampusMarketplaceDatabase` for local standalone `dotnet run`.

---

## 5. Azure Deployment Placeholders (for `M5-S01`–`M5-S04`)

No secrets, subscription IDs, or production connection strings are committed to the repository.

| Setting | Agreed Value / Placeholder |
|---|---|
| Resource group | `rg-campusly-m5` (single disposable group) |
| Region | `canadacentral` |
| Aspire Container Apps environment | `aca-env` (`AddAzureContainerAppEnvironment("aca-env")`) |
| Container registry | Basic tier Azure Container Registry (provisioned by `aspire deploy`) |
| External ingress | `client` (required), plus demoed APIs (`catalog`, `listings`, `messaging`) for health/smoke checks |
| Secrets / runtime parameters | Supplied at deploy time via Aspire parameters / Container App secrets (Keycloak authority/audience, SQL credentials) |
| Teardown | `aspire destroy` or `az group delete --name rg-campusly-m5 --yes --no-wait` |

---

## 6. Migration & Rollback Plan

### Migration steps (`M5-F02` -> `M5-F04`)
1. Create `CampusMarketplace.Contracts` and the nine layered projects (`Catalog`, `Listings`, `Messaging` × `Domain`, `Data`, `Api`) and add them to `CampusMarketplace.sln`.
2. Move each feature slice's entities, enums, exceptions, domain rules, EF configurations, repositories, file storage, controllers, services, and contracts into its owning service.
3. Give each service its own `DbContext` (`CatalogDbContext`, `ListingsDbContext`, `MessagingDbContext`) and a clean `InitialCreate` migration targeting its own database (`catalog-db`, `listings-db`, `messaging-db`).
4. Replace cross-service direct `IService` calls with HTTP clients (`CatalogServiceClient`, `ListingsServiceClient`) using `CampusMarketplace.Contracts` DTOs.
5. Update `CampusMarketplace.Client` to route `/api/users`, `/api/categories`, `/api/filters` to `Catalog`; `/api/listings`, `/api/inventory`, `/api/search`, `/api/media` to `Listings`; and `/api/conversations` to `Messaging`.
6. Remove the legacy single-project `CampusMarketplace.{Domain,Data,Api}` projects from `CampusMarketplace.sln` and `src/` so no competing routes or duplicate code paths remain.
7. Re-home unit and integration tests per service (`Catalog`, `Listings`, `Messaging`, plus `Client` and shared contract/boundary tests).

### Rollback strategy
- All Milestone 5 changes live on `feature/milestone-5-aspire-azure` (branched from the completed Milestone 4 state).
- The previous single-application state remains intact on `main` and `feature/milestone-4-security`.
- If a service extraction step introduces a regression, individual commits per issue (`M5-F01`–`M5-F04`) can be reverted cleanly without losing Milestone 4 work, and local databases can be dropped and recreated from each service's `InitialCreate` migration.
