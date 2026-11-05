# Search screen and filter panel (frontend)

Status: implemented (PR #110; manual API checks pending)
Created: 2026-11-04
Issues: #43 (filter panel, story #38) and #50 (search screen, story #45). #50 depends on #43, so they ship together in one PR with one commit each.

## Goal
A signed-out visitor can open `/search`, filter by condition, campus, category and price, sort, page, and open a result. Everything on the screen comes from the published API.

## What already exists
- Client project (#69, Razor Pages, server-rendered): `Pages/Search.cshtml` is a placeholder; `Pages/Listings/Detail` is a placeholder that takes `{id:guid}`.
- `Services/ApiClient` (`Get`, `Post`, `Put`, `Delete`) with the base address and bearer handler. It returns `null` on any non-success, so a page can't tell a 400 `{ errors }` from a network failure or read the message.
- No client tests exist. There is no JS build; `wwwroot/site.css` only.

## Decisions
- **No hard-coded vocabulary (#43):** conditions, campuses, categories and price presets are rendered from `GET /api/filters/options`. Nothing is hard-coded except the three sort values (`newest`, `price_asc`, `price_desc`), which the API contract fixes and whose labels are UI text.
- **ApiClient result type:** add `ApiResult<T>` (`Value`, `Status`, `Error`, `Errors`, `IsNetworkFailure`) and `GetResult`/`PostResult` methods. Existing methods stay unchanged, so Elnara's pages are unaffected. A 400 body is parsed for `{ error }` or `{ errors }`; a thrown `HttpRequestException` becomes a network failure.
- **Page model (`Search.cshtml.cs`):** a GET form. Query values bind to a `SearchQuery` (q, min, max, condition, categoryId, campus, sort, page). `OnGet` loads options, validates custom prices with `POST /api/filters/validate` when min or max is set, then calls `GET /api/search` using the normalised criteria. Page size is fixed at 12.
- **States:**
  - Options failure → error panel with a Retry link (reloads the same URL).
  - Search network failure → error with Retry.
  - Search 400 → each message listed inline.
  - Zero results → empty state.
  - Paging uses `totalPages`; Previous/Next links keep the query string.
- **Debounce:** a small `wwwroot/search.js` (~25 lines, no libraries) submits the form 400 ms after the last keystroke in the keyword box, and immediately on select changes. The page still works with JS off via the Search button.
- **Result cards:** a `_ResultCard` partial: title (link to `/listings/{id}`), snippet, price (`C2`), condition, campus. Category id is not shown because the card only has the id, and the options already give names: resolved from the loaded options.
- **Text safety:** Razor encodes everything; no `Html.Raw`.
- **Auth:** none required; the pages work signed out. The bearer handler already skips the header when there is no token (to confirm in the diff).
- **Tests:** the Client has no test project, and adding one is bigger than these tickets. I will add `tests/CampusMarketplace.UnitTests/Client/` only if the Client project reference is cheap; otherwise the page model logic that is worth testing (building the query string, paging links, error mapping) goes into small pure helpers in `Client/Services` and gets unit tests. Final check is a manual run against the local API with screenshots/curl.

## API contract
No change. Uses `GET /api/filters/options`, `POST /api/filters/validate`, `GET /api/search` only.

## Schema changes
None.

## Tasks
1. [x] **#43:** `ApiResult<T>` + `GetResult`/`PostResult`; `FiltersApi` (options, validate); filter panel partial (`_FilterPanel`) with condition, campus, category, price presets and custom min/max with inline errors; error state with retry. Unit tests for the result mapping and the helper that builds the criteria.
2. [x] **#50:** `SearchApi`; `Search.cshtml(.cs)`, `_ResultCard`, sort selector, paging, empty/400/network states, `wwwroot/search.js` debounce, CSS. Unit tests for the query/paging helpers.
3. [ ] **Manual run** against the local API (Docker SQL): search with filters, a 400 case, an empty case, JS off. Pending because LocalDB is unsupported on this macOS host.
4. [x] **Gate 3:** run the Code Review agent before opening the PR.

## Validation
- `dotnet build CampusMarketplace.sln`: passed with 0 warnings and 0 errors.
- Unit tests: 639 passed. The full solution run's integration tests could not pass on this macOS host because 329 failures report LocalDB unsupported; one unrelated listing-detail test also expected 200 but received 404.
- Manual `/search` checks remain pending because LocalDB is unavailable. GitHub reports PR #110 as mergeable; no CI checks are configured for its branch.

## Risks / open questions
- **#57 not in this PR.** It needs the listing form (#29) to put the photo manager in, and #29 is still open (as is #8, in PR #106). The detail-page gallery alone could be done, but the ticket is one deliverable; I'd do #57 after #29 lands.
- **Debounce without a framework:** a server-rendered page reloads on each submit, so "debounce" means a delayed form submit. It meets the criterion as written but isn't live-as-you-type.
- **Client tests:** if the Client can't be referenced from the unit tests without friction, I keep logic in helpers and say so in the PR rather than invent a new test project.
