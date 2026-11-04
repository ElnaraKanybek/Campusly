# Review fixes for #79 and #81, plus the red integration branch

Status: implemented
Created: 2026-11-04
Issues: #70, #71 (follow-ups from the after-the-fact Code Review agent runs; see `docs/review-record.md`)

## Goal
Make the integration branch green again after #80 (#6) and resolve the review findings on #79 and #81.

## Decisions
- **No production auth changes:** `[AllowAnonymous]` and `[Authorize(Policy)]` on the remaining controllers belong to #7 (Semen). Tests that depend on them are skipped with a reason naming #7.
- **Public sample test:** uses `/api/filters/options`, the only controller explicitly marked `[AllowAnonymous]` today.
- **`ApiTests`:**
  - Use signed tokens (`TestTokenIssuer.Valid`) instead of the `X-Test-User` header, and `TestCallerStartupFilter` is deleted.
  - Category reads use an authenticated client until #7 makes them public.
- **401 tests** prove their cause: each negative token test also sends the matching valid token and asserts it is *not* 401. That way the 401 can't come from the test issuer being unwired.
- **Missing email claim → 401:** `UserService.Create` throws `UnauthorizedAccessException` (a token problem, not a body problem), and the contract table is updated.
- **Seller on the internal path:** `InventoryService` gets an internal `CreateForListing(listingId, sellerId)`, used by `ListingService`, so the seller comes from the listing and not from the HTTP caller. The public `POST /api/inventory` keeps using the caller.
- **Caller read before the id check:** `InventoryService.Create` reads the caller before it checks for an empty `ListingId`, so an anonymous request with an empty id now gets 401 instead of 400. Accepted: 401 before 400 is the better order, and the controller still catches it.
- **Deleted profiles stay deleted:** re-creating an inactive profile keeps returning 409, and the contract documents it. Whether a deleted profile can be reactivated is Elnara's call (Users).

## Tasks
1. [ ] **Integration tests:**
   - Delete `TestCallerStartupFilter` and its registration; `ApiTests` → token clients.
   - Public test → `/api/filters/options`.
   - Missing-scope test → skipped until #7.
   - Paired valid-token checks in the 401 tests.
2. [ ] **`TestTokenIssuer.Expired`:** expired an hour ago, not 5 minutes.
3. [ ] **`DeleteNonSeedRows`:** fail fast with a clear message on a composite primary key.
4. [ ] **`UserService.Create`:** missing email claim → `UnauthorizedAccessException`. Add `UserServiceTests`:
   - id = `sub`
   - email from the token
   - existing profile → 409
   - no email claim → 401
5. [ ] **`ConversationServiceTests`:** a non-participant gets `ForbiddenException` from `GetById`, `Messages`, `Send` and `MarkRead`; the buyer comes from the caller in `Start`.
6. [ ] **`InventoryService.CreateForListing`:** used by `ListingService`; update `ListingServiceTests`.
7. [ ] **`.http`:** move the profile delete to the end of the file.
8. [ ] **Docs:**
   - `api-contracts.md`: POST users 401 when there's no email claim, and 409 when a (deleted) profile already exists.
   - Fix the #71 plan text.
   - Add #79 and #81 sections to `docs/review-record.md`.
9. [ ] **Gate 3:** run the Code Review agent on this branch before opening the PR.

## Validation
- `dotnet build`: 0 warnings.
- `dotnet test`: unit and integration tests (Docker SQL) all pass. The only skips are the tests that wait on #7.
