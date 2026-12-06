# Campus Marketplace — Architecture Notes (Milestone 1)

> **Milestone 5 update:** Section 2 ("Why a single application") is superseded by [`docs/milestone-5-architecture.md`](milestone-5-architecture.md), which splits Campusly into three independently runnable .NET services (`Catalog`, `Listings`, and `Messaging`) with separate databases, shared `CampusMarketplace.Contracts`, and HTTP boundaries.

## 1. Overview

Campus Marketplace lets students buy and sell used items on campus: textbooks, calculators, dorm furniture, lab kits. A seller registers, lists an item with a photo, and buyers find it through search, message the seller, reserve it, and complete the sale. Milestone 1 delivers the back end for that flow as a single ASP.NET Core Web API (.NET 10) with one SQL Server database. There is no user interface yet; every capability is exercised through HTTP and documented with Swagger.

The project follows the layered structure of our Assignment 1 Web API. Controllers receive request DTOs, call a service interface, and translate the returned models into response DTOs with the `ToDto()` extension methods in `Controllers/DtoMappings.cs`. Services hold every business rule and validation and throw `InvalidOperationException` for rule violations, exactly as `BookService` did; they return models, not DTOs. Repositories do data access only, through one EF Core `DbContext` that replaces Assignment 1's JSON files. A small `Exceptions/` folder adds the few exception types that controllers translate into `403`, `404`, `409`, and `423` responses.

## 2. Why a single application

An earlier iteration of this milestone split the same functionality into nine independently deployed services, each with its own database. We consolidated it into one application because, at our scale, the costs of distribution outweighed its benefits. Nine processes, nine ports, and nine databases had to be started and kept healthy for any end-to-end test. Consistency across services needed compensating actions and best-effort calls. The search index could drift from the listings it described. And every cross-area rule depended on a network call that could fail.

In one process with one database, these problems go away. Cross-area rules are ordinary method calls. Operations that span areas run in one database transaction. Search queries the listings themselves, so it is always current. The application starts with a single `dotnet run` or F5.

We did not give up the modular design. The code is still organised by business capability, and those boundaries are what would let us extract a service later if one area needed to scale or deploy independently.

## 3. Feature areas and boundaries

Each area owns a controller, a service interface and implementation, one or more repositories, and its tables. Another area may use it only through its service interface, never through its repository or tables directly. The one deliberate exception is Search, whose repository reads the `Listings` table directly (read-only) so results are always current; if Listings were ever extracted, that read is the edge to replace with a service call or a read model.

**Users** (`/api/users`) owns user profiles: name, campus, contact details, and whether the account is active. It never stores passwords. Inactive users are reported as not found, which gives every other area a single rule for "does this person exist".

**Authentication** is not an area of this API. Following Lecture 09, the API is an OAuth 2.0 resource server: Keycloak (an OpenID Connect provider) owns sign-up, sign-in, passwords, refresh and reset, and issues RS256 access tokens. The API validates them with the ASP.NET Core JWT bearer handler and enforces one named policy per scope (`users.read`, `listings.write`, `messages.read`, …). The caller is the token's `sub`, linked to a profile through `UserProfile.IdentitySubject`. An earlier in-API credential store was removed for this. See `docs/authentication.md` for the flow, validation settings, endpoint-to-policy map, and test results.

**Categories** (`/api/categories`) owns the category catalogue as reference data. Deletion is a soft delete so existing listings stay valid.

**Listings** (`/api/listings`) owns listing content: title, description, price, condition, category, seller, and campus. It validates the category and seller through their services, and creates or removes the item's availability record in the same transaction as the listing change.

**Inventory/Availability** (`/api/inventory`) owns each item's lifecycle state (Available, Reserved, Sold), the rules for who may change it, and an audit history of every transition. It uses a SQL Server row version for optimistic concurrency, so two buyers cannot both reserve the same item. We kept it separate from Listings because availability changes often and concurrently, while listing content changes rarely. Separating them means a reservation never locks or rewrites listing content.

**Filters** (`/api/filters`) owns the filter vocabulary (valid conditions, campuses, and price presets) and the rules for validating and normalising filter input such as `good` → `Good`. It stores no listings.

**Search** (`/api/search`) owns the query logic over listings: terms, filters, sorting, and paging. It asks Filters to validate and normalise its filter parameters, so search and any future browse page share the same vocabulary.

**Images/Media** (`/api/media`) owns image files and their metadata. File-system access sits behind `IFileStorage` in the repositories folder, so the service never touches `System.IO` directly and storage could move to blob storage without changing business logic.

**Messaging** (`/api/conversations`) owns buyer/seller conversations, messages, and read state. It copies the listing's `SellerId` when a conversation starts, so later edits to the listing do not change who is in the conversation.

## 4. Data

All areas share the `CampusMarketplace` database on SQL Server LocalDB, managed by one `CampusMarketplaceDbContext` and one migration history. Because the data lives in one database, relationships that matter are enforced by foreign keys: a credential belongs to a user profile, a listing belongs to a category and a seller, and a message belongs to a conversation. Listing references from Inventory, Media, and Messaging are plain columns, because listings are soft-deleted and a hard foreign key would conflict with the soft-delete query filter.

Money is `decimal(10,2)`. Enums are stored and serialised as strings. All timestamps are UTC; a value converter marks values read back from SQL Server as UTC so JSON always carries the `Z` suffix. Reference data (categories, conditions, campuses, price presets) is seeded with `HasData`, and migrations are applied automatically on startup in Development.

## 5. Transactions and consistency

Two operations span more than one area and run inside `IUnitOfWork.InTransaction`. This wraps an EF Core database transaction and clears the change tracker if the work fails.

Creating a listing saves the listing and its `Available` availability record together. Deleting a listing soft-deletes it and removes its availability record together. Registration creates the user profile and the credential together, so a failure can never leave a profile without a way to log in.

Search reads the listings table directly and excludes soft-deleted listings, so a newly created, edited, or deleted listing is reflected in search results immediately.

## 6. API conventions

Every area uses `[ApiController]` with `[Route("api/[controller]")]`, returns `201 Created` from creates via `CreatedAtAction`, `200` from updates, and `204` from deletes. Business-rule violations return `400 { "error": "..." }`, missing resources `404`, rule conflicts such as selling an already-sold item `409`, participant or ownership violations `403`. A missing or invalid access token returns `401`, and a valid token without the endpoint's scope returns `403`. JSON uses camelCase with enums as strings. Swagger UI is at `/swagger`; a copy of the OpenAPI document is saved in `docs/swagger.json`, and every request is exercised in `src/CampusMarketplace.Api/CampusMarketplace.Api.http`. `GET /health` reports whether the database is reachable.

## 7. Known gaps and Milestone 2 candidates

Authentication and scope-based authorization are in place (`docs/authentication.md`). One gap remains: in the development realm any user may request `catalog.admin`. A production realm should grant it only to an admin role or group.

Deleting a listing does not delete its images. `POST /api/inventory` is still exposed for testing and does not check that the listing exists. Listings do not validate the campus against the filter vocabulary. Search uses `LIKE` matching, which is fine for a campus-sized catalogue but would move to SQL Server full-text search if the catalogue grew. Operational candidates are Docker Compose for the API and SQL Server, and moving image storage from local disk to blob storage.
