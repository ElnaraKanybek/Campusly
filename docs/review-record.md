# Review record

Code Review agent findings per pull request (`.github/agents/reviewer.agent.md` → `.github/skills/validate/SKILL.md`). The review runs in a fresh, read-only agent session on the PR branch diff; fixes are applied afterwards by the author with the user's approval.

## Branch `feature/milestone-5/144-apphost-foundations`: Aspire integration and CI (#144–#146)

Reviewed 2026-12-06 before opening the pull request.

- **Build:** passed with no new warnings. **Tests:** 908 passed, 0 failed.
- **Aspire:** `aspire run --project src/CampusMarketplace.AppHost` started the dashboard and the integrated resource graph.

| # | File | Issue | Severity | Status |
|---|---|---|---|---|
| 1 | `src/CampusMarketplace.AppHost/Program.cs` | Service and database references must be supplied through Aspire so the Client, Listings, and Messaging hosts use service discovery locally | high | Fixed: added `WithReference` and stable `https+http://` environment values |
| 2 | `.github/workflows/ci.yml` | Split test projects need a reproducible restore, build, test, and artifact-reporting workflow | high | Fixed |
| 3 | Working tree | Generated `aspire.config.json` must not be committed | low | Fixed: removed generated file |

## Branch `feature/milestone-3/57-media-frontend`: photo manager (#57)

Reviewed 2026-11-05 on commit `ed32c66`, before the PR was opened.

- **Build:** 0 warnings. **Unit tests:** 727 passed. The reviewer did not run integration tests or the script.
- **Acceptance criteria:** all met (pre-checks, progress, no uploader id, reorder and delete calls, 400/403/401 handling, public gallery, no secrets).
- **Security checks, all fine:** antiforgery on the handlers, XSS (`textContent` and Razor encoding), the sign-in URL (fixed path, escaped), non-owner access (the API decides, 403), no information leaks in error messages.
- **Verdict:** approve with fixes.

| # | File | Issue | Severity | Status |
|---|---|---|---|---|
| 1 | `photos.js` reorder | A failed save restored a stale snapshot, and two quick moves could be answered out of order | medium | Fixed: saves are serialized, the last confirmed order is kept and restored on failure |
| 2 | `Program.cs`, Edit handlers | With an expired sign-in cookie the script got the Keycloak redirect and showed "check your connection" | medium | Fixed: a script request (`X-Requested-With`) gets 401 JSON with a sign-in URL. Integration test for it, plus one proving normal pages still redirect. |
| 3 | `photos.js` upload | A second pick during an upload started a parallel chain, and the cap ignored queued files | medium | Fixed: one shared queue that counts queued files |
| 4 | `photos.js` | Duplicate error call; after a 401 the rest of the batch still tried | low | Fixed |
| 5 | `photos.js` drag | A non-item drag target threw, and Escape still saved the order | low | Fixed: guarded, and a cancelled drag restores the confirmed order |
| 6 | `Edit.cshtml.cs` | A null reorder body gave a 500 | low | Fixed: 400, with a test |
| 7 | `ApiClient.PostFileResult` | The multipart content was not disposed | low | Fixed |
| 8 | Tests | Reorder and Delete request shapes, a null body and the `OnGet` 401 were untested | low | Fixed: added |
| 9 | Upload test | The "no uploader" assertion was weak | low | Fixed: asserts the single part's name, file name and type |
| 10 | `LoadPhotos` | If the API failed, the seller saw an empty list with an enabled Add | low | Fixed: a notice, and the manager stays off |
| 11 | `MediaLimits` | The Client and API use different config key names for the same limits | low | Accepted: the API stays the authority and its message is shown if they drift |
| 12 | Request limit | The 6 MB limit is class-wide; how the production error page shapes a 413 was not checked | info | Accepted: the other handlers' bodies are tiny, and the script handles 413 |

**After the fixes** (not re-reviewed by the agent): build 0 warnings, 732 unit tests and 371 integration tests passed, none skipped. The scenario was re-run in headless Chrome against real Keycloak, the API and the Client. The new cases, an expired session, a second pick during an upload and two quick moves, all behaved as intended.

