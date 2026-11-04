# Work items

Generated from `scripts/work-items/items.mjs` by `node scripts/work-items/cli.mjs render`. Published as GitHub Issues in `ElnaraKanybek/Campusly`: one parent **User Story** per service area, with one **sub-issue per task**.

| User story | Area | Assignee | Tasks done |
|---|---|---|---|
| Secure the API with OAuth2 sign-in and scope-based authorization | Identity | @SafeGrind | 5/6 |
| Create and manage my marketplace profile | Users | @ElnaraKanybek | 5/6 |
| Administer the category catalogue | Categories | @ElnaraKanybek | 5/6 |
| Post, edit, and remove listings, and lock them once sold | Listings | @SafeGrind | 5/6 |
| Reserve, release, and mark items sold with an audit trail | Inventory | @SafeGrind | 5/6 |
| Provide browse filter options and validate filter criteria | Filters | @fwara07 | 5/6 |
| Search listings by keyword with filters, sorting, and paging | Search | @fwara07 | 4/6 |
| Upload, reorder, and remove listing photos | Media | @fwara07 | 4/6 |
| Message a seller about a listing | Messaging | @ElnaraKanybek | 4/6 |

## Secure the API with OAuth2 sign-in and scope-based authorization

**User story:** As a student, I want to sign in once through the campus identity provider and have the marketplace act only on my behalf, so that nobody can post, reserve, or read messages as me.

### Description
The API is an OAuth 2.0 resource server. Keycloak (realm `campusly`) issues RS256 access tokens via the authorization-code flow with PKCE. The API validates them with the ASP.NET Core JWT bearer handler and enforces one named policy per scope. Full design: `docs/authentication.md`.

### Acceptance criteria
- [ ] A protected request without a bearer token returns 401 with `WWW-Authenticate: Bearer`.
- [ ] Expired, wrong-issuer, wrong-audience, badly signed, unsigned, malformed, or subject-less tokens return 401.
- [ ] A valid token lacking the endpoint's scope returns 403; the required scope grants access while a different scope does not.
- [ ] Every controller action is explicitly `[AllowAnonymous]` or `[Authorize(Policy = ...)]`; a fallback policy protects anything unmarked.
- [ ] Authority/audience are configurable per environment; no signing keys, client secrets, or admin passwords are committed.
- [ ] The caller identity comes only from the token `sub`; no request body/query/header field identifies the acting user.
- [ ] Frontend: the client signs in with code + PKCE as public client `campusly-client` (no client secret, no password form in the app) and attaches the access token to API calls; a 401 sends the user back to sign-in.

### Tasks
- [x] Domain: Add ownership and participant rules used by authorization
- [x] Data: Link profiles to identity-provider subjects and drop local credential tables
- [x] Api: Configure JWT bearer authentication, scope policies, and ICurrentUser
- [x] Api: Apply policies to every endpoint and publish them in OpenAPI
- [ ] Frontend client: Implement sign-in/sign-out with authorization code + PKCE in the client
- [x] Tests: Add automated tests for authentication and authorization

**Assignee:** @SafeGrind

| # | Layer | Task | Assignee | Status |
|---|---|---|---|---|
| 1 | Domain | Add ownership and participant rules used by authorization | @SafeGrind | Done |
| 2 | Data | Link profiles to identity-provider subjects and drop local credential tables | @SafeGrind | Done |
| 3 | Api | Configure JWT bearer authentication, scope policies, and ICurrentUser | @SafeGrind | Done |
| 4 | Api | Apply policies to every endpoint and publish them in OpenAPI | @SafeGrind | Done |
| 5 | Frontend client | Implement sign-in/sign-out with authorization code + PKCE in the client | @SafeGrind | To do |
| 6 | Tests | Add automated tests for authentication and authorization | @SafeGrind | Done |

## Create and manage my marketplace profile

**User story:** As a signed-in student, I want to create and edit my marketplace profile (name, campus, contact details), so that buyers and sellers know who they are dealing with.

### Description
Profiles live in the Users area and are linked 1:1 to the identity-provider subject. Email comes from the token. Inactive profiles are treated as not found everywhere. Others see only a public summary (name, campus).

