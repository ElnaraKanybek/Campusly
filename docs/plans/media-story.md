# Media: upload, reorder and remove listing photos

Status: implemented (except #57, waiting on #69)
Created: 2026-11-04
Issue: #52 (tasks #53, #54, #55, #56, #58; frontend #57 waits for the Client project #69)

## Goal
A listing's seller can attach up to 8 JPEG/PNG/WebP photos (≤ 5 MB, verified by file signature), reorder them and delete them. Everyone can read them. Nobody else can change them.

## What already exists
- **Domain:** `MediaAsset` and `MediaContent` entities. All the file rules (content types, signature check, order check, file name cleanup) live inside `MediaService`.
- **Data:** `MediaAssetConfiguration` (index on `ListingId`, no FK to Listings), `MediaRepository`, `IFileStorage` and `LocalFileStorage` (root path injected by the host). They sit in `Data/Repositories`, but the issue's file list puts the storage pair in `Data/Storage`.
- **Api:** `MediaService` takes the uploader from `ICurrentUser` (#79). `MediaController` has `[AllowAnonymous]` on the reads and `[Authorize(Policy = Scopes.ListingsWrite)]` on the writes (#7). `Media:*` limits come from configuration.
- **Tests:** none for Media. `docs/sample-images/textbook.jpg`, which the `.http` upload and issue #58 refer to, does not exist.

## Gaps against the issues
These are real defects, not just tidying:
1. **No ownership check anywhere.** `Upload` only checks that the listing exists, so any signed-in user with `listings.write` can add photos to someone else's listing. `Reorder` and `Delete` check nothing, not even that the listing exists. (#53, #55)
2. **`Reorder` and `Delete` can't produce 403/404.** The controller catches only `InvalidOperationException`, and `Reorder` and `Delete` don't throw 404 for an unknown listing. (#55, #56)
3. **`MediaRepository.GetByListing` isn't `AsNoTracking()`**, which #54 requires.
4. **`LocalFileStorage` trusts the stored file name** when it builds paths. Today the service generates the name, so there is no exploit, but nothing in the storage layer enforces it. (#54)
5. **No `400/403/404` in Swagger**, which #56 requires. Only `200/401/403` are listed.
6. **The sample image is missing**, so the `.http` upload and #58's integration test have nothing to upload.

## Decisions
- **#53, rules to Domain:** new `MediaRules` (pure, no `IFormFile`):
  - `NormalizeContentType(string?)`: strip `;charset=…`, lowercase.
  - `IsAllowedContentType(type)` and `ExtensionFor(type)`: JPEG, PNG and WebP only.
  - `MatchesSignature(type, ReadOnlySpan<byte> header)`: JPEG `FF D8 FF`, PNG `89 50 4E 47`, WebP `RIFF????WEBP`.
  - `ValidateSize(long length, long maxBytes)`: empty file and over-limit.
  - `ValidateOrder(existingIds, orderedIds)`: each image exactly once.
  - `OriginalName(string?)`: last path segment, ≤ 255 chars, `upload` when empty.
  The seller check reuses `ListingRules.EnsureSeller`. `MediaAsset` keeps `UploadedByUserId` (it's in the database; the issue's field list just doesn't mention it).
- **#54, storage:**
  - Move `IFileStorage` and `LocalFileStorage` to `Data/Storage` (namespace `CampusMarketplace.Data.Storage`), as the issue's file list says. `CLAUDE.md` currently lists `IFileStorage` under `Repositories/`; I'll update that line.
  - `LocalFileStorage` rejects any stored name that isn't a bare file name (`Path.GetFileName(name) != name`, empty, or containing `..`) and checks that the resolved path stays under the root. This is defence in depth.
  - `GetByListing` gets `AsNoTracking()`. `Reorder` must still save the new order; I verify that with an integration test.
- **#55, service order:** listing exists (404) → caller is the seller (403) → file checks (400: empty, size, type, signature) → image cap (400) → store. Authorising first means a non-seller learns nothing about what makes a file valid.
  - `Reorder` and `Delete` load the listing through `IListingService` and call `ListingRules.EnsureSeller`.
  - `Delete` returns `false` (404) for an unknown image and throws `NotFoundException` if the image's listing no longer exists.
  - The "delete the stored file when the DB insert fails" behaviour stays.
- **#56, controller:** catch `ForbiddenException` → 403, `NotFoundException` → 404 and `UnauthorizedAccessException` → 401 on Upload, Reorder and Delete. Add `[ProducesResponseType]` for 201/200/204, 400, 403 and 404 so Swagger lists them. `.http` gets a "buyer token → 403" example. `swagger.json` is regenerated and **will** change (new documented responses). `api-contracts.md` rows are updated.
- **#58, tests:**
  - `MediaServiceTests` build real `FormFile` objects, and `IFileStorage` and the repository are substituted.
  - `LocalFileStorageTests` use a temp directory. This is a small deviation from "repositories aren't unit-tested": the storage guard is security-relevant and has no HTTP path to reach it.
  - `MediaEndpointsTests` (integration) use a temp storage root, which the factory already creates and deletes.
  - `docs/sample-images/textbook.jpg`: a tiny valid JPEG I generate.
- **Branch:** `feature/milestone-3/52-media` off the integration branch. One commit per task: `Media: … - #53`, `#54`, `#55`, `#56`, `#58`.

## API contract
No change to routes or DTOs. Status codes become fully enforced: 403 for a non-seller, 404 for an unknown listing or image.

## Schema changes
None. `dotnet ef migrations has-pending-model-changes` must still say none.

## Tasks
1. [ ] **#53:** `Domain/Services/MediaRules.cs` + `tests/CampusMarketplace.UnitTests/Domain/MediaRulesTests.cs`:
   - content-type normalisation and allow-list
   - each signature, a spoofed one and a short header
   - empty, exactly 5 MB and over
   - order with missing, duplicate and foreign ids
   - original-name cleanup
2. [ ] **#54:** move the storage pair to `Data/Storage`; add the name guard; `AsNoTracking()` on `GetByListing`; update `Program.cs`, `MediaService` usings and the `CLAUDE.md` line. Add `tests/CampusMarketplace.UnitTests/Storage/LocalFileStorageTests.cs`: save/open/delete round trip, `..`, a separator, an absolute path and an empty name all rejected.
3. [ ] **#55:** rework `MediaService` as above. `IMediaService` is unchanged.
4. [ ] **#56:** controller catches and `ProducesResponseType`; `.http` examples; regenerate `swagger.json`; update `api-contracts.md`.
5. [ ] **#58:** `tests/CampusMarketplace.UnitTests/Services/MediaServiceTests.cs`:
   - allowed and disallowed types, empty file, 5 MB exactly vs over, spoofed signature
   - ninth image
   - non-seller upload, reorder and delete → `ForbiddenException`
   - unknown listing → `NotFoundException`
   - stored file deleted when the DB insert fails
   - reorder with missing or duplicate ids
   - the uploader recorded is the caller

   Then `tests/CampusMarketplace.IntegrationTests/Media/MediaEndpointsTests.cs`:
   - upload `textbook.jpg` as the seller → 201, and anonymous `GET content` returns the same bytes
   - reads are public (list, one image, content)
   - no token → 401; `messages.write` only → 403; another seller → 403
   - unknown listing → 404; text file, empty file, spoofed JPEG and a ninth image → 400
   - reorder (exactly once, wrong set → 400) and delete (record and file gone)
   - a reorder is persisted, which proves `AsNoTracking` didn't break saving
6. [ ] **Mutation checks:** remove each `EnsureSeller` call in turn and confirm a test fails.
7. [ ] **Gate 3:** run the Code Review agent on the branch before opening the PR.

## Validation
- `dotnet build`: 0 warnings.
- `dotnet test`: unit and integration tests (Docker SQL via `CAMPUSLY_TEST_SQL`) all pass.
- `dotnet ef migrations has-pending-model-changes`: no changes.
- `swagger.json` regenerated; the only diff is the new Media responses.
- Manual (needs Keycloak tokens): upload `textbook.jpg` with the seller token → 201; the buyer token → 403.

## Risks / open questions
- **Image cap race:** two simultaneous uploads when 7 images exist can both pass the count check and make 9. Fixing it needs a transaction or a unique index on `(ListingId, DisplayOrder)`, which is a schema change. I propose to accept and document it for now; say so if you'd rather close it.
- **Large bodies:** ASP.NET buffers an upload up to Kestrel's body limit (30 MB by default) before our 5 MB check runs. Uploads need `listings.write`, so this isn't anonymous.
- **Delete order:** the record is removed first, then the file. A failed file delete leaves an orphan file, never a record pointing at a missing file.
- **#57** (frontend) waits for the Client project (#69); story #52 stays open until then.