## Branch `feature/milestone-3/52-media`: Media story (#52: #53, #54, #55, #56, #58)

Reviewed 2026-11-04 on commit `1abc7fb`, before the PR was opened.

- **Build:** 0 warnings. **Tests:** 525 unit and 343 integration passed, none skipped. **Pending model changes:** none. **swagger.json:** matches the code.
- **Acceptance criteria:** all backend criteria for #52, #53, #54, #55, #56 and #58 met. The frontend criterion (#57) is waiting on the Client project (#69).
- **Probes through the test server:**
  - 40 MB upload → 400. A missing `file` field → 400 in ProblemDetails shape. Two `file` parts → 201 (the first is used). A urlencoded or JSON body → 415.
  - Reorder with a null body, `{}` or another listing's ids → 400. A non-seller delete → 403. Delete for a soft-deleted listing → 404.
  - No request returned 500.
- **Verdict:** approve.

| # | File | Issue | Severity | Status |
|---|---|---|---|---|
| 1 | `MediaEndpointsTests.cs` | `OpenStoredFile` returned an undisposed `FileStream`, which locks the file against delete on Windows | low | Fixed: `StoredFileExists` disposes the stream |
| 2 | `MediaService.Upload` | `Save` was outside the try, so a partial file stayed behind if the write failed | low | Fixed: `Save` is inside the try and the catch deletes the file. Unit test `Upload_StorageSaveFails_DeletesThePartialFileAndNeverAddsTheRecord`. |
| 3 | `MediaService.Upload` | Concurrent uploads can pass the 8-image cap or give duplicate `DisplayOrder` values | low | Accepted: the cap race is documented in the plan. Closing it needs a unique index on `(ListingId, DisplayOrder)`, a schema change. |
| 4 | `MediaController.GetByListing` | No `ProducesResponseType(200)` | low | Fixed. `swagger.json` is unchanged. |
| 5 | `MediaController.GetContent` | No `nosniff` header; images of soft-deleted listings are still served | low | Accepted: the type is signature-checked at upload and public reads are a requirement |
| 6 | Kestrel | The default 30 MB body limit applies before our 5 MB check, so a very large body gets 413 | low | Accepted: documented in the plan; uploads need `listings.write` |

**After the fixes** (not re-reviewed by the agent): build 0 warnings, 526 unit tests and 343 integration tests passed, none skipped.

## Branch `feature/milestone-3/45-search`: Search story (#45: #46, #47, #48, #49, #51)

Reviewed 2026-11-04 on commit `af6bc40`, before the PR was opened.

- **Build:** 0 warnings. **Tests:** 204 unit and 84 integration passed, none skipped. **Pending model changes:** none.
- **Acceptance criteria:** all backend criteria for #45, #46, #47, #48, #49 and #51 met. The frontend criterion (#50) is waiting on the Client project (#69). One deviation, judged reasonable: "snippet truncated at 150 characters" is tested in `SearchRulesTests` and end to end, because the service returns models and the snippet is built in the DTO mapping.
- **Verdict:** approve with fixes.

| # | File | Issue | Severity | Status |
|---|---|---|---|---|
| 1 | `SearchRepository.cs`, `SearchRules.SplitTerms` | A search with about 600 keywords crashes the whole API process (stack overflow: each keyword adds a branch to the query and EF recurses over it), and the endpoint is anonymous. Reproduced: 100 and 300 keywords work, 600 aborts the test host. | high | Fixed: `SplitTerms` throws above `SearchRules.MaxTerms = 10`, so every caller is capped and the client gets 400. Unit tests (10 ok, 11 and 600 rejected, service rejects before querying) and an integration test (600 keywords → 400). |
| 2 | `SearchRepository.cs` | `(page - 1) * pageSize` overflowed `int`: `page=2147483647` returned 500 (negative SQL `OFFSET`), and `page=99999999` quietly returned a wrapped slice. Reproduced. | medium | Fixed: `SearchRules.Offset` uses `long`; a page beyond the data returns an empty page with the real `totalCount`. Mutation-checked: the old arithmetic fails the `int.MaxValue` test. |
| 3 | `SearchRepository.cs` | `ToLower()` on the columns stops SQL Server from using an index (its default collation is already case-insensitive) | low | Accepted: a performance note. #47 requires case-insensitive matching and the data set is small. Revisit with full-text search if search load grows. |
| 4 | `SearchEndpointsTests.cs` | The "newest" sort test assumes three quick listings get increasing `CreatedAt` values | low | Accepted: `datetime2` has 100 ns precision and it wasn't flaky in any run |

