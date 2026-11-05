// Source of truth for Campusly's tracked work items (one User Story per service area, six layer tasks each).
// `node scripts/work-items/cli.mjs render` writes docs/work-items.md; `... create` publishes them as GitHub issues.
//
// Assignment: every story and task is assigned to exactly one GitHub user.
// `owners` maps each area to one member. A task may override with its own `owner`.

export const repo = 'ElnaraKanybek/Campusly';
export const projectTitle = 'Campusly – Milestone work items';

export const owners = {
  // Each member owns three areas end to end (Domain → Data → Api → client screens → tests).
  identity: 'SafeGrind',
  listings: 'SafeGrind',
  inventory: 'SafeGrind',
  users: 'ElnaraKanybek',
  categories: 'ElnaraKanybek',
  messaging: 'ElnaraKanybek',
  filters: 'fwara07',
  search: 'fwara07',
  media: 'fwara07',
  client: null // null = frontend tasks go to the area owner
};

// status: 'done' = implemented and verified in the current code base; 'open' = still to do.
const t = (layer, title, description, done, status = 'open', evidence = []) => ({ layer, title, description, done, status, evidence });

export const stories = [
  {
    area: 'identity',
    title: 'Secure the API with OAuth2 sign-in and scope-based authorization',
    story: 'As a student, I want to sign in once through the campus identity provider and have the marketplace act only on my behalf, so that nobody can post, reserve, or read messages as me.',
    context: 'The API is an OAuth 2.0 resource server. Keycloak (realm `campusly`) issues RS256 access tokens via the authorization-code flow with PKCE. The API validates them with the ASP.NET Core JWT bearer handler and enforces one named policy per scope. Full design: `docs/authentication.md`.',
    acceptance: [
      'A protected request without a bearer token returns 401 with `WWW-Authenticate: Bearer`.',
      'Expired, wrong-issuer, wrong-audience, badly signed, unsigned, malformed, or subject-less tokens return 401.',
      'A valid token lacking the endpoint\'s scope returns 403; the required scope grants access while a different scope does not.',
      'Every controller action is explicitly `[AllowAnonymous]` or `[Authorize(Policy = ...)]`; a fallback policy protects anything unmarked.',
      'Authority/audience are configurable per environment; no signing keys, client secrets, or admin passwords are committed.',
      'The caller identity comes only from the token `sub`; no request body/query/header field identifies the acting user.',
      'Frontend: the client signs in with code + PKCE as public client `campusly-client` (no client secret, no password form in the app) and attaches the access token to API calls; a 401 sends the user back to sign-in.'
    ],
    tasks: [
      t('Domain', 'Add ownership and participant rules used by authorization',
        'Pure rules that enforce resource ownership on top of scopes: `ListingRules.EnsureSeller`, `ConversationRules.EnsureParticipant`, `UserRules.EnsureSelf`, plus seller/buyer rules in `AvailabilityRules`.',
        ['Rules throw `ForbiddenException` with a user-facing message', 'No ASP.NET Core or EF Core dependency in Domain'], 'done',
        ['src/CampusMarketplace.Domain/Services/ListingRules.cs', 'src/CampusMarketplace.Domain/Services/UserRules.cs']),
      t('Data', 'Link profiles to identity-provider subjects and drop local credential tables',
        'Add `UserProfile.IdentitySubject` (unique, filtered index), `IUserRepository.GetBySubject`, and migration `ReplaceLocalAuthWithIdentityProvider` that removes `Credentials`, `RefreshSessions`, `PasswordResetTokens`.',
        ['Migration applies cleanly on a fresh and on an existing database', '`dotnet ef migrations has-pending-model-changes` reports none'], 'done',
        ['src/CampusMarketplace.Data/Migrations/*ReplaceLocalAuthWithIdentityProvider.cs']),
      t('Api', 'Configure JWT bearer authentication, scope policies, and ICurrentUser',
        '`AddJwtBearer` with Authority/Audience from configuration, `MapInboundClaims = false`, strict validation parameters, `sub` required; one policy per scope in `Scopes.cs`; fallback policy; `ICurrentUser` reads `sub`/`email`; `IUserService.RequireCurrent()`. Remove the legacy `/api/auth` area.',
        ['`UseAuthentication()` runs before `UseAuthorization()`', 'App refuses to start without Authority/Audience', 'No hand-rolled token parsing'], 'done',
        ['src/CampusMarketplace.Api/Authorization/AuthenticationSetup.cs', 'src/CampusMarketplace.Api/Authorization/Scopes.cs']),
      t('Api', 'Apply policies to every endpoint and publish them in OpenAPI',
        'Mark each action public or protected with the least-privilege scope; Swagger UI gets an OAuth2 code + PKCE Authorize button; each protected operation lists its scope and 401/403 responses; provide `docker-compose.yml`, the realm export, and `scripts/get-dev-token.ps1`.',
        ['Endpoint → policy table in `docs/authentication.md` matches `docs/swagger.json`', '`.http` file uses bearer tokens'], 'done',
        ['docs/authentication.md', 'deploy/keycloak/campusly-realm.json']),
      t('Client', 'Implement sign-in/sign-out with authorization code + PKCE in the client',
        'Use the platform OIDC library (expo-auth-session for React Native, or AddOpenIdConnect with `UsePkce = true` for ASP.NET Core) against realm `campusly`, client `campusly-client`; request only the scopes each screen needs; store tokens in secure storage; attach `Authorization: Bearer`; on first sign-in route to "create profile".',
        ['No password field or client secret in the client', '401 from the API triggers re-authentication', 'Sign-out ends the Keycloak session']),
      t('Tests', 'Add automated tests for authentication and authorization',
        'Integration tests with real RS256 tokens through the production JWT handler (`TestTokens`): 401 without/with invalid tokens, 403 on missing scope, scope grants access, public endpoints stay public, identity from token not body.',
        ['All cases in `AuthorizationTests` pass', 'Mutation check: disabling issuer/audience validation makes the matching tests fail'], 'done',
        ['tests/CampusMarketplace.IntegrationTests/AuthorizationTests.cs'])
    ]
  },
  {
    area: 'users',
    title: 'Create and manage my marketplace profile',
    story: 'As a signed-in student, I want to create and edit my marketplace profile (name, campus, contact details), so that buyers and sellers know who they are dealing with.',
    context: 'Profiles live in the Users area and are linked 1:1 to the identity-provider subject. Email comes from the token. Inactive profiles are treated as not found everywhere. Others see only a public summary (name, campus).',
    acceptance: [
      '`POST /api/users` (users.write) creates the caller\'s profile using the token\'s subject and email; a second attempt returns 409.',
      '`GET /api/users/me` (users.read) returns the caller\'s profile, or 404 with guidance if none exists.',
      'A user can update or deactivate only their own profile; changing someone else\'s returns 403.',
      'Names ≤ 50, campus required ≤ 50, phone ≤ 20, bio ≤ 500; violations return 400 with `{ error }`.',
      '`GET /api/users/{id}/summary` is public and exposes only name and campus.',
      'Frontend: a first-run "Create profile" screen and an "Edit profile" screen show validation errors from the API and reflect saved changes.'
    ],
    tasks: [
      t('Domain', 'Define UserProfile and profile validation rules',
        '`UserProfile` entity with `IdentitySubject`; `UserRules.ValidateProfile`, `ValidateEmail`, `NormalizeEmail`, `EnsureSelf`.',
        ['Rules are pure and covered by unit tests'], 'done', ['src/CampusMarketplace.Domain/Services/UserRules.cs']),
      t('Data', 'Configure Users table and repository lookups',
        '`UserProfileConfiguration` (unique Email, unique IdentitySubject), `UserRepository` with `GetById`, `GetByEmail`, `GetBySubject`, `GetAllActive`.',
        ['List reads use `AsNoTracking()`', 'Each write calls `SaveChangesAsync`'], 'done', ['src/CampusMarketplace.Data/Repositories/UserRepository.cs']),
      t('Api', 'Add profile DTOs and UserService orchestration',
        '`CreateUserRequest`/`UpdateUserRequest`/`UserItemDto`/`UserSummaryDto`; `UserService.Create` (subject + email from token), `Update`/`Delete` (self only), `GetCurrent`/`RequireCurrent`.',
        ['Service returns models, never DTOs', 'Duplicate subject/email → `ConflictException`'], 'done', ['src/CampusMarketplace.Api/Services/UserService.cs']),
      t('Api', 'Expose Users endpoints with scope policies and OpenAPI docs',
        '`UsersController`: list/get (users.read), `me` (users.read), summary (public), create/update/delete (users.write); exception → status mapping; `.http` requests.',
        ['Swagger shows the scope per operation', '`.http` covers 200/201/403/404'], 'done', ['src/CampusMarketplace.Api/Controllers/UsersController.cs']),
      t('Client', 'Build Create Profile and Edit Profile screens',
        'Screens bound to `POST /api/users`, `GET /api/users/me`, `PUT /api/users/{id}`; show field errors from `{ error }`; show public seller summary on listing pages.',
        ['First sign-in without a profile lands on Create Profile', 'Saved edits are visible after reload']),
      t('Tests', 'Add unit and integration tests for profiles',
        '`UserServiceTests` (subject/email linking, duplicate profile, self-only update/delete, inactive handling) and integration tests for `GET /api/users/me`.',
        ['Tests named `Method_Scenario_Outcome`'], 'done', ['tests/CampusMarketplace.UnitTests/Services/UserServiceTests.cs'])
    ]
  },
  {
    area: 'categories',
    title: 'Administer the category catalogue',
    story: 'As a marketplace administrator, I want to add, rename, and retire categories, so that sellers can classify items and buyers can browse by category.',
    context: 'Categories are reference data seeded with six defaults. Delete is a soft delete (`IsActive = false`) so existing listings stay valid. Writes require `catalog.admin`.',
    acceptance: [
      '`GET /api/categories` and `GET /api/categories/{id}` are public; inactive categories are hidden unless `includeInactive=true`.',
      '`POST/PUT/DELETE /api/categories` require `catalog.admin` (403 otherwise); names are unique (409) and 2–50 characters (400).',
      'A slug is generated from the name (lowercase, hyphenated, ASCII letters/digits only).',
      'Delete marks the category inactive; listings in it remain readable.',
      'Frontend: category pickers on the create-listing and browse screens are populated from the API; an admin view lists, creates, edits, and retires categories.'
    ],
    tasks: [
      t('Domain', 'Define Category entity, slug generation, and name rules',
        '`Category` entity; `CategoryRules.Validate` and `GenerateSlug`.', ['Slug rules covered by `CategoryRulesTests`'], 'done',
        ['src/CampusMarketplace.Domain/Services/CategoryRules.cs']),
      t('Data', 'Configure Categories table, seed data, and repository',
        '`CategoryConfiguration` (unique Name and Slug, six seeded rows), `CategoryRepository`.', ['Seed data present after a fresh migration'], 'done',
        ['src/CampusMarketplace.Data/Configurations/CategoryConfiguration.cs']),
      t('Api', 'Add Category DTOs and CategoryService',
        'Create/update/soft-delete with duplicate-name conflict detection.', ['Service unit-tested'], 'done', ['src/CampusMarketplace.Api/Services/CategoryService.cs']),
      t('Api', 'Expose Categories endpoints under the catalog.admin policy',
        'Public reads, admin writes, OpenAPI annotations, `.http` requests with an admin token.', ['403 for non-admin tokens'], 'done',
        ['src/CampusMarketplace.Api/Controllers/CategoriesController.cs']),
      t('Client', 'Build category picker and admin category management view',
        'Reusable category picker (active categories) for listing and browse screens; admin view gated on the `catalog.admin` scope.',
        ['Picker hides inactive categories', 'Admin actions show API errors']),
      t('Tests', 'Add category service and endpoint tests',
        '`CategoryServiceTests`, `CategoryRulesTests`, and integration coverage of admin vs non-admin writes.', ['All pass in CI'], 'done',
        ['tests/CampusMarketplace.UnitTests/Services/CategoryServiceTests.cs'])
    ]
  },
  {
    area: 'listings',
    title: 'Post, edit, and remove listings, and lock them once sold',
    story: 'As a seller, I want to post an item with a title, description, price, condition, category, and campus, and edit or remove it while it is unsold, so that buyers see accurate offers and the record of a sale cannot be rewritten.',
    context: 'Listings own item content; availability lives in Inventory. Creating a listing also creates its availability record in one transaction. Listings are soft-deleted via a global query filter. Sold listings are read-only.',
    acceptance: [
      '`POST /api/listings` (listings.write) creates a listing with the caller as seller and an `Available` availability record, atomically.',
      'Title 3–100, description ≤ 1000, price 0–100000, valid condition, active category, campus ≤ 50; violations return 400.',
      'Only the seller can update or delete (403 otherwise); deleting soft-deletes the listing and removes its availability record.',
      'Updating a sold listing returns 409 "This listing has been sold and can no longer be edited."; reserved listings remain editable.',
      '`GET /api/listings` (filter by seller/category/campus) and `GET /api/listings/{id}` are public.',
      'Frontend: Create/Edit Listing form with client-side hints and server error display; My Listings screen; edit is disabled for sold items.'
    ],
    tasks: [
      t('Domain', 'Define Listing entity, validation, seller-ownership, and sold-lock rules',
        '`Listing` entity, `ItemCondition` enum, `ListingRules.Validate`, `EnsureSeller`, `EnsureEditable`.', ['Covered by `ListingRulesTests`'], 'done',
        ['src/CampusMarketplace.Domain/Services/ListingRules.cs']),
      t('Data', 'Configure Listings table, soft-delete filter, indexes, and repository',
        '`ListingConfiguration` (precision, enum as string, indexes on seller/category/campus/price, `HasQueryFilter(!IsDeleted)`), `ListingRepository`, `UnitOfWork`.',
        ['Money uses `HasPrecision(10, 2)`'], 'done', ['src/CampusMarketplace.Data/Configurations/ListingConfiguration.cs']),
      t('Api', 'Add Listing DTOs and ListingService orchestration',
        'Create (category + current seller + availability in one transaction), update (seller only, not sold), delete (seller only, soft delete + availability removal).',
        ['Multi-area writes use `IUnitOfWork.InTransaction`'], 'done', ['src/CampusMarketplace.Api/Services/ListingService.cs']),
      t('Api', 'Expose Listings endpoints under listings.write with OpenAPI docs',
        'Public reads; create/update/delete under `listings.write`; 400/403/404/409 mapping; `.http` sold-listing scenario.',
        ['Swagger documents 409 on update'], 'done', ['src/CampusMarketplace.Api/Controllers/ListingsController.cs']),
      t('Client', 'Build Create/Edit Listing, Listing Detail, and My Listings screens',
        'Form bound to the listing contract with condition/category/campus pickers; detail page with photos and availability badge; My Listings with edit/delete and read-only sold items.',
        ['Server validation errors are shown next to the form', 'Sold listings show no edit action']),
      t('Tests', 'Add listing service and end-to-end sold-lock tests',
        '`ListingServiceTests` (validation, seller from token, ownership, sold lock) and integration `UpdateListing_AfterSale_Returns409`.', ['All pass'], 'done',
        ['tests/CampusMarketplace.UnitTests/Services/ListingServiceTests.cs'])
    ]
  },
  {
    area: 'inventory',
    title: 'Reserve, release, and mark items sold with an audit trail',
    story: 'As a buyer, I want to place a time-limited hold on an item, and as a seller I want to mark it sold, so that two people never buy the same item and everyone can see its history.',
    context: 'Availability states: Available → Reserved → Sold, with Reserved → Available on release or expiry. Holds are 1–72 hours and expire lazily. Every transition writes `AvailabilityHistory`. Optimistic concurrency via row version.',
    acceptance: [
      '`POST /api/inventory/{id}/reserve` (inventory.write) reserves for the caller; sellers cannot reserve their own item (400); an already reserved item returns 409.',
      'Release is allowed for the seller or the reserving buyer only (403 otherwise); sell is allowed for the seller only.',
      'An expired hold is released automatically before any read or transition, and recorded in history.',
      'Two concurrent reservations cannot both succeed; the loser gets 409.',
      'Availability, batch availability, and history reads are public.',
      'Frontend: listing detail shows status and hold expiry; buyers can reserve/cancel; sellers can release or mark sold; a history timeline is shown.'
    ],
    tasks: [
      t('Domain', 'Model the availability state machine and hold rules',
        '`ItemAvailability`, `AvailabilityHistory`, `AvailabilityStatus`; `AvailabilityRules.Reserve/Release/Sell/ExpireReservation` taking `DateTime now`.',
        ['Covered by `AvailabilityRulesTests`'], 'done', ['src/CampusMarketplace.Domain/Services/AvailabilityRules.cs']),
      t('Data', 'Configure availability tables, row-version concurrency, and repository',
        '`ItemAvailabilityConfiguration`, `AvailabilityHistoryConfiguration`, `InventoryRepository` (update with history in one save, reload on conflict).',
        ['`DbUpdateConcurrencyException` surfaces to the service'], 'done', ['src/CampusMarketplace.Data/Repositories/InventoryRepository.cs']),
      t('Api', 'Add Inventory DTOs and InventoryService orchestration',
        'Reserve/release/sell as the current user, lazy expiry on reads, concurrency → 409, batch lookups (≤ 100 ids).', ['No acting-user ids in requests'], 'done',
        ['src/CampusMarketplace.Api/Services/InventoryService.cs']),
      t('Api', 'Expose Inventory endpoints under inventory.write / catalog.admin',
        'Public reads; reserve/release/sell under `inventory.write`; direct create/delete under `catalog.admin`; OpenAPI and `.http` scenarios.', ['403/409 documented'], 'done',
        ['src/CampusMarketplace.Api/Controllers/InventoryController.cs']),
      t('Client', 'Build reserve, release, and mark-sold actions with a history timeline',
        'Status badge with hold countdown on listing detail; buyer Reserve and Cancel hold; seller Release and Mark sold; history list.',
        ['Buttons reflect who the caller is and the current status', '409 shows "someone else just reserved it"']),
      t('Tests', 'Add inventory service and lifecycle integration tests',
        '`InventoryServiceTests` and integration flow reserve → edit → buyer-cannot-sell → sell.', ['All pass'], 'done',
        ['tests/CampusMarketplace.UnitTests/Services/InventoryServiceTests.cs'])
    ]
  },
  {
    area: 'filters',
    title: 'Provide browse filter options and validate filter criteria',
    story: 'As a buyer, I want consistent filter choices (condition, campus, price range, category), so that I can narrow results without guessing allowed values.',
    context: 'Filters owns the vocabulary (seeded conditions, campuses, price presets) and normalises user input (e.g. `good` → `Good`). Search uses it to validate criteria.',
    acceptance: [
      '`GET /api/filters/options` returns conditions, campuses, price ranges, and active categories, publicly.',
      '`POST /api/filters/validate` normalises casing and reports every error at once (negative prices, min > max, unknown condition/campus, inactive category).',
      'Frontend: the browse screen builds its filter controls from `/api/filters/options` and shows normalisation errors inline.'
    ],
    tasks: [
      t('Domain', 'Define filter option and price preset entities',
        '`FilterOption`, `FilterOptionType`, `PriceRangePreset`, `FilterValidationResult`.', ['Enums persist as strings'], 'done',
        ['src/CampusMarketplace.Domain/Entities/FilterOption.cs']),
      t('Data', 'Seed the filter vocabulary and add FilterRepository',
        '`FilterOptionConfiguration` and `PriceRangePresetConfiguration` with seed data; `FilterRepository`.', ['Unique (Type, Value)'], 'done',
        ['src/CampusMarketplace.Data/Configurations/FilterOptionConfiguration.cs']),
      t('Api', 'Add Filter DTOs and FilterService validation',
        'Aggregate options; `ValidateCriteria` collects all errors and returns normalised values.', ['Category check via `ICategoryService`'], 'done',
        ['src/CampusMarketplace.Api/Services/FilterService.cs']),
      t('Api', 'Expose public filter endpoints with OpenAPI docs',
        '`FiltersController` (all `[AllowAnonymous]`), `.http` valid and invalid examples.', ['Swagger lists them as public'], 'done',
        ['src/CampusMarketplace.Api/Controllers/FiltersController.cs']),
      t('Client', 'Build the filter panel on the browse screen',
        'Condition, campus, category, and price-range controls populated from the API; state passed to search.', ['No hard-coded vocab in the client']),
      t('Tests', 'Add filter validation tests',
        '`FilterServiceTests` (normalisation, multiple errors, inactive category) and a public-endpoint integration test.', ['All pass'], 'done',
        ['tests/CampusMarketplace.UnitTests/Services/FilterServiceTests.cs'])
    ]
  },
  {
    area: 'search',
    title: 'Search listings by keyword with filters, sorting, and paging',
    story: 'As a buyer, I want to search for items by keyword and narrow by price, condition, category, and campus, sorted the way I choose, so that I quickly find what I need.',
    context: 'Search reads `Listings` directly (the one sanctioned cross-area read) with LIKE matching on title and description. Filters are validated through `IFilterService`.',
    acceptance: [
      '`GET /api/search` is public and matches all terms against title and description.',
      'Sort is `newest` (default), `price_asc`, or `price_desc`; anything else returns 400.',
      'Page ≥ 1 and page size 1–50, else 400; the response includes total count and total pages.',
      'Invalid filters return 400 with an `errors` array listing every problem.',
      'Soft-deleted listings never appear.',
      'Frontend: a search screen with a keyword box, filter panel, sort selector, result cards with snippet and price, and infinite scroll or pagination.'
    ],
    tasks: [
      t('Domain', 'Define the search query model and sort/paging rules',
        '`SearchQuery`, `PagedResult<T>`, `SearchRules.NormalizeSort` and `Validate`.', ['Rules are pure'], 'done',
        ['src/CampusMarketplace.Domain/Services/SearchRules.cs']),
      t('Data', 'Implement SearchRepository over Listings',
        '`SearchRepository` builds the LIKE/filters/sort/paging query with `AsNoTracking()`.', ['Respects the soft-delete query filter'], 'done',
        ['src/CampusMarketplace.Data/Repositories/SearchRepository.cs']),
      t('Api', 'Add Search DTOs and SearchService',
        '`SearchListingsRequest`, `SearchResultItemDto` (150-char snippet), `PagedResultDto`; filter validation via `IFilterService`.', ['Throws `FilterValidationFailedException` with all errors'], 'done',
        ['src/CampusMarketplace.Api/Services/SearchService.cs']),
      t('Api', 'Expose the public search endpoint with OpenAPI docs',
        '`SearchController` with query parameters, 400 with `errors`; `.http` examples.', ['Documented in Swagger'], 'done',
        ['src/CampusMarketplace.Api/Controllers/SearchController.cs']),
      t('Client', 'Build the search screen and results list',
        'Keyword box with debounce, filter panel, sort selector, result cards, paging; empty and error states.', ['Shows API filter errors', 'Paging uses `totalPages`']),
      t('Tests', 'Add SearchService and SearchRules unit tests',
        'No unit tests exist yet for search. Cover sort normalisation, invalid sort/page/pageSize, filter errors propagated as `FilterValidationFailedException`, and term splitting.',
        ['`SearchServiceTests.cs` and `SearchRulesTests.cs` added', 'Integration test for a keyword + filter query'])
    ]
  },
  {
    area: 'media',
    title: 'Upload, reorder, and remove listing photos',
    story: 'As a seller, I want to attach up to eight photos to my listing and choose their order, so that buyers can see the item before contacting me.',
    context: 'Images are stored through `IFileStorage` (local disk in development). Only JPEG, PNG, and WebP up to 5 MB are accepted, verified by file signature. Only the listing\'s seller can manage its photos.',
    acceptance: [
      '`POST /api/media/listings/{id}` (listings.write, seller only) accepts jpeg/png/webp ≤ 5 MB with a matching file signature; other files return 400.',
      'A listing holds at most 8 images (400 beyond that); unknown listing returns 404; non-seller returns 403.',
      'Reorder requires each image exactly once; delete removes the record and the file.',
      'Listing images and content are publicly readable.',
      'Frontend: the listing form lets the seller pick photos (camera or gallery), see upload progress, drag to reorder, and delete; the detail page shows a gallery.'
    ],
    tasks: [
      t('Domain', 'Define MediaAsset entity and reuse the seller-only rule',
        '`MediaAsset`, `MediaContent`; seller check via `ListingRules.EnsureSeller`.', ['No I/O in Domain'], 'done',
        ['src/CampusMarketplace.Domain/Entities/MediaAsset.cs']),
      t('Data', 'Configure media table, repository, and file storage abstraction',
        '`MediaAssetConfiguration`, `MediaRepository`, `IFileStorage`/`LocalFileStorage` (root path injected by the host).', ['Data has no ASP.NET Core dependency'], 'done',
        ['src/CampusMarketplace.Data/Repositories/LocalFileStorage.cs']),
      t('Api', 'Add Media DTOs and MediaService',
        'Upload with type/size/signature checks and file cleanup on failure, reorder, delete; uploader from the token.', ['Limits come from the `Media` config section'], 'done',
        ['src/CampusMarketplace.Api/Services/MediaService.cs']),
      t('Api', 'Expose Media endpoints under listings.write with OpenAPI docs',
        'Multipart upload, reorder, delete under `listings.write`; public reads; `.http` upload sample.', ['403/404 mapped'], 'done',
        ['src/CampusMarketplace.Api/Controllers/MediaController.cs']),
      t('Client', 'Build photo picker, upload progress, reorder, and gallery',
        'Image picker with client-side size/type pre-check, multipart upload with bearer token, drag-to-reorder, delete, and a gallery on listing detail.',
        ['Rejected files show the API message']),
      t('Tests', 'Add MediaService unit tests and an upload integration test',
        'No tests exist yet for media. Cover type/size/signature validation, 8-image limit, seller-only upload/reorder/delete, and file cleanup when the DB insert fails.',
        ['`MediaServiceTests.cs` added', 'Integration test uploads `docs/sample-images/textbook.jpg`'])
    ]
  },
  {
    area: 'messaging',
    title: 'Message a seller about a listing',
    story: 'As a buyer, I want to start a conversation with a seller about a specific listing and exchange messages, so that we can agree on price and a meeting place without sharing phone numbers.',
    context: 'One conversation per (listing, buyer). The conversation copies the listing\'s seller at creation. Only the two participants can read or post. Unread counts are tracked per reader.',
    acceptance: [
      '`POST /api/conversations` (messages.write) starts or reuses the caller\'s conversation for a listing; sellers cannot message about their own listing (400).',
      'Only participants can read, send, or mark read (403 otherwise); message body is 1–2000 characters.',
      '`GET /api/conversations` (messages.read) lists the caller\'s conversations with unread counts; messages are paged (page size ≤ 100).',
      'Concurrent duplicate starts return 409 instead of creating two conversations.',
      'Frontend: an inbox with unread badges, a chat screen per conversation, and a "Message seller" button on listing detail.'
    ],
    tasks: [
      t('Domain', 'Define conversation and message entities with participant rules',
        '`Conversation`, `Message`, `ConversationWithUnread`; `ConversationRules.ValidateStart`, `ValidateBody`, `EnsureParticipant`.', ['Rules are pure'], 'done',
        ['src/CampusMarketplace.Domain/Services/ConversationRules.cs']),
      t('Data', 'Configure conversations/messages tables and repositories',
        'Unique (ListingId, BuyerId), cascade messages, `ConversationRepository` (with unread counts), `MessageRepository` (paging, mark read).', ['Indexes support inbox and paging queries'], 'done',
        ['src/CampusMarketplace.Data/Repositories/ConversationRepository.cs']),
      t('Api', 'Add Messaging DTOs and ConversationService',
        'Start/reuse, send, page, mark read as the current user; duplicate start → 409.', ['No sender/reader ids in requests'], 'done',
        ['src/CampusMarketplace.Api/Services/ConversationService.cs']),
      t('Api', 'Expose Conversation endpoints under messages.read / messages.write',
        '`ConversationsController` with least-privilege scopes, OpenAPI, `.http` scenario.', ['403 for non-participants'], 'done',
        ['src/CampusMarketplace.Api/Controllers/ConversationsController.cs']),
      t('Client', 'Build inbox, chat screen, and "Message seller" entry point',
        'Inbox list with unread badges, chat view with paging and send box, mark-read when opened, button on listing detail.', ['Polling or refresh keeps the chat current']),
      t('Tests', 'Add ConversationService unit tests',
        'An integration test covers buyer/seller exchange and outsider 403; add unit tests for start/reuse, seller-cannot-message-own-listing, body limits, duplicate-start conflict, and mark read.',
        ['`ConversationServiceTests.cs` added'])
    ]
  }
];