### Acceptance criteria
- [ ] `POST /api/users` (users.write) creates the caller's profile using the token's subject and email; a second attempt returns 409.
- [ ] `GET /api/users/me` (users.read) returns the caller's profile, or 404 with guidance if none exists.
- [ ] A user can update or deactivate only their own profile; changing someone else's returns 403.
- [ ] Names ≤ 50, campus required ≤ 50, phone ≤ 20, bio ≤ 500; violations return 400 with `{ error }`.
- [ ] `GET /api/users/{id}/summary` is public and exposes only name and campus.
- [ ] Frontend: a first-run "Create profile" screen and an "Edit profile" screen show validation errors from the API and reflect saved changes.

### Tasks
- [x] Domain: Define UserProfile and profile validation rules
- [x] Data: Configure Users table and repository lookups
- [x] Api: Add profile DTOs and UserService orchestration
- [x] Api: Expose Users endpoints with scope policies and OpenAPI docs
- [ ] Frontend client: Build Create Profile and Edit Profile screens
- [x] Tests: Add unit and integration tests for profiles

**Assignee:** @ElnaraKanybek

| # | Layer | Task | Assignee | Status |
|---|---|---|---|---|
| 1 | Domain | Define UserProfile and profile validation rules | @ElnaraKanybek | Done |
| 2 | Data | Configure Users table and repository lookups | @ElnaraKanybek | Done |
| 3 | Api | Add profile DTOs and UserService orchestration | @ElnaraKanybek | Done |
| 4 | Api | Expose Users endpoints with scope policies and OpenAPI docs | @ElnaraKanybek | Done |
| 5 | Frontend client | Build Create Profile and Edit Profile screens | @ElnaraKanybek | To do |
| 6 | Tests | Add unit and integration tests for profiles | @ElnaraKanybek | Done |

## Administer the category catalogue

**User story:** As a marketplace administrator, I want to add, rename, and retire categories, so that sellers can classify items and buyers can browse by category.

### Description
Categories are reference data seeded with six defaults. Delete is a soft delete (`IsActive = false`) so existing listings stay valid. Writes require `catalog.admin`.

### Acceptance criteria
- [ ] `GET /api/categories` and `GET /api/categories/{id}` are public; inactive categories are hidden unless `includeInactive=true`.
- [ ] `POST/PUT/DELETE /api/categories` require `catalog.admin` (403 otherwise); names are unique (409) and 2–50 characters (400).
- [ ] A slug is generated from the name (lowercase, hyphenated, ASCII letters/digits only).
- [ ] Delete marks the category inactive; listings in it remain readable.
- [ ] Frontend: category pickers on the create-listing and browse screens are populated from the API; an admin view lists, creates, edits, and retires categories.

### Tasks
- [x] Domain: Define Category entity, slug generation, and name rules
- [x] Data: Configure Categories table, seed data, and repository
- [x] Api: Add Category DTOs and CategoryService
- [x] Api: Expose Categories endpoints under the catalog.admin policy
- [ ] Frontend client: Build category picker and admin category management view
- [x] Tests: Add category service and endpoint tests

**Assignee:** @ElnaraKanybek

| # | Layer | Task | Assignee | Status |
|---|---|---|---|---|
| 1 | Domain | Define Category entity, slug generation, and name rules | @ElnaraKanybek | Done |
| 2 | Data | Configure Categories table, seed data, and repository | @ElnaraKanybek | Done |
| 3 | Api | Add Category DTOs and CategoryService | @ElnaraKanybek | Done |
| 4 | Api | Expose Categories endpoints under the catalog.admin policy | @ElnaraKanybek | Done |
| 5 | Frontend client | Build category picker and admin category management view | @ElnaraKanybek | To do |
| 6 | Tests | Add category service and endpoint tests | @ElnaraKanybek | Done |

## Post, edit, and remove listings, and lock them once sold

**User story:** As a seller, I want to post an item with a title, description, price, condition, category, and campus, and edit or remove it while it is unsold, so that buyers see accurate offers and the record of a sale cannot be rewritten.

