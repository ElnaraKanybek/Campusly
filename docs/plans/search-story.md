# Search: keyword search with filters, sorting and paging

Status: implemented (except #50, waiting on #69)
Created: 2026-11-04
Issue: #45 (tasks #46, #47, #48, #49, #51; frontend #50 waits for the Client project #69)

## Goal
`GET /api/search` is public and returns listings that match every keyword in the title or description, narrowed by validated filters, sorted and paged. Sort, paging and filter errors come back as 400.

## What already exists
- **Domain:** `SearchQuery`, `PagedResult<T>`, `SearchRules` (`NormalizeSort` only trims and lowercases; `Validate(sort, page, pageSize)` does the sort, page and page-size checks).
- **Data:** `SearchRepository`:
  - Every term must match title or description, case-insensitively, using `ToLower().Contains`.
  - Price, condition, category and campus filters, three sorts, and `Skip`/`Take` paging all run in SQL.
  - It reads `AsNoTracking()`, and the `Listings` soft-delete query filter applies.
  - `SearchRepository` and `ListingRepository` are the only code that touches the `Listings` set.
- **Api:** `SearchService` (validates sort/paging, splits terms, validates filters through `IFilterService`, throws `FilterValidationFailedException` with every error) and `SearchController`, which already has `[AllowAnonymous]` from #7. `docs/swagger.json` already lists all 9 query parameters with no security entry.
- **Tests:** none for Search.

## Decisions
- **#46, rules move to Domain** (CLAUDE.md: rule logic lives in Domain). `SearchRules` becomes:
  - `NormalizeSort(string? sort)`: empty → `newest`; `price_asc` and `price_desc` accepted case-insensitively; anything else throws `InvalidOperationException` with the existing message listing the allowed values. This matches the #46 acceptance criteria, where today the check lives in `Validate`.
  - `Validate(int page, int pageSize)`: page ≥ 1, page size 1–50. The sort check moves into `NormalizeSort`. The service still checks sort first, so the first error a client sees is unchanged.
  - `SplitTerms(string? q)`: split on whitespace, drop empties. Moved from the service.
  - `TotalPages(int totalCount, int pageSize)`: 0 when the count is 0, rounds up otherwise. Moved from the repository.
  - `Snippet(string description)`: at most 150 characters. Moved out of `DtoMappings`, so the rule is unit-testable.
- **Snippet tests:** #51 asks for "snippet truncated at 150" in `SearchServiceTests`, but the service returns models and the snippet is built in `DtoMappings`. I test it in `SearchRulesTests` and, end to end, in the integration test (a 300-character description comes back as 150).
- **#47 Data:** no schema change. Only `TotalPages` comes from `SearchRules`. #26 is still open in the board but its code (soft-delete filter, indexes) is already in place, so there's nothing to wait for.
- **#48 Service:** uses `SearchRules.SplitTerms`. Behaviour is unchanged otherwise; filters are validated only when at least one is set.
- **#49 Controller:** `[AllowAnonymous]` is already there, and the reflection test from #7 already guards it. The remaining work is `.http`: keyword + filter, bad sort and bad filter, all without a token.
- **Branch:** `feature/milestone-3/45-search` off the integration branch, which now includes #85 and #86. One commit per task: `Search: … - #46`, `#47`, `#48`, `#49`, `#51`.

## API contract
No change. The route and DTOs from #70 stay as they are.

## Schema changes
None. `dotnet ef migrations has-pending-model-changes` must still say none.

## Tasks
1. [ ] **#46:** `SearchRules` as above, plus `tests/CampusMarketplace.UnitTests/Domain/SearchRulesTests.cs`:
   - sort normalisation (empty, casing, invalid lists the allowed values)
   - page 0, page size 0, 1, 50 and 51
   - term splitting with extra whitespace, null and empty
   - `TotalPages` for 0, exact multiple and remainder
   - snippet at 149, 150 and 151 characters and an empty description
2. [ ] **#47:** `SearchRepository` uses `SearchRules.TotalPages`. No other change.
3. [ ] **#48:** `SearchService` uses `SearchRules.SplitTerms` and the new `Validate`. `DtoMappings` uses `SearchRules.Snippet`. Add `tests/CampusMarketplace.UnitTests/Services/SearchServiceTests.cs`:
   - invalid filters throw `FilterValidationFailedException` carrying every error
   - normalised filter values (casing, parsed condition) reach the repository
   - no filter set → `IFilterService` is not called
   - terms are split
   - invalid sort or paging → 400-type exception and the repository is not called
4. [ ] **#49:** `.http`: keyword + filter, bad sort (`sort=cheapest`, expect 400 `{ error }`) and bad filter (expect 400 with `errors`), none with a token. Regenerate `swagger.json` offline and expect no diff.
5. [ ] **#51:** `tests/CampusMarketplace.IntegrationTests/Search/SearchEndpointsTests.cs` (in `ApiCollection`; listings created through the real endpoints):
   - keyword + filter returns only matching listings
   - multi-term query requires every term
   - a soft-deleted listing never appears
   - 200 with no token and with an expired token
   - invalid sort and page 0 → 400 `{ error }`; invalid filters → 400 with all `errors`
   - paging returns `totalCount` and `totalPages`
   - a 300-character description comes back as a 150-character snippet
   - a term like `100%` doesn't match everything (LIKE wildcard)
6. [ ] **Gate 3:** run the Code Review agent on the branch before opening the PR.

## Validation
- `dotnet build`: 0 warnings.
- `dotnet test`: unit and integration tests (Docker SQL via `CAMPUSLY_TEST_SQL`) all pass.
- `dotnet ef migrations has-pending-model-changes`: no changes.
- Manual (needs a database and tokens): `GET /api/search?q=calculus&condition=good` → 200; `?sort=cheapest` → 400.

## Risks / open questions
- The `100%` wildcard test might fail if EF translates `Contains` to an unescaped `LIKE`. That would be a real bug in the repository, to fix there.
- #50 (frontend) waits for Elnara's Client project (#69); story #45 stays open until then.
