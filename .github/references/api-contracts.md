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
| Bad credentials / token | `UnauthorizedAccessException` | `401` | `{ "error": "..." }` |
| Not participant / not owner | `ForbiddenException` | `403` | `{ "error": "..." }` |
| State conflict / duplicate / concurrency | `ConflictException` | `409` | `{ "error": "..." }` |
| Account locked | `LockedException` | `423` | `{ "error": "..." }` |
| DB unreachable | — | `503` from `/health` | health body |

Each action catches **only** the exceptions its service can throw. There's no global exception middleware, so an uncaught exception becomes a 500. If you add a new throw to a service, update every controller action that calls it.

## Endpoints

Agreed in #70. **Policy** is the scope the token must carry (enforced by #6/#7); `public` means `[AllowAnonymous]`. Every protected endpoint can also return `401` (no/invalid token or no `sub`) and `403` (token lacks the scope). The error codes listed are the ones the service adds on top of that.

| Verb | Path | Request | Policy | Success | Errors |
|---|---|---|---|---|---|
| GET | `/health` | — | public | 200 | 503 |
| **Users** | | | | | |
| GET | `/api/users[?email]` | — | `users.read` | 200 `UserItemDto[]` | — |
| GET | `/api/users/{id:guid}` | — | `users.read` | 200 `UserItemDto` | 404 |
| GET | `/api/users/{id:guid}/summary` | — | public | 200 `UserSummaryDto` | 404 |
| POST | `/api/users` | `CreateUserRequest` (profile for the caller: id = `sub`, email from token) | `users.write` | 201 `UserItemDto` | 400, 401 (token has no `email` claim), 409 (caller already has a profile, even a deleted one, or the email is taken) |
| PUT | `/api/users/{id:guid}` | `UpdateUserRequest` | `users.write` | 200 `UserItemDto` | 400, 403 (not the caller's profile), 404 |
| PUT | `/api/users/me/picture` | multipart, one `file` part (JPEG/PNG/WebP, ≤ 2 MiB) | `users.write` | 200 `UserItemDto` (`hasProfilePicture: true`) | 400 (type, size, signature, malformed), 404 (no profile), 503 (storage down; generic message) |
| GET | `/api/users/me/picture` | — | `users.read` | 200 image bytes, `Cache-Control: private, no-store` | 404 (no picture), 503 |
| DELETE | `/api/users/me/picture` | — | `users.write` | 204 | 404 |
| DELETE | `/api/users/{id:guid}` | — | `users.write` | 204 | 404 |
| **Categories** | | | | | |
| GET | `/api/categories[?includeInactive]` | — | public | 200 `CategoryItemDto[]` | — |
| GET | `/api/categories/{id:int}` | — | public | 200 `CategoryItemDto` | 404 |
| POST | `/api/categories` | `CreateCategoryRequest` | `catalog.admin` | 201 `CategoryItemDto` | 400, 409 |
| PUT | `/api/categories/{id:int}` | `UpdateCategoryRequest` | `catalog.admin` | 200 `CategoryItemDto` | 400, 404, 409 |
| DELETE | `/api/categories/{id:int}` | — (soft delete) | `catalog.admin` | 204 | 404 |
| **Listings** | | | | | |
| GET | `/api/listings[?sellerId&categoryId&campus]` | — | public | 200 `ListingItemDto[]` | — |
| GET | `/api/listings/{id:guid}` | — | public | 200 `ListingItemDto` | 404 |
| POST | `/api/listings` | `CreateListingRequest` (seller = caller) | `listings.write` | 201 `ListingItemDto` | 400, 404 (caller has no profile) |
| PUT | `/api/listings/{id:guid}` | `UpdateListingRequest` (seller only) | `listings.write` | 200 `ListingItemDto` | 400, 403 (not the seller), 404, 409 (sold) |
| DELETE | `/api/listings/{id:guid}` | — (seller only; soft delete + drops availability) | `listings.write` | 204 | 403 (not the seller), 404 |
| **Inventory** | | | | | |
| GET | `/api/inventory/{listingId:guid}` | — | public | 200 `AvailabilityItemDto` | 404 |
| POST | `/api/inventory/batch` | `BatchAvailabilityRequest` (1 to 100 ids) | public | 200 `AvailabilityItemDto[]` | 400 |
| GET | `/api/inventory/{listingId:guid}/history` | — | public | 200 `AvailabilityHistoryDto[]` | 404 |
| POST | `/api/inventory` | `CreateAvailabilityRequest` (test hook; seller = caller) | `catalog.admin` | 201 `AvailabilityItemDto` | 400, 409 |
| POST | `/api/inventory/{listingId:guid}/reserve` | `ReserveRequest` (buyer = caller) | `inventory.write` | 200 `AvailabilityItemDto` | 400, 404, 409 |
| POST | `/api/inventory/{listingId:guid}/release` | — | `inventory.write` | 200 `AvailabilityItemDto` | 403, 404, 409 |
| POST | `/api/inventory/{listingId:guid}/sell` | — | `inventory.write` | 200 `AvailabilityItemDto` | 403, 404, 409 |
| DELETE | `/api/inventory/{listingId:guid}` | — | `catalog.admin` | 204 | 404 |
| **Filters** | | | | | |
| GET | `/api/filters/options` | — | public | 200 `FilterOptionsDto` | — |
| GET | `/api/filters/conditions` · `campuses` | — | public | 200 `FilterOptionItemDto[]` | — |
| GET | `/api/filters/price-ranges` | — | public | 200 `PriceRangeItemDto[]` | — |
| POST | `/api/filters/validate` | `FilterCriteriaRequest` | public | 200 `FilterValidationDto` | — |
| **Search** | | | | | |
| GET | `/api/search?q&minPrice&maxPrice&condition&categoryId&campus&sort&page&pageSize` | sort: `newest` (default) \| `price_asc` \| `price_desc` | public | 200 `PagedResultDto<SearchResultItemDto>` | 400 `{ error }` (unknown sort, page < 1, pageSize outside 1–50, more than 10 keywords) or 400 with `errors` (invalid filters, every problem listed) |
| **Media** | | | | | |
| GET | `/api/media/listings/{listingId:guid}` | — | public | 200 `MediaAssetItemDto[]` | — |
| GET | `/api/media/{id:guid}` | — | public | 200 `MediaAssetItemDto` | 404 |
| GET | `/api/media/{id:guid}/content` | — (raw bytes) | public | 200 image | 404 |
| POST | `/api/media/listings/{listingId:guid}` | multipart `file` (uploader = caller, must be the listing's seller) | `listings.write` | 201 `MediaAssetItemDto` | 400 (empty, over 5 MB, not jpeg/png/webp, signature mismatch, ninth image), 403 (not the seller), 404 (unknown listing) |
| PUT | `/api/media/listings/{listingId:guid}/order` | `ReorderRequest` (each image exactly once) | `listings.write` | 200 `MediaAssetItemDto[]` | 400, 403 (not the seller), 404 (unknown listing) |
| DELETE | `/api/media/{id:guid}` | — (removes the record and the file; seller only) | `listings.write` | 204 | 403 (not the seller), 404 (unknown image or listing) |
| **Messaging** | | | | | |
| GET | `/api/conversations` | — (caller's conversations) | `messages.read` | 200 `ConversationItemDto[]` | — |
| GET | `/api/conversations/{id:guid}` | — | `messages.read` | 200 `ConversationItemDto` | 403, 404 |
| POST | `/api/conversations` | `StartConversationRequest` (buyer = caller) | `messages.write` | 201 new / 200 existing `ConversationItemDto` | 400, 404, 409 |
| GET | `/api/conversations/{id:guid}/messages[?page&pageSize]` | — | `messages.read` | 200 `MessageItemDto[]` | 400, 403, 404 |
| POST | `/api/conversations/{id:guid}/messages` | `SendMessageRequest` (sender = caller) | `messages.write` | 201 `MessageItemDto` | 400, 403, 404 |
| POST | `/api/conversations/{id:guid}/read` | — | `messages.write` | 204 | 403, 404 |

`/api/auth/*` (self-issued HS256 tokens from Milestone 1) was removed in #6; Keycloak is the only token issuer.

For the exact request/response fields, read the matching `Contracts/<Area>Request.cs` file or `docs/swagger.json`.

## DTO conventions

- One file per area: `Contracts/ListingRequest.cs` holds `ListingItemDto`, `CreateListingRequest`, `UpdateListingRequest`.
- Naming: `Create<X>Request`, `Update<X>Request`, `<X>ItemDto` (full), `<X>SummaryDto` (trimmed), `<X>OptionItemDto` (dropdown shape).
- Positional records: `public sealed record CreateListingRequest(string Title, ...);`
- Update requests leave out immutable fields (e.g. `UpdateListingRequest` has no `SellerId`).
- Response mapping goes in `Controllers/DtoMappings.cs` as `ToDto()` / `ToSummaryDto()` / `To<Purpose>Dto()` extension methods. Computed fields like `MediaAssetItemDto.Url` and the search snippet (150 chars) are built there.

## Caller identity

The caller is **only** the access token's `sub` claim, read through `ICurrentUser` (`Api/Authorization/`) inside application services. No request body, query string or header names the acting user: no `sellerId`, `buyerId`, `senderId`, `readerId`, `actingUserId` or `userId` inputs.

- Inject `ICurrentUser` into the service, not the controller, and read `currentUser.UserId` where the rule needs the caller.
- `CurrentUser` throws `UnauthorizedAccessException` when there is no valid `sub`, so every action whose service reads the caller catches it and returns `401 { error }`.
- Query filters that name *another* user are fine (`GET /api/listings?sellerId=` browses a seller's listings).
- Profile id equals the identity-provider `sub`, so `UserProfile.Id` is the id other areas store as `SellerId`, `BuyerId`, `SenderId`.

## When you change the contract

1. Update the DTO record and its `ToDto` mapping.
2. Update the controller's catch blocks to match what the service throws.
3. Add or adjust requests in `src/CampusMarketplace.Api/CampusMarketplace.Api.http`.
4. Regenerate `docs/swagger.json`: run the API and save `http://localhost:5000/swagger/v1/swagger.json`.
5. Update the endpoint table above.

After #70 the contract is frozen for parallel work: any change goes through its own PR that updates the DTO, this table and `docs/swagger.json`, and tags the owners of the affected Client tickets.
