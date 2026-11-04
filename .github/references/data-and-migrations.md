# Data & Migrations Reference

Read this when touching `Domain/Entities/`, `Data/Context/`, `Data/Configurations/`, `Data/Migrations/`, or anything about persistence, concurrency, or seed data.

## Database

- SQL Server LocalDB, one database `CampusMarketplace`, one `CampusMarketplaceDbContext`, one migration history.
- Connection string `ConnectionStrings:CampusMarketplaceDatabase` in `appsettings.json`.
- `Database.Migrate()` runs on startup **in Development only**. Other environments must apply migrations explicitly.

## Model conventions (configured in `CampusMarketplaceDbContext`)

| Concern | Rule | Where |
|---|---|---|
| Time | All `DateTime`/`DateTime?` go through `UtcDateTimeConverter` (sets `Kind = Utc` on read). Always write `DateTime.UtcNow`. | `ConfigureConventions` |
| Money | `decimal` with `.HasPrecision(10, 2)` | per entity |
| Enums | `.HasConversion<string>().HasMaxLength(20)` | per entity |
| Uniqueness | `HasIndex(...).IsUnique()` (emails, slugs, token hashes, `(ListingId, BuyerId)` on conversations, `(Type, Value)` on filter options) | per entity |
| Lookups | Index FK-like columns used in `Where` (`SellerId`, `CategoryId`, `Campus`, `Price`, `ListingId`) | per entity |

## Relationships

Hard FKs (all `DeleteBehavior.Restrict` except messages):
- `Credentials.UserId` → `Users` (one-to-one)
- `Listings.CategoryId` → `Categories`
- `Listings.SellerId` → `Users`
- `Messages.ConversationId` → `Conversations` (**Cascade**)

Plain columns with **no FK**: `ListingId` on `Availabilities`, `AvailabilityHistory`, `MediaAssets`, `Conversations`. Listings are soft-deleted behind a global query filter, and a required FK into a filtered entity causes EF warnings and confusing joins. Integrity is enforced in services instead.

## Soft delete

- `Listing.IsDeleted` + `entity.HasQueryFilter(l => !l.IsDeleted)`. Every `context.Listings` query automatically excludes deleted rows, including in `SearchRepository`.
- To see deleted rows, use `IgnoreQueryFilters()`, but only with a clear reason.
- `Category` and `UserProfile` "delete" by setting `IsActive = false`. That's enforced in services, not with a query filter.

## Optimistic concurrency (Inventory)

- `ItemAvailability.RowVersion` is `[Timestamp] byte[]`, a SQL Server `rowversion`.
- On a state change, `InventoryService.Save` catches `DbUpdateConcurrencyException` and rethrows `ConflictException` (409, "please retry").
- On lazy reservation expiry during reads, a concurrency clash is resolved by `repository.Reload(item)`. That detaches the pending history rows, reloads the item, and returns the winner's version.
- Use this same pattern for any new entity that can see concurrent writers.

## Seed data (`HasData`)

- Categories 1–6: Books, Electronics, Furniture, Clothing, School Supplies, Other
- Filter conditions: New, LikeNew, Good, Fair, Poor (must match the `ItemCondition` enum)
- Campuses: Downtown, North, South
- Price presets: Under $25, $25–$100, $100–$250, $250+

Seed rows need explicit, stable ids. Changing seed data means adding a migration.

## Transactions

`IUnitOfWork.InTransaction` (`CampusMarketplace.Data/Repositories/UnitOfWork.cs`): begin → work → commit. On failure it rolls back and runs `ChangeTracker.Clear()`, so failed entities can't leak into a later `SaveChanges` in the same request. Repositories still call `SaveChangesAsync` per method, and the outer transaction makes them atomic.

## Migration workflow

```powershell
dotnet tool restore                                                       # first time
dotnet ef migrations add <PascalCaseName> --project src/CampusMarketplace.Data --startup-project src/CampusMarketplace.Api
dotnet ef migrations remove --project src/CampusMarketplace.Data --startup-project src/CampusMarketplace.Api           # undo last, only if NOT yet shared
dotnet ef database update --project src/CampusMarketplace.Data --startup-project src/CampusMarketplace.Api             # optional; startup does this in Dev
```

Rules:
- One migration per logical change, with a descriptive name (`AddWidgets`, `AddListingStatusIndex`).
- Never edit a migration that's been pushed. Add a new one.
- Commit the migration, its `.Designer.cs`, and the updated `CampusMarketplaceDbContextModelSnapshot.cs` together.
- Read the generated `Up`/`Down` before committing. Watch for accidental drops and renames that EF reads as drop + add.

## Resetting

`./scripts/reset-databases.ps1` builds, drops the database, and deletes `App_Data/uploads`. Stop the API first. The next run recreates and reseeds everything.
