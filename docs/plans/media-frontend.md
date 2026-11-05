# Photo manager and gallery (frontend, #57)

Status: implemented
Created: 2026-11-05
Issue: #57 (story #52). Depends on #56 (done), #29 (done, PR #111), #8 (done), #70, #69.

## Goal
A seller can add, reorder and delete photos on their own listing from the Edit page, with pre-checks and upload progress. Anyone can see the gallery on listing detail.

## What already exists
- **Backend (#52, merged):** upload, reorder, delete and public reads, with 400/401/403/404 as documented in `api-contracts.md`.
- **Client:** server-rendered Razor Pages (`Pages/Listings/Edit`, `Create`, `Detail`). `Api/MediaApi` only has `GetByListing`. The gallery on `Detail` already loads from `GET /api/media/listings/{id}` and the content URLs (from #29), so that acceptance criterion is already met and gets a test, not new code.
- **Token handling:** the bearer token stays on the Client server (cookie sign-in, `SaveTokens`). The browser never holds it.

## Decisions
- **Browser talks only to the Client; the Client talks to the API.** The photo manager's JavaScript posts to three handlers on the Edit page (`?handler=Upload`, `Reorder`, `Delete`). Each handler forwards to the API with the bearer token from the existing `BearerTokenHandler`. This keeps "no secrets in the client", uses the existing Razor antiforgery (the script sends the `RequestVerificationToken` header), and needs no CORS or token exposed to JavaScript. "Multipart upload with the bearer token" is satisfied by the Client-to-API hop; the request carries only the `file` part, never an uploader id.
- **Where it lives:** an Edit-page section "Photos", under the listing fields. The Create page has no listing id yet, so it stays as it is; after posting, the seller lands on Detail and uses Edit to add photos. (Redirecting Create to Edit would be nicer but changes #29's tested flow; I'd leave that to a follow-up.)
- **`MediaApi` additions:** `Upload(listingId, fileName, contentType, Stream)` (multipart, one `file` part), `Reorder(listingId, orderedIds)`, `Delete(id)`. Built on new `ApiClient.PostMultipartResult`; results use the existing `ApiResult<T>`.
- **Handlers return JSON** `{ ok, item | items, error, status }`:
  - 400 → the API's message, passed through.
  - 403 → "This is not your listing, so you cannot change its photos."
  - 404 → "This listing or photo no longer exists."
  - 401 (`ApiUnauthorizedException`) → HTTP 401 with `signInUrl`; the script sends the browser to sign-in and back. (The normal pipeline redirect would hand the script an HTML sign-in page.)
  - API unreachable → "The service is unavailable right now…".
- **Request size:** the upload handler has `[RequestSizeLimit]` of 5 MB plus overhead, so the Client never buffers a huge body. The API still enforces its own 5 MB and signature checks.
- **Pre-checks in the browser (before uploading):** type must be image/jpeg, image/png or image/webp; size ≤ 5 MB; and `existing + queued` must not exceed 8. The limits come from a new `Media` section in `appsettings.json` (`MaxPhotos`, `MaxBytes`, `AllowedTypes`) rendered into `data-` attributes, so they aren't hard-coded in the script. They match the API's `Media` settings; the API remains the authority, and its 400 is shown if they ever drift.
- **Progress:** `XMLHttpRequest` with `upload.onprogress` drives a `<progress>` element per file. Files upload one at a time so the ninth-image rule and ordering are deterministic.
- **Reorder:** HTML5 drag-and-drop on the thumbnails, plus "Move left/right" buttons for keyboard users. After a drop the script sends the full ordered list once to `Reorder` and re-renders from the response.
- **Delete:** a button per photo, with a confirm step, calling `Delete`. A 404 is treated as already gone.
- **No-JS fallback:** without JavaScript the Photos section shows the current photos (read-only) and a note that editing photos needs JavaScript. The rest of the Edit form keeps working.
- **Safety:** file names are rendered with Razor/`textContent`, never as HTML; photo `src` comes from `ApiLocation.Resolve(contentUrl)` (same as Detail).

## API contract
No change. Uses `GET /api/media/listings/{id}`, `POST /api/media/listings/{id}`, `PUT /api/media/listings/{id}/order`, `DELETE /api/media/{id}` only.

## Schema changes
None.

## Tasks
1. [ ] **Media API module:** `ApiClient.PostMultipartResult`; `MediaApi.Upload/Reorder/Delete`. Unit tests with a stub handler: only a `file` part is sent (no uploader id); the bearer path is unchanged; 400/403/404 map to messages; unreachable → unavailable.
2. [ ] **Handlers + page model:** `EditModel.OnPostUpload/OnPostReorder/OnPostDelete`, the mapping above, `[RequestSizeLimit]`. Unit tests with a substituted `IMediaApi`: each outcome including 401 → sign-in URL, and a not-owner 403.
3. [ ] **Photo manager UI:** `_PhotoManager.cshtml` partial, `wwwroot/photos.js` (pre-checks, progress, drag/keyboard reorder, delete), CSS, `Media` config section.
4. [ ] **Gallery test:** a `Detail` test that photos appear in display order from the public endpoint with the content URL (signed out).
5. [ ] **Manual run** against local Keycloak + API (Docker): upload `docs/sample-images/textbook.jpg` with progress, a text file and a 6 MB file blocked before upload, a ninth photo blocked, reorder persists after reload, delete, buyer on someone else's listing → 403 message, expired session → sign-in. Results listed in the PR.
6. [ ] **Gate 3:** run the Code Review agent before opening the PR.

## Validation
- `dotnet build`: 0 warnings. `dotnet test`: all pass (Docker SQL via `CAMPUSLY_TEST_SQL`).
- Manual checks from task 5, each acceptance criterion in #57 ticked in the PR.

## Risks / open questions
- **No JS test infrastructure.** The script's pre-check and drag logic can't be unit-tested here. I keep the decision logic in a few small pure functions and check it in the manual run; I won't add a JS toolchain for this ticket.
- **Manual run needs Keycloak** (`deploy/keycloak/docker-compose.yml`). If it can't start here I'll say so in the PR instead of claiming a manual check.
- **Browser upload goes through the Client**, so the file crosses two hops. For 5 MB images that is fine.
