# Block edits to a listing whose item has been sold

Status: in-progress
Created: 2026-10-07
Issue: https://github.com/ElnaraKanybek/Campusly/issues/1

## Goal
Once a listing's item is marked sold (`POST /api/inventory/{listingId}/sell`), `PUT /api/listings/{id}` refuses the edit with 409 so the record of what was sold can't be rewritten. Available and Reserved listings stay editable; delete is unchanged.

## Decisions
- Owning area: **Listings** — the rule guards a Listings write. Inventory is only read, through `IInventoryService.GetById` (already injected into `ListingService`); no inventory repository access.
- Exception type: `ConflictException` (existing, `Exceptions/ServiceExceptions.cs`) → 409, matching how Inventory reports "Item already sold." Message exactly: `This listing has been sold and can no longer be edited.`
- Check order in `ListingService.Update`: `Validate(...)` → load listing (null → 404) → **sold check** → category check → mutate. Rationale: 404 beats 409 for a missing listing; a sold listing returns 409 even if the body would also fail the category check (the edit is refused regardless). Input validation (400) still runs first, as today.
- Missing availability row (`GetById` returns `null`) → treat as editable (issue constraint).
- No request/response shape changes. No schema change.
- Swagger: no controller in the repo uses `[ProducesResponseType]`, so a plain catch would **not** add a 409 to `docs/swagger.json`. To meet the acceptance criterion, annotate `ListingsController.Update` with `[ProducesResponseType<ListingItemDto>(StatusCodes.Status200OK)]` and `[ProducesResponseType(StatusCodes.Status409Conflict)]` (200 declared explicitly so the typed success response is kept). Scoped to this one action; not retrofitting others.
- Race between status check and update is out of scope (per issue).

## API contract
| Method | Route | Request | Success | Errors |
|---|---|---|---|---|
| PUT | `/api/listings/{id}` | `UpdateListingRequest` (unchanged) | 200 `ListingItemDto` | 400 `{ error }` validation; 404 not found; **409 `{ error: "This listing has been sold and can no longer be edited." }`** when availability status is `Sold` |

## Schema changes
None.

## Tasks
1. [x] Service — `Services/ListingService.cs`, `Update`: after the `listing is null` return, add
   ```csharp
   var availability = await inventoryService.GetById(id);
   if (availability is { Status: AvailabilityStatus.Sold })
   {
       throw new ConflictException("This listing has been sold and can no longer be edited.");
   }
   ```
   Add `using CampusMarketplace.Api.Exceptions;`. Pattern: `InventoryService.EnsureNotSold` (rule) and `CategoryService` (throwing `ConflictException` from a service). Don't touch `Create`/`Delete`.
2. [x] Controller — `Controllers/ListingsController.cs`, `Update`: add a `catch (ConflictException exception) { return Conflict(new { error = exception.Message }); }` after the existing `InvalidOperationException` catch. Mirror `InventoryController` (lines ~36–39). Add the two `[ProducesResponseType]` attributes from Decisions. `Exceptions` namespace is already imported.
3. [x] `.http` — `CampusMarketplace.Api.http`, new block `### ===== Listings: sold listings are read-only =====` after the Listings section. Self-contained (the hardcoded `@sellerId`/`@listingId` aren't seeded rows), every id chained from responses:
   - `# @name soldSeller` POST `/api/users` (random email, like `createUser`)
   - `# @name soldBuyer` POST `/api/users`
   - `# @name soldListing` POST `/api/listings` with `sellerId: {{soldSeller.response.body.$.id}}`
   - POST `/api/inventory/{{soldListing.response.body.$.id}}/reserve` with `buyerId: {{soldBuyer.response.body.$.id}}` → 200
   - PUT `/api/listings/{{soldListing.response.body.$.id}}` → **200** (reserved is editable)
   - POST `/api/inventory/{{soldListing.response.body.$.id}}/sell` with `actingUserId: {{soldSeller.response.body.$.id}}` → 200
   - PUT `/api/listings/{{soldListing.response.body.$.id}}` → **409**
   - DELETE `/api/listings/{{soldListing.response.body.$.id}}` → 204 (delete unaffected)
   Leave the existing hardcoded inventory requests as they are.
4. [ ] Docs — `.claude/references/api-contracts.md` line 46: note `PUT → 409 if the item is Sold`. Check the same file's status-code/error sections for anything listing per-endpoint 409s and add it there too.
5. [ ] Regenerate `docs/swagger.json` from `http://localhost:5000/swagger/v1/swagger.json`; confirm the diff is only the new `200`/`409` responses on `PUT /api/listings/{id}`.

## Validation
- `dotnet build CampusMarketplace.sln` — 0 errors, no new warnings.
- Run `dotnet run --project src/CampusMarketplace.Api`, then execute the task-3 sequence top to bottom:
  - create seller/buyer → 201, create listing → 201
  - reserve → 200; PUT → **200**
  - sell → 200; PUT → **409**, body exactly `{ "error": "This listing has been sold and can no longer be edited." }`
  - DELETE → 204
- Regression: existing Listings PUT on a fresh (Available) listing → 200; PUT with title `"ab"` → 400; PUT on a random GUID → 404.
- Sold listing + invalid body (title `"ab"`) → 400 (validation still first).
- `docs/swagger.json` shows `409` under `PUT /api/listings/{id}` and still has the `ListingItemDto` 200 schema.

## Risks / open questions
- **Swagger annotation:** agreed with the user 2026-10-07 to add `[ProducesResponseType]` (200 + 409) to `ListingsController.Update` only.
- Check-then-update race (sale lands between check and save) — accepted for Milestone 1, out of scope per the issue.
- Verified: `InventoryService.GetById` returns `null` for a missing row. It also applies reservation expiry first, so a lapsed hold reads as Available (editable) — the intended outcome.
