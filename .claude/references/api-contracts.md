# API Contracts Reference

Read this when adding or changing an endpoint, a DTO, or error handling. The machine-readable contract is `docs/swagger.json`; live Swagger UI is at `http://localhost:5000/swagger` in Development.

## Global rules

- Base path `api/[controller]`, so the route segment is the controller name (`ListingsController` → `/api/listings`; ASP.NET routing is case-insensitive).
- JSON: camelCase properties; enums serialised as **strings** (`JsonStringEnumConverter` in `Program.cs`).
- Timestamps are UTC and always carry a `Z` suffix (`UtcDateTimeConverter`).
- IDs: `Guid` for users, listings, conversations, messages, media; `int` for categories. Route constraints are typed (`{id:guid}`, `{id:int}`).
- Request and response bodies are `sealed record` DTOs from `Contracts/`. Models are never serialised directly.

## Status codes and error shape

| Situation | Thrown by service | Controller returns | Body |
|---|---|---|---|
| Created | — | `201` via `CreatedAtAction(nameof(Get), new { id }, dto)` | DTO |
| Read / update OK | — | `200` | DTO |
| Delete OK | — | `204` | none |
| Not found | service returns `null` / `false`, or `NotFoundException` | `404` | none, or `{ error }` |
| Validation / business rule | `InvalidOperationException` | `400` | `{ "error": "..." }` |
| Bad filters (search) | `FilterValidationFailedException` | `400` | `{ "error": "...", "errors": ["..."] }` |
| Missing / invalid access token | JWT bearer handler (before the controller) | `401` | none, `WWW-Authenticate: Bearer` |
| Token lacks the policy's scope | authorization middleware | `403` | none |
| Not participant / not owner / no profile yet | `ForbiddenException` | `403` | `{ "error": "..." }` |
| State conflict / duplicate / concurrency | `ConflictException` | `409` | `{ "error": "..." }` |
| DB unreachable | — | `503` from `/health` | health body |

Each action catches **only** the exceptions its service can throw. There's no global exception middleware, so an uncaught exception becomes a 500. If you add a new throw to a service, update every controller action that calls it.

## Endpoints

```
GET    /health

GET    /api/categories[?includeInactive=true]      POST /api/categories
GET|PUT|DELETE /api/categories/{id:int}            (DELETE = soft delete)

GET    /api/users                                  POST /api/users
GET|PUT|DELETE /api/users/{id}                     GET  /api/users/{id}/summary

GET    /api/listings[?sellerId&categoryId&campus]  POST /api/listings
GET|PUT|DELETE /api/listings/{id}                  (DELETE = soft delete + drops availability)

POST   /api/inventory                              (test hook; normally created by Listings)
POST   /api/inventory/batch                        (≤100 listing ids)
GET|DELETE /api/inventory/{listingId}
POST   /api/inventory/{listingId}/reserve | release | sell
GET    /api/inventory/{listingId}/history

GET    /api/filters/options | conditions | campuses | price-ranges
POST   /api/filters/validate

GET    /api/search?q&minPrice&maxPrice&condition&categoryId&campus&sort&page&pageSize
       sort: newest (default) | price_asc | price_desc
       → PagedResultDto<SearchResultItemDto> { items, page, pageSize, totalCount, totalPages }

GET|POST /api/media/listings/{listingId}           (POST is multipart upload)
PUT    /api/media/listings/{listingId}/order
GET|DELETE /api/media/{id}                         GET /api/media/{id}/content  (raw bytes)

GET|POST /api/conversations                        GET /api/conversations/{id}
GET|POST /api/conversations/{id}/messages          POST /api/conversations/{id}/read
```

For the exact request/response fields, read the matching `Contracts/<Area>Request.cs` file or `docs/swagger.json`.

## DTO conventions

- One file per area: `Contracts/ListingRequest.cs` holds `ListingItemDto`, `CreateListingRequest`, `UpdateListingRequest`.
- Naming: `Create<X>Request`, `Update<X>Request`, `<X>ItemDto` (full), `<X>SummaryDto` (trimmed), `<X>OptionItemDto` (dropdown shape).
- Positional records: `public sealed record CreateListingRequest(string Title, ...);`
- Update requests leave out immutable fields (e.g. `UpdateListingRequest` has no `SellerId`).
- Response mapping goes in `Controllers/DtoMappings.cs` as `ToDto()` / `ToSummaryDto()` / `To<Purpose>Dto()` extension methods. Computed fields like `MediaAssetItemDto.Url` and the search snippet (150 chars) are built there.

## Authentication and the acting user

See `docs/authentication.md` for the full endpoint → scope table.

- Every action is `[AllowAnonymous]` or `[Authorize(Policy = Scopes.X)]`.
- The acting user is **never** a request field. Services call `IUserService.RequireCurrent()`, which resolves the profile linked to the token's `sub`. It throws `ForbiddenException` (403) if the caller hasn't created a profile with `POST /api/users`.
- Ownership mismatches (not the seller, not a participant, not yourself) → `ForbiddenException` (403).
- Filters that pick *whose* data to list (e.g. `GET /api/listings?sellerId=`) are fine; they aren't the acting user.

## When you change the contract

1. Update the DTO record and its `ToDto` mapping.
2. Update the controller's catch blocks to match what the service throws.
3. Add or adjust requests in `src/CampusMarketplace.Api/CampusMarketplace.Api.http`.
4. Regenerate `docs/swagger.json`: run the API and save `http://localhost:5000/swagger/v1/swagger.json`.