### Description
Listings own item content; availability lives in Inventory. Creating a listing also creates its availability record in one transaction. Listings are soft-deleted via a global query filter. Sold listings are read-only.

### Acceptance criteria
- [ ] `POST /api/listings` (listings.write) creates a listing with the caller as seller and an `Available` availability record, atomically.
- [ ] Title 3–100, description ≤ 1000, price 0–100000, valid condition, active category, campus ≤ 50; violations return 400.
- [ ] Only the seller can update or delete (403 otherwise); deleting soft-deletes the listing and removes its availability record.
- [ ] Updating a sold listing returns 409 "This listing has been sold and can no longer be edited."; reserved listings remain editable.
- [ ] `GET /api/listings` (filter by seller/category/campus) and `GET /api/listings/{id}` are public.
- [ ] Frontend: Create/Edit Listing form with client-side hints and server error display; My Listings screen; edit is disabled for sold items.

### Tasks
- [x] Domain: Define Listing entity, validation, seller-ownership, and sold-lock rules
- [x] Data: Configure Listings table, soft-delete filter, indexes, and repository
- [x] Api: Add Listing DTOs and ListingService orchestration
- [x] Api: Expose Listings endpoints under listings.write with OpenAPI docs
- [ ] Frontend client: Build Create/Edit Listing, Listing Detail, and My Listings screens
- [x] Tests: Add listing service and end-to-end sold-lock tests

**Assignee:** @SafeGrind

| # | Layer | Task | Assignee | Status |
|---|---|---|---|---|
| 1 | Domain | Define Listing entity, validation, seller-ownership, and sold-lock rules | @SafeGrind | Done |
| 2 | Data | Configure Listings table, soft-delete filter, indexes, and repository | @SafeGrind | Done |
| 3 | Api | Add Listing DTOs and ListingService orchestration | @SafeGrind | Done |
| 4 | Api | Expose Listings endpoints under listings.write with OpenAPI docs | @SafeGrind | Done |
| 5 | Frontend client | Build Create/Edit Listing, Listing Detail, and My Listings screens | @SafeGrind | To do |
| 6 | Tests | Add listing service and end-to-end sold-lock tests | @SafeGrind | Done |

## Reserve, release, and mark items sold with an audit trail

**User story:** As a buyer, I want to place a time-limited hold on an item, and as a seller I want to mark it sold, so that two people never buy the same item and everyone can see its history.

### Description
Availability states: Available → Reserved → Sold, with Reserved → Available on release or expiry. Holds are 1–72 hours and expire lazily. Every transition writes `AvailabilityHistory`. Optimistic concurrency via row version.

### Acceptance criteria
- [ ] `POST /api/inventory/{id}/reserve` (inventory.write) reserves for the caller; sellers cannot reserve their own item (400); an already reserved item returns 409.
- [ ] Release is allowed for the seller or the reserving buyer only (403 otherwise); sell is allowed for the seller only.
- [ ] An expired hold is released automatically before any read or transition, and recorded in history.
- [ ] Two concurrent reservations cannot both succeed; the loser gets 409.
- [ ] Availability, batch availability, and history reads are public.
- [ ] Frontend: listing detail shows status and hold expiry; buyers can reserve/cancel; sellers can release or mark sold; a history timeline is shown.

### Tasks
- [x] Domain: Model the availability state machine and hold rules
- [x] Data: Configure availability tables, row-version concurrency, and repository
- [x] Api: Add Inventory DTOs and InventoryService orchestration
- [x] Api: Expose Inventory endpoints under inventory.write / catalog.admin
- [ ] Frontend client: Build reserve, release, and mark-sold actions with a history timeline
- [x] Tests: Add inventory service and lifecycle integration tests

**Assignee:** @SafeGrind