**After the fixes:** build 0 warnings, 212 unit tests and 89 integration tests passed, none skipped.

## Branch `fix/review-79-81`: fixes for the #79 and #81 findings

Reviewed 2026-11-04 on commits `1717575` and `3212080`, before the PR was opened.

- **Build:** 0 warnings. **Unit tests:** 138 passed. **Integration tests:** 53 passed, 1 skipped (`ProtectedEndpoint_MissingScope_Returns403`, waiting on #7).
- **Review-record rows above:** all 13 verified true against the diff.
- **Verdict:** approve with fixes (no medium or high findings).

| # | File | Issue | Severity | Status |
|---|---|---|---|---|
| 1 | `CampusMarketplace.Api.http` | The inventory, media and messaging requests still used a placeholder `@listingId`, and `POST /api/inventory` would 409 for a real listing | low | Fixed: a `demoListing` request feeds those sections, the placeholder ids are gone, and the test-hook request is marked "expect 409". The file hasn't been run end to end: it needs Keycloak tokens. |
| 2 | `InventoryService.cs` | `Create` reads the caller before the empty `ListingId` check, so an anonymous request with an empty id gets 401, not 400 | low | Accepted: 401 before 400 is the better order and the controller still catches it. Noted in the plan. |
| 3 | `ConversationServiceTests.cs` | `Start_CallerIsSeller_Throws` asserted only the exception type; `CreateForListing` had no direct test | low | Fixed: asserts the message; added `CreateForListing_ExplicitSeller_IgnoresCaller` |

**After the fixes:** build 0 warnings, 139 unit tests passed, 53 integration tests passed, 1 skipped.

**After merging #7 and #11 into the branch** (the reviewer ran before that merge): build 0 warnings, 163 unit tests passed. The missing-scope test is no longer skipped, and 57 integration tests pass with a locally generated, uncommitted migration for `UserProfile.IdentitySubject`. Without a migration for that column the API won't start in Development (`PendingModelChangesWarning`), which is already true on the base branch. Resolved by #5, which adds the `ReplaceLocalAuthWithIdentityProvider` migration (the `IdentitySubject` column and its unique filtered index) and drops the local credential tables; #12 should not add another. With it: 163 unit and 65 integration tests pass.

## PR #79: API contracts (#70), reviewed after merge

Reviewed 2026-11-04 on commit `813310f`. The PR was merged with no review, so the agent ran afterwards.

- **Build:** 0 warnings. **Unit tests:** 101 passed. **Integration tests:** not run (that commit's factory only supported LocalDB).
- **Acceptance criteria of #70:** all 6 met. Every action whose service reads the caller, directly or through another service, catches `UnauthorizedAccessException`, so none can fall through to a 500.
- **Verdict:** approve with fixes.

| # | File | Issue | Severity | Status |
|---|---|---|---|---|
| 1 | `CampusMarketplace.Api.http` | The seller's profile was deleted and then re-created with the same token, which returns 409 and breaks the listing, inventory, media and messaging requests. The same token also created a second profile in `soldSeller`. | medium | Fixed in the review-fix PR: the redundant `soldSeller` request is gone, the profile delete runs last, and the one-profile-per-caller rule is noted. **Deferred:** letting a deleted profile be re-created belongs to the Users owner; the 409 is documented in `api-contracts.md` for now. |
| 2 | `tests/.../Services` | No tests for the changed `UserService.Create` or the mandatory participant check in `ConversationService` | medium | Fixed: `UserServiceTests` (4) and `ConversationServiceTests` (8) |
| 3 | `AuthService.cs` | Legacy `/api/auth/register` always returned 401 | low | Not applicable: #6 removed the auth area |
| 4 | `UserService.cs` | A token with no `email` claim returned 400; that is a token problem | low | Fixed: now 401, and the contract table says so |
| 5 | `InventoryService.cs` | `Create` took the seller from the HTTP caller even when `ListingService` called it internally | low | Fixed: `CreateForListing(listingId, sellerId)`; Listings passes the listing's own seller |

## PR #81: Integration test factory and token issuer (#71), reviewed after merge

Reviewed 2026-11-04 on commit `cf2f7bb`. The PR was merged with no review.

- **Build:** 0 warnings. **Unit tests:** 101 passed. **Integration tests:** 12 passed, 6 skipped, 0 failed.
- **Acceptance criteria of #71:** all met except the sample tests. Six of the seven were skipped at merge.
- **Found on the integration branch after #80 (#6) merged:** with the 6 tests un-skipped, 4 integration tests failed. Cause: the public sample test used an endpoint that isn't anonymous until #7, the missing-scope test needs the scope policies from #7, and `ApiTests` still used the temporary `X-Test-User` header.
- **Confirmed sound:** the `PostConfigure<JwtBearerOptions>` hook takes effect once JWT bearer exists, and it doesn't weaken validation.
- **Verdict:** approve with fixes.

| # | File | Issue | Severity | Status |
|---|---|---|---|---|
| 1 | `Auth/TokenValidationTests.cs` | The 401 tests would also pass if the test issuer weren't wired in at all | medium | Fixed: each 401 test also sends the matching valid token and asserts it is not 401 |
| 2 | `Auth/TokenValidationTests.cs` | The missing-scope test was skipped only until #6, but it also needs #7's policies | medium | Fixed: skipped with a reason naming #7 |
| 3 | `Auth/TokenValidationTests.cs` | The "public endpoint" test used `/api/categories`, which isn't anonymous | low | Fixed: uses `/api/filters/options` (`[AllowAnonymous]`) |
| 4 | `Infrastructure/CampusApiFactory.cs` | The factory copies 4 validation fields onto the API options, so the helper self-tests don't prove the API's exact settings | low | Deferred: no weakening (the API's own flags stay in `AuthenticationSetup`); the end-to-end 401 and 2xx tests now cover the real handler |
| 5 | `Infrastructure/TestTokenIssuer.cs` | `Expired` was only 5 minutes past, on the clock-skew boundary | low | Fixed: expired an hour ago |
| 6 | `Infrastructure/CampusApiFactory.cs` | `DeleteNonSeedRows` threw an unclear error on a composite key | low | Fixed: fails fast with a clear message |
| 7 | `docs/plans/integration-test-project.md` | The plan text didn't match the code | low | Fixed |
| 8 | `Infrastructure/TestCallerStartupFilter.cs` | The temporary `X-Test-User` filter was never removed, and `ApiTests` failed with 401 | low | Fixed: filter deleted, `ApiTests` use signed tokens |

## PR #82: Filters (#38: #39, #40, #41, #42, #44)

Reviewed 2026-11-04 on `feature/milestone-3/38-filters` at `822d00d`.

- **Build:** 0 warnings, 0 errors.
- **Tests:**
  - Unit tests: 124 passed.
  - Integration tests (SQL Server 2022 in Docker): 25 passed, 6 skipped (#71's token tests wait on #6).
- **Acceptance criteria:**
  - #39, #41 and #44: met.
  - #42: met where it can be checked today. The fallback-policy and invalid-token criteria can only be fully checked after #6.
- **Behaviour vs the old `FilterService`:** unchanged. Error messages are the same byte for byte and come out in the same order.

| # | File | Issue | Severity | Status |
|---|---|---|---|---|
| 1 | `tests/.../Filters/FiltersEndpointsTests.cs` | The expired-token tests pass today only because no bearer handler is registered, so they don't guard `[AllowAnonymous]` yet | medium | Fixed: added `FilterEndpoints_AllRoutes_AreAllowAnonymous`, which checks routing metadata, plus a why-comment. Mutation-checked: removing `[AllowAnonymous]` makes it fail. |
| 2 | PR #82 body | Gate 3 boxes ticked before any review or approval; "closes #42" although two criteria depend on #6 | medium | Fixed: Gate 3 unticked until it really happens; #42 changed to "Part of" with the #6-dependent criteria listed |
| 3 | `tests/.../Services/FilterServiceTests.cs` | No unit test pins the exact error list and order for "negative min + unknown values + inactive category" | low | Fixed: `ValidateCriteria_NegativeMinAndUnknownValues_ReportsEveryErrorInOrder` |
| 4 | `src/CampusMarketplace.Domain/Services/FilterRules.cs` | `Normalize(string)` differs from the plan's `string?`; the campus-casing case is missing from the rules tests | low | Fixed: plan corrected (callers guard with `IsSet`); added `Normalize_CampusUppercase_ReturnsCanonical` |
| 5 | `tests/.../Filters/FiltersEndpointsTests.cs` | `Validate_LowercaseValues_ReturnsNormalisedCriteria` doesn't check the status code before reading the body | low | Fixed |

**After the fixes:**
- Build: 0 warnings.
- Unit tests: 126 passed.
- Integration tests: 26 passed, 6 skipped.


## Branch `feature/milestone-3/43-50-frontend-search`: PR #110 (search/filter frontend)

Reviewed 2026-11-05 against `origin/feature/milestone-3-layered-service-development` (merge base `85855b9`), including the rebased API-result changes. Scope is the diff only; media and unrelated backlog items were not reviewed.

- **Build:** `dotnet build CampusMarketplace.sln -nologo` — passed; 0 warnings, 0 errors.
- **Unit tests:** `dotnet test tests/CampusMarketplace.UnitTests/CampusMarketplace.UnitTests.csproj --no-restore -nologo` — passed; 639 passed, 0 failed, 0 skipped. This includes the formerly failing `AdminRetire_Success_RedirectsBackToTheList`.
- **Targeted result tests:** `dotnet test tests/CampusMarketplace.UnitTests/CampusMarketplace.UnitTests.csproj --no-restore -nologo --filter FullyQualifiedName~Client.ApiClientResultTests` — passed; 18 passed, 0 failed, 0 skipped, including both new empty-response regressions.
- **Full tests:** `dotnet test CampusMarketplace.sln` — integration tests failed: 38 passed, 330 failed, 0 skipped. Of the failures, 329 report `PlatformNotSupportedException: LocalDB is not supported on this platform` on macOS, and one out-of-scope listing-detail test expected 200 but received 404. The solution run unit tests all passed (639/639).
- **Manual run:** not performed; the configured LocalDB backend is unsupported on this host.

| # | File | Issue | Severity | Status |
|---|---|---|---|---|
| 1 | `src/CampusMarketplace.Client/Services/ApiResult.cs`, `src/CampusMarketplace.Client/Services/ApiClient.cs` | A successful 204/empty response was not represented as a successful `ApiResult` because `IsSuccess` required a non-null value and `Send<T>` treated a null body as unreachable. This regressed the base helper behavior and caused category retire to fail. | medium | Fixed: success is now determined by the HTTP 2xx status; empty successful bodies return a successful result with a null value. Added tests for `DeleteResult` with 204 and an empty 200 body. Full unit suite passes, including the category retire redirect regression test. |

## Branch `feature/milestone-3/36-inventory-frontend` (PR #109)

Reviewed 2026-11-05 on commit `eb2b818`, scoped only to `origin/feature/milestone-3-layered-service-development...HEAD`. The review covered the inventory controls and the manual merge in the listing detail page. No applicable inventory frontend plan file was present under `docs/plans/`; compared the changes with `.github/copilot-instructions.md` and the architecture boundaries. No code regression or architecture-boundary finding was identified; the client calls API interfaces/endpoints and does not access server repositories or DbSets. No model/schema or public API changes were made.

- **Build:** `dotnet build CampusMarketplace.sln -nologo` — succeeded, 0 warnings and 0 errors.
- **Solution tests:** `dotnet test CampusMarketplace.sln` — failed overall: 368 integration tests; 38 passed, 330 failed, 0 skipped. The failures report `System.PlatformNotSupportedException: LocalDB is not supported on this platform` (the integration suite requires SQL Server LocalDB, unavailable in this macOS environment).
- **Relevant unit tests:** `dotnet test tests/CampusMarketplace.UnitTests/CampusMarketplace.UnitTests.csproj --no-restore` — passed, 645 passed, 0 failed, 0 skipped.
- **Diff hygiene:** `git diff --check origin/feature/milestone-3-layered-service-development...HEAD` — clean.

| # | File | Issue | Severity | Status |
|---|---|---|---|---|
| 1 | `tests/CampusMarketplace.IntegrationTests` | Full integration suite cannot be validated here: 330 tests fail because SQL Server LocalDB is unsupported on this platform; 38 passed. | medium | Deferred — rerun the solution test suite on a supported Windows/LocalDB runner; no product-code change is justified by this environment limitation. |

No application-code findings were changed in this validation pass.

## Branch `feature/milestone-4-security`: PR #132 (Milestone 4: Security)

Reviewed 2026-11-19 on commit `cc849c1` by a fresh, read-only Code Review agent (`/code-review high 132`), before any teammate review.

- **Build:** 0 warnings. **Tests:** 845 unit and 439 integration passed (before the fixes below).
- **Verdict:** no blockers. 10 findings: 3 fixed, 7 accepted with a reason.

| # | File | Issue | Severity | Status |
|---|---|---|---|---|
| 1 | `UserService` | Account deletion left the private picture file and its columns behind, and the user can no longer reach it to remove it | medium | Fixed: `Delete` clears the reference and removes the file; test added, including a cleanup failure not blocking deactivation |
| 2 | `UserService.SetProfilePicture` | A failed storage write could leave a truncated file nothing references | low | Fixed: the new file name is cleaned up on any failure; test added |
| 3 | `UsersController.DeletePicture` | A second `DELETE` returned an empty 404 body, unlike `GET` and the `{ error }` convention | low | Fixed: returns `{ "error": "You have no profile picture." }`; assertion added |
| 4 | `UserService` | Read-modify-write with no concurrency token: a profile save and a picture upload racing could point the row at a deleted file, or orphan a file | low | Accepted: the window is within one request, single-instance deployment, a rowversion needs a migration. Listed as a follow-up in `docs/threat-model.md` |
| 5 | `ProfilePictureRules` | Exact terminators are required, so a valid JPEG/PNG/WebP with trailing bytes is rejected | low | Accepted: deliberate strictness against truncated and tampered files; documented as a structure check, not a decode (threat I3) |
| 6 | `UsersController` | `[RequestSizeLimit(4 MiB)]` is fixed while the picture limit is configurable; a missing `file` part gives ProblemDetails, not `{ error }` | low | Accepted: the setting is documented as "configurable downwards" and the missing part behaves like the existing Media upload |
| 7 | `UserService.OpenProfilePicture` | A row pointing at a missing file returns 404 while `hasProfilePicture` is true | low | Accepted: nothing in normal operation causes it; `DELETE` clears the state |
| 8 | `ApiClient.Send` | A `JsonException` on any endpoint is reported as "unavailable" | low | Accepted: the user message is the same for any unusable answer; the contract tests show the real cause |
| 9 | `UsersApi.UploadPicture` | No page calls it yet; only the contract tests use it | low | Accepted: the milestone demonstrates the journey at the API level; a picture screen is future work |
| 10 | `UserService.TryDelete` | Cleanup failures are swallowed without a log line | low | Accepted: a leftover file is harmless; add a logger if operators need to find them |

**After the fixes** (not re-reviewed by the agent): build 0 warnings, 848 unit tests and 439 integration tests passed, none skipped.
