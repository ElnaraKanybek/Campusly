# API contracts for Milestone 3

Status: implemented (integration tests + manual HTTP pending a SQL Server)
Created: 2026-11-04
Issue: #70

## Goal
Fix the request/response DTOs, endpoint paths and required policy of every area so the Api and Client tickets build against one contract. The caller is always taken from the token `sub`, never from a body, query or header.

## Decisions
- **Caller seam:** add `ICurrentUser` + `CurrentUser` in `Api/Authorization/` (files listed under #6). `CurrentUser` reads `sub` (and `email`) from `HttpContext.User` and throws `UnauthorizedAccessException` when `sub` is missing or not a GUID. Services inject `ICurrentUser`, as #6 requires ("services use it instead of any id in the request"). #6 then only adds `AddJwtBearer`, `Scopes.cs`, the policies and `UseAuthentication()`. **Until #6 merges, every endpoint that needs the caller returns 401.** Semen must be told.
- **Profile id = `sub`:** `POST /api/users` creates the caller's profile with `Id = sub` and `Email` from the token claim, so `CreateUserRequest` drops `Email`. #5 drops the credential tables and adds `IdentitySubject` with `IUserRepository.GetBySubject`.
- **Filters are not callers:** `GET /api/listings?sellerId=` stays, because it browses *a* seller's listings and doesn't identify the caller. The same goes for `GET /api/users?email=` (admin lookup under `users.read`).
- **Removed records:** `StatusChangeRequest` and `MarkReadRequest` are gone (they only carried the caller). `release`, `sell` and `read` take no body.
- **Auth area:** `/api/auth/*` is left out of the contract. #6 deletes `AuthController`, `AuthService`, `TokenGenerator` and the auth DTOs; this ticket doesn't touch them.
- **Policies** are documented here and in `api-contracts.md` but **not applied**; `[Authorize]` attributes are #7. The scope names come from `deploy/keycloak/campusly-realm.json`.
- **No route renames** (no `/me` endpoints). Area owners can add them later through a contract-change PR (AC 5).

## API contract (changes only; the full table goes in `api-contracts.md`)
| Endpoint | Before | After | Policy |
|---|---|---|---|
| `POST /api/listings` | body `SellerId` | dropped → caller | `listings.write` |
| `POST /api/inventory` | body `SellerId` | dropped → caller | `catalog.admin` |
| `POST /api/inventory/{id}/reserve` | `ReserveRequest(BuyerId, HoldHours)` | `ReserveRequest(HoldHours = 24)` | `inventory.write` |
| `POST /api/inventory/{id}/release` / `sell` | `StatusChangeRequest(ActingUserId)` | no body | `inventory.write` |
| `POST /api/media/listings/{id}` | form `uploadedByUserId` | dropped → caller | `listings.write` |
| `POST /api/users` | body `Email` | dropped → token `email`, Id = `sub` | `users.write` |
| `GET /api/conversations[/{id}[/messages]]` | `?userId=` | dropped → caller | `messages.read` |
| `POST /api/conversations` | body `BuyerId` | dropped → caller | `messages.write` |
| `POST /api/conversations/{id}/messages` | body `SenderId` | dropped → caller | `messages.write` |
| `POST /api/conversations/{id}/read` | `MarkReadRequest(ReaderId)` | no body | `messages.write` |

Policy map (from #7):
- **Public:** all category GETs, listing GETs, inventory GET/batch/history, all filters, search, media GETs and `GET /api/users/{id}/summary`.
- **Protected:**
  - `users.read`: `GET /api/users`, `GET /api/users/{id}`
  - `users.write`: user POST/PUT/DELETE
  - `catalog.admin`: category POST/PUT/DELETE, `POST /api/inventory` (test hook), `DELETE /api/inventory/{id}`
  - `listings.write`: listing POST/PUT/DELETE, media POST/PUT order/DELETE
  - `inventory.write`: inventory reserve/release/sell
  - `messages.read`: conversation GETs
  - `messages.write`: conversation POSTs

## Schema changes
None.

## Tasks
1. [ ] `Api/Authorization/ICurrentUser.cs` (`Guid UserId`, `string? Email`) + `CurrentUser.cs` (`IHttpContextAccessor`, `sub` → Guid, else `UnauthorizedAccessException`). Register `AddHttpContextAccessor()` and `AddScoped<ICurrentUser, CurrentUser>()` in `Program.cs`.
2. [ ] Contracts: edit `ListingRequest.cs`, `InventoryRequest.cs`, `ConversationRequest.cs`, `MessageRequest.cs` and `UserRequest.cs` as in the table. Delete `StatusChangeRequest` and `MarkReadRequest`.
3. [ ] Service interfaces + impls: drop the `Guid? userId`, `uploadedByUserId` and request-carried ids; inject `ICurrentUser` into `ListingService`, `InventoryService`, `MediaService`, `ConversationService` and `UserService`. Delete `ConversationService.RequireUserId` (`CurrentUser` now guarantees a caller).
4. [ ] Controllers: remove `[FromQuery] Guid? userId`, `[FromForm] Guid uploadedByUserId` and the dropped bodies. Add `catch (UnauthorizedAccessException)` → 401 to every action whose service now reads the caller.
5. [ ] Unit tests: substitute `ICurrentUser` in `ListingServiceTests` and `InventoryServiceTests`, and update the request constructors. Add `Reserve_CallerIsSeller_Throws` style coverage only where a rule now depends on the caller.
6. [ ] `.http`: drop the id fields and `?userId=`, and add a `@token` variable plus `Authorization: Bearer {{token}}` on protected requests. They'll 401 until #6.
7. [ ] `.github/references/api-contracts.md`: replace the "Acting-user parameters (pre-auth)" section with "Caller identity". Add a full endpoint table (verb, path, policy/public, success code, error codes) and the contract-change rule (PR updates `swagger.json` and tags the Client ticket owners).
8. [ ] Regenerate `docs/swagger.json`.

## Validation
- `dotnet build CampusMarketplace.sln`: 0 errors, 0 warnings.
- `dotnet test CampusMarketplace.sln`: all pass.
- `grep -rnE 'BuyerId|SenderId|ReaderId|ActingUserId|uploadedByUserId' src/CampusMarketplace.Api/Contracts src/CampusMarketplace.Api/Controllers`: only response DTOs (`ConversationItemDto.BuyerId`, `MessageItemDto.SenderId`, etc.).
- Manual:
  - `GET /api/search` → 200
  - `GET /api/filters/options` → 200
  - `POST /api/listings` with no token → 401 `{ error }`
  - `GET /api/conversations` → 401

## Risks / open questions
- The integration branch loses all writes (401) between this merge and #6. Mitigation: tell Semen today; #6 is next on their list.
- `sub` must be a GUID. Keycloak user ids are GUIDs, so this holds for the seeded users.
- Elnara (Users, Messaging) and Semen (Listings, Inventory) own the services this touches. Tag both on the PR.