| # | Layer | Task | Assignee | Status |
|---|---|---|---|---|
| 1 | Domain | Model the availability state machine and hold rules | @SafeGrind | Done |
| 2 | Data | Configure availability tables, row-version concurrency, and repository | @SafeGrind | Done |
| 3 | Api | Add Inventory DTOs and InventoryService orchestration | @SafeGrind | Done |
| 4 | Api | Expose Inventory endpoints under inventory.write / catalog.admin | @SafeGrind | Done |
| 5 | Frontend client | Build reserve, release, and mark-sold actions with a history timeline | @SafeGrind | To do |
| 6 | Tests | Add inventory service and lifecycle integration tests | @SafeGrind | Done |

## Provide browse filter options and validate filter criteria

**User story:** As a buyer, I want consistent filter choices (condition, campus, price range, category), so that I can narrow results without guessing allowed values.

### Description
Filters owns the vocabulary (seeded conditions, campuses, price presets) and normalises user input (e.g. `good` → `Good`). Search uses it to validate criteria.

### Acceptance criteria
- [ ] `GET /api/filters/options` returns conditions, campuses, price ranges, and active categories, publicly.
- [ ] `POST /api/filters/validate` normalises casing and reports every error at once (negative prices, min > max, unknown condition/campus, inactive category).
- [ ] Frontend: the browse screen builds its filter controls from `/api/filters/options` and shows normalisation errors inline.

### Tasks
- [x] Domain: Define filter option and price preset entities
- [x] Data: Seed the filter vocabulary and add FilterRepository
- [x] Api: Add Filter DTOs and FilterService validation
- [x] Api: Expose public filter endpoints with OpenAPI docs
- [ ] Frontend client: Build the filter panel on the browse screen
- [x] Tests: Add filter validation tests

**Assignee:** @fwara07

| # | Layer | Task | Assignee | Status |
|---|---|---|---|---|
| 1 | Domain | Define filter option and price preset entities | @fwara07 | Done |
| 2 | Data | Seed the filter vocabulary and add FilterRepository | @fwara07 | Done |
| 3 | Api | Add Filter DTOs and FilterService validation | @fwara07 | Done |
| 4 | Api | Expose public filter endpoints with OpenAPI docs | @fwara07 | Done |
| 5 | Frontend client | Build the filter panel on the browse screen | @fwara07 | To do |
| 6 | Tests | Add filter validation tests | @fwara07 | Done |

## Search listings by keyword with filters, sorting, and paging

**User story:** As a buyer, I want to search for items by keyword and narrow by price, condition, category, and campus, sorted the way I choose, so that I quickly find what I need.

### Description
Search reads `Listings` directly (the one sanctioned cross-area read) with LIKE matching on title and description. Filters are validated through `IFilterService`.

### Acceptance criteria
- [ ] `GET /api/search` is public and matches all terms against title and description.
- [ ] Sort is `newest` (default), `price_asc`, or `price_desc`; anything else returns 400.
- [ ] Page ≥ 1 and page size 1–50, else 400; the response includes total count and total pages.
- [ ] Invalid filters return 400 with an `errors` array listing every problem.
- [ ] Soft-deleted listings never appear.
- [ ] Frontend: a search screen with a keyword box, filter panel, sort selector, result cards with snippet and price, and infinite scroll or pagination.

### Tasks
- [x] Domain: Define the search query model and sort/paging rules
- [x] Data: Implement SearchRepository over Listings
- [x] Api: Add Search DTOs and SearchService
- [x] Api: Expose the public search endpoint with OpenAPI docs
- [ ] Frontend client: Build the search screen and results list
- [ ] Tests: Add SearchService and SearchRules unit tests

**Assignee:** @fwara07

| # | Layer | Task | Assignee | Status |
|---|---|---|---|---|
| 1 | Domain | Define the search query model and sort/paging rules | @fwara07 | Done |
| 2 | Data | Implement SearchRepository over Listings | @fwara07 | Done |
| 3 | Api | Add Search DTOs and SearchService | @fwara07 | Done |
| 4 | Api | Expose the public search endpoint with OpenAPI docs | @fwara07 | Done |
| 5 | Frontend client | Build the search screen and results list | @fwara07 | To do |
| 6 | Tests | Add SearchService and SearchRules unit tests | @fwara07 | To do |

## Upload, reorder, and remove listing photos

