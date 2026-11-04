# Filters: browse filter options and criteria validation

Status: implemented (except #43, waiting on #69)
Created: 2026-11-04
Issue: #38 (tasks #39, #40, #41, #42, #44; frontend #43 waits for the Client project #69)

## Goal
Buyers get one consistent filter vocabulary (condition, campus, price presets, active categories) from a public endpoint. Criteria they send are normalised and every problem is reported at once. Search keeps calling only `IFilterService`.

## What already exists (from the #67 restructure)
- **Domain:** `FilterOption`, `FilterOptions`, `PriceRangePreset`, `FilterValidationResult` in `Domain/Entities`; `FilterOptionType` in `Domain/Enums`. The only attributes are `[Required]`/`[MaxLength]` from `System.ComponentModel.DataAnnotations`, which are BCL and allowed by CLAUDE.md. There's no EF or ASP.NET reference.
- **Data:** `FilterOptionConfiguration` (Type as string max 20, unique (Type, Value), 8 seed rows) and `PriceRangePresetConfiguration` (precision 10,2, 4 seed rows). `FilterRepository` uses `AsNoTracking()` and orders by `SortOrder`. #40 is already met in code.
- **Api:** `FilterService` and `FiltersController` work. The validation rules live in the service; there's no `[AllowAnonymous]`.

## Decisions
- **#39, rules to Domain:** move the pure rules out of `FilterService` into a new `Domain/Services/FilterRules.cs`, following CLAUDE.md ("rule logic lives in Domain"):
  - `ValidatePrices(decimal? min, decimal? max, List<string> errors)`: returns the accepted min and max.
  - `Normalize(IEnumerable<string> allowed, string value)`: returns the canonical value, or `null` when unknown. Callers check `IsSet` first, so `value` is never null.
  - `IsSet(string? value)`: treats whitespace as not set.
  - The service keeps the I/O: loading options and asking `ICategoryService`.
  - The error messages stay exactly as they are; the client may already display them.
- **#40, no code change:** verify with `dotnet ef migrations has-pending-model-changes` (must say none). Add no commit, and record the verification in the PR.
- **#41:** the service calls `FilterRules`. Behaviour is unchanged, except that whitespace-only `Condition`/`Campus` already counted as not set and that's now covered by tests. `GetOptions` keeps reading categories through `ICategoryService`.
- **#42:** `[AllowAnonymous]` goes on `FiltersController` at class level, because every action is public. That makes it explicit before #6's fallback policy lands. The `.http` valid and invalid validate examples already have no token, so nothing changes there. Regenerate `swagger.json`; expect no diff, since `[AllowAnonymous]` doesn't show up in OpenAPI until #7 adds security schemes.
- **#44 integration tests** don't need #6:
  - "No token → 200" and "invalid criteria → all errors" work today.
  - "Expired token → still 200" also passes today, because no bearer handler exists yet. It keeps proving the right thing after #6: `[AllowAnonymous]` skips the challenge even when token validation fails.
  - None are skipped.
- **Branch:** `feature/milestone-3/38-filters`, stacked on `71-integration-tests`, because the tests use `CampusApiFactory`. Retarget the PR to the integration branch after #81 merges.
- **Commits:** one per task. `Filters: … - #39`, `- #41`, `- #42`, `- #44`.

## API contract
No change. The routes and DTOs agreed in #70 are all public.

## Schema changes
None (verified, not assumed).

## Tasks
1. [ ] **#39:** `Domain/Services/FilterRules.cs`, plus `tests/CampusMarketplace.UnitTests/Domain/FilterRulesTests.cs`:
   - negative min, negative max, min > max
   - min = max is valid; zero is valid
   - casing normalisation (`good` → `Good`, `NORTH` → `North`)
   - unknown value → null
   - whitespace → not set
2. [ ] **#40:** run `dotnet ef migrations has-pending-model-changes --project src/CampusMarketplace.Data --startup-project src/CampusMarketplace.Api` and record the result.
3. [ ] **#41:** `FilterService.ValidateCriteria` uses `FilterRules` and the private `MatchOption` is deleted. Extend `FilterServiceTests`:
   - several errors reported together (negative min + unknown condition + unknown campus + inactive category)
   - inactive category
   - whitespace condition and campus treated as not set
   - empty criteria valid
   - `GetOptions` gets categories from `ICategoryService` with `includeInactive: false`
4. [ ] **#42:** add `[AllowAnonymous]` to `FiltersController` and regenerate `docs/swagger.json` offline (Swashbuckle CLI, as in #70).
5. [ ] **#44:** `tests/CampusMarketplace.IntegrationTests/Filters/FiltersEndpointsTests.cs` in `ApiCollection`:
   - all 5 endpoints → 200 with no token (Theory)
   - all 5 → 200 with an expired token
   - `validate` with invalid criteria → 200, `isValid=false`, all 5 errors in one response
   - `validate` with `good`/`downtown` → normalised `Good`/`Downtown`

## Validation
- `dotnet build`: 0 warnings
- `dotnet test`: unit tests plus integration tests (Docker SQL via `CAMPUSLY_TEST_SQL`) all pass; only #71's 6 auth tests stay skipped
- `has-pending-model-changes` reports no changes
- Manual:
  - `GET /api/filters/options` → 200 with 5 conditions, 3 campuses, 4 price ranges, 6 categories
  - invalid `validate` → 200 with the errors listed

## Risks / open questions
- #43 (frontend) waits for Elnara's Client project (#69). It's a separate PR, and the story #38 stays open until it's done.
