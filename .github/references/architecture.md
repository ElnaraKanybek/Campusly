# Architecture Reference

Read this when a change crosses feature areas, adds a new area, or touches transactions. The full design rationale is in `docs/architecture-notes.md`; this file is the working summary.

## Shape

One process, one database, organised by business capability:

```
HTTP → Controller ──(request DTO)──► IService ──► IRepository ──► CampusMarketplaceDbContext ──► SQL Server
          ▲                              │
          └──── model.ToDto() ◄──────────┘  (services return models; controllers map to DTOs)
```

The modular boundaries are deliberate: they are what would let one area be extracted into its own service later. An earlier version was nine microservices and was consolidated (see `docs/architecture-notes.md` §2). Don't reintroduce distribution.

## Feature areas and ownership

| Area | Route | Service | Repositories | Tables owned |
|---|---|---|---|---|
| Users | `/api/users` | `IUserService` | `IUserRepository` | `Users` |
| Categories | `/api/categories` | `ICategoryService` | `ICategoryRepository` | `Categories` |
| Listings | `/api/listings` | `IListingService` | `IListingRepository` | `Listings` |
| Inventory | `/api/inventory` | `IInventoryService` | `IInventoryRepository` | `Availabilities`, `AvailabilityHistory` |
| Filters | `/api/filters` | `IFilterService` | `IFilterRepository` | `FilterOptions`, `PriceRanges` |
| Search | `/api/search` | `ISearchService` | `ISearchRepository` | none (reads `Listings`) |
| Media | `/api/media` | `IMediaService` | `IMediaRepository`, `IFileStorage` | `MediaAssets` + files under `App_Data/uploads` |
| Messaging | `/api/conversations` | `IConversationService` | `IConversationRepository`, `IMessageRepository` | `Conversations`, `Messages` |

All registrations are in `Program.cs`, grouped by area, all `AddScoped`.

## The boundary rule

A service may depend on **its own repositories** and **other areas' service interfaces**. Never on another area's repository or DbSet.

Current cross-area dependencies (keep this list honest when you add one):

- `ListingService` → `ICategoryService` (category active?), `IUserService` (seller exists?), `IInventoryService` (create/delete availability)
- `SearchService` → `IFilterService` (validate and normalise filters)
- `FilterService` → `ICategoryService` (category options and validation)
- `MediaService` → `IListingService` (listing exists)
- `ConversationService` → `IListingService` (listing exists, copy `SellerId`), `IUserService` (participants exist)
- **Exception:** `SearchRepository` queries `context.Listings` directly, read-only, so search is always current. If Listings is ever extracted, this is the seam to replace.

Avoid cycles. If two areas need each other, one of them is probably taking on the other's job.

## Area rules worth knowing

- **Users:** inactive users are treated as not found everywhere. That's the single "does this person exist" rule. Users never stores passwords.
- **Identity:** Keycloak (realm `campusly`) issues tokens; the API only validates them (`Api/Authorization/AuthenticationSetup.cs`). Profiles link to their Keycloak account through `UserProfile.IdentitySubject` (unique filtered index; `IUserRepository.GetBySubject`). The local `Credentials`, `RefreshSessions` and `PasswordResetTokens` tables were dropped by the `ReplaceLocalAuthWithIdentityProvider` migration.
- **Categories:** delete is a soft delete (`IsActive = false`) so existing listings stay valid.
- **Listings:** soft-deleted via `IsDeleted` + global query filter. Validates title 3–100, description ≤1000, price 0–100000, campus ≤50.
- **Inventory:** states `Available → Reserved → Sold`, with `Reserved → Available` on release or expiry. Holds are 1–72 hours. Expired reservations are lazily reverted on read. Every transition writes an `AvailabilityHistory` row. Optimistic concurrency via `[Timestamp] RowVersion`, and `DbUpdateConcurrencyException` becomes `ConflictException` (409). Sellers can't reserve their own item; only the seller can sell; seller or reserving buyer can release.
- **Filters:** owns the vocabulary (conditions, campuses, price presets) and normalises input (`good` → `Good`).
- **Search:** `LIKE`-style term matching on title and description, filters, sort (`newest` default, `price_asc`, `price_desc`), paging.
- **Media:** jpeg/png/webp, ≤5 MB, ≤8 per listing (config `Media` section). File I/O only through `IFileStorage` (`LocalFileStorage`).
- **Messaging:** one conversation per (listing, buyer). It copies `SellerId` from the listing at creation so later edits don't change participants.

## Transactions

`IUnitOfWork.InTransaction(async () => { ... })` wraps an EF transaction and clears the change tracker on failure. Use it whenever one operation writes to more than one area:

- Create listing + `Available` availability record
- Soft-delete listing + delete availability record

Repositories call `SaveChangesAsync` per method, which is fine inside `InTransaction` because the outer transaction holds them together.

## Identity

`AddJwtBearer` validates issuer, audience, lifetime and signing key against `Authentication:Authority` (Keycloak), with `MapInboundClaims = false` and a required `sub`. `Scopes.cs` registers one policy per scope (`users.read`, `users.write`, `listings.write`, `inventory.write`, `messages.read`, `messages.write`, `catalog.admin`), checked against the space-separated `scope` claim. A fallback policy requires an authenticated user, so an action without `[AllowAnonymous]` or `[Authorize(Policy = ...)]` is protected (401 with `WWW-Authenticate: Bearer`; 403 when a scope is missing). Services read the caller from `ICurrentUser` (`sub`, `email`) and never from the request.

## Known gaps (from Milestone 1)

- Until #7 marks endpoints, every controller action falls back to "authenticated user": public reads also need a token, and no scope is enforced per endpoint yet.
- Deleting a listing leaves its images on disk/in `MediaAssets`.
- `POST /api/inventory` is a test hook and doesn't check that the listing exists.
- Listing campus isn't validated against the Filters vocabulary.
- Search uses `LIKE`; full-text is the scale-up path.
- Candidates: Docker Compose (API + SQL Server), blob storage behind `IFileStorage`.