**User story:** As a seller, I want to attach up to eight photos to my listing and choose their order, so that buyers can see the item before contacting me.

### Description
Images are stored through `IFileStorage` (local disk in development). Only JPEG, PNG, and WebP up to 5 MB are accepted, verified by file signature. Only the listing's seller can manage its photos.

### Acceptance criteria
- [ ] `POST /api/media/listings/{id}` (listings.write, seller only) accepts jpeg/png/webp ≤ 5 MB with a matching file signature; other files return 400.
- [ ] A listing holds at most 8 images (400 beyond that); unknown listing returns 404; non-seller returns 403.
- [ ] Reorder requires each image exactly once; delete removes the record and the file.
- [ ] Listing images and content are publicly readable.
- [ ] Frontend: the listing form lets the seller pick photos (camera or gallery), see upload progress, drag to reorder, and delete; the detail page shows a gallery.

### Tasks
- [x] Domain: Define MediaAsset entity and reuse the seller-only rule
- [x] Data: Configure media table, repository, and file storage abstraction
- [x] Api: Add Media DTOs and MediaService
- [x] Api: Expose Media endpoints under listings.write with OpenAPI docs
- [ ] Frontend client: Build photo picker, upload progress, reorder, and gallery
- [ ] Tests: Add MediaService unit tests and an upload integration test

**Assignee:** @fwara07

| # | Layer | Task | Assignee | Status |
|---|---|---|---|---|
| 1 | Domain | Define MediaAsset entity and reuse the seller-only rule | @fwara07 | Done |
| 2 | Data | Configure media table, repository, and file storage abstraction | @fwara07 | Done |
| 3 | Api | Add Media DTOs and MediaService | @fwara07 | Done |
| 4 | Api | Expose Media endpoints under listings.write with OpenAPI docs | @fwara07 | Done |
| 5 | Frontend client | Build photo picker, upload progress, reorder, and gallery | @fwara07 | To do |
| 6 | Tests | Add MediaService unit tests and an upload integration test | @fwara07 | To do |

## Message a seller about a listing

**User story:** As a buyer, I want to start a conversation with a seller about a specific listing and exchange messages, so that we can agree on price and a meeting place without sharing phone numbers.

### Description
One conversation per (listing, buyer). The conversation copies the listing's seller at creation. Only the two participants can read or post. Unread counts are tracked per reader.

### Acceptance criteria
- [ ] `POST /api/conversations` (messages.write) starts or reuses the caller's conversation for a listing; sellers cannot message about their own listing (400).
- [ ] Only participants can read, send, or mark read (403 otherwise); message body is 1–2000 characters.
- [ ] `GET /api/conversations` (messages.read) lists the caller's conversations with unread counts; messages are paged (page size ≤ 100).
- [ ] Concurrent duplicate starts return 409 instead of creating two conversations.
- [ ] Frontend: an inbox with unread badges, a chat screen per conversation, and a "Message seller" button on listing detail.

### Tasks
- [x] Domain: Define conversation and message entities with participant rules
- [x] Data: Configure conversations/messages tables and repositories
- [x] Api: Add Messaging DTOs and ConversationService
- [x] Api: Expose Conversation endpoints under messages.read / messages.write
- [ ] Frontend client: Build inbox, chat screen, and "Message seller" entry point
- [ ] Tests: Add ConversationService unit tests

**Assignee:** @ElnaraKanybek

| # | Layer | Task | Assignee | Status |
|---|---|---|---|---|
| 1 | Domain | Define conversation and message entities with participant rules | @ElnaraKanybek | Done |
| 2 | Data | Configure conversations/messages tables and repositories | @ElnaraKanybek | Done |
| 3 | Api | Add Messaging DTOs and ConversationService | @ElnaraKanybek | Done |
| 4 | Api | Expose Conversation endpoints under messages.read / messages.write | @ElnaraKanybek | Done |
| 5 | Frontend client | Build inbox, chat screen, and "Message seller" entry point | @ElnaraKanybek | To do |
| 6 | Tests | Add ConversationService unit tests | @ElnaraKanybek | To do |
