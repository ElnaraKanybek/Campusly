# Campusly

Campus marketplace where students buy and sell used items. The application is composed of three independently
runnable ASP.NET Core APIs (Catalog, Listings, and Messaging) and an ASP.NET Core Razor Pages client.
See `CLAUDE.md` for the architecture and conventions, and
[`docs/milestone-3-architecture-and-reflection.md`](docs/milestone-3-architecture-and-reflection.md) for the
Milestone 3 architecture, how the work was divided, and the reflection on agents and review gates.

## Run it locally

Prerequisites: .NET 10 SDK, SQL Server LocalDB, and a Keycloak realm `campusly` on
`http://localhost:8080` (the API validates its tokens; the client signs users in through it).

```powershell
dotnet tool restore
aspire run --project src/CampusMarketplace.AppHost  # Aspire dashboard and all local resources
dotnet run --project src/CampusMarketplace.Catalog.Api
dotnet run --project src/CampusMarketplace.Listings.Api
dotnet run --project src/CampusMarketplace.Messaging.Api
dotnet run --project src/CampusMarketplace.Client   # Client: http://localhost:5100
```

The AppHost uses stable resource names: `catalog`, `listings`, `messaging`, `client`, `catalog-db`,
`listings-db`, and `messaging-db`. SQL Server data is persisted in the `campusly-catalog-data`,
`campusly-listings-data`, and `campusly-messaging-data` volumes. Each API can also be started directly;
the AppHost is a local orchestrator, not a runtime dependency. API database health is available at `/health`
and the shared liveness check is available at `/alive`.

The client's home, search and listing-detail pages work without Keycloak. Inbox, My listings and
Profile require sign-in and need Keycloak running.

## Deploy to Azure Container Apps

The checked-in `azure.yaml` and `infra/main.bicep` describe a disposable Azure Container Apps
environment named `aca-env`. The deployment builds the four multi-stage Dockerfiles, uses managed
identities to pull from ACR, keeps Catalog, Listings, and Messaging on internal ingress, and exposes
only the Razor Pages client. SQL connection strings, Keycloak settings, service URLs, and the Azure
region are deployment-time values; no production secrets belong in this repository.

See [`infra/README.md`](infra/README.md) for prerequisites, `azd provision`/`azd deploy` commands,
secret handling, and health checks. Record redacted results in
[`docs/evidence/milestone-5-azure.md`](docs/evidence/milestone-5-azure.md), then tear down the
disposable resource group with `azd down --force --purge` after both operators have verified it.

## Client (`src/CampusMarketplace.Client`)

**Decision:** an ASP.NET Core Razor Pages app rather than a React/Node app, so the whole project uses one
toolchain (`dotnet build`, `dotnet test`) and it needs no Node install. It is a separate web app that talks
to the API only over HTTP and has no project reference to the Api, Data or Domain projects.

- **Routing:** `/` (home), `/search`, `/listings/{id}`, `/my-listings`, `/inbox`, `/profile`,
  `/profile/create`, `/profile/edit` and `/admin/categories`. Everything except home, search and listing detail
  requires sign-in. `/signin` and `/signout` start and end the session.
- **Profile screens:** `/profile` asks `GET /api/users/me`; a 404 goes to Create, a 200 goes to Edit. Create posts
  only the editable fields (the API takes the email and id from the token), a 409 opens Edit with a "you already
  have a profile" notice, and the API's 400 message is shown next to the form. Edit always updates the caller's own
  id. Listing detail shows the public seller summary from `GET /api/users/{id}/summary`.
- **Categories:** the reusable `CategoryPicker` view component loads active categories from the API (nothing is
  hard-coded) and is used on the search page. `/admin/categories` lists every category including retired ones and
  supports create, rename and retire; it is only offered when the access token has `catalog.admin` (the API
  enforces the scope regardless), and 400/409 messages from the API are shown inline.
- **Messaging:** `/inbox` lists the caller's conversations (newest first, an unread badge per conversation and a
  total) with the listing title. `/conversations/{id}` is the chat: it opens on the newest page of messages
  (50 per page, "Earlier"/"Later" links), marks the other person's messages read, sends with a 1-2000 character
  check and shows the API's own message if it rejects one, and reloads itself every 20 seconds unless you are
  typing. A 403 shows a no-access state and a 404 a not-found state. Listing detail has a "Message seller"
  button (a sign-in link when signed out, hidden on your own listing) that posts only the listing id to
  `/conversations/start`; that page opens the conversation (201 new or 200 reused), retries a 409 once, then opens
  the existing conversation. No request carries a buyer, sender or reader id: the API takes the user from the token.
- **Errors:** pages inject `IUsersApi`, `ICategoriesApi` and `IListingsApi` (thin modules over `ApiClient`), which
  return an `ApiResult` carrying the status and the API's `{ error }` message. A 401 redirects to sign-in and a 403
  shows a no-access message.
- **Routing:** `/` (home), `/search`, `/listings/{id}`, `/my-listings`, `/inbox`, `/profile`. The last three
  require sign-in; so does `/profile/create`. `/signin` and `/signout` start and end the session.
- **Sign-in:** OpenID Connect Authorization Code flow with PKCE as a public client. The access token is kept
  in the encrypted sign-in cookie (`HttpOnly`, `SameSite=Lax`, `Secure` outside Development, 8 hours), not
  exposed to browser JavaScript. There is no client secret and no password field: the student types their
  password into Keycloak's own page. Keycloak 26 makes the .NET handler use a pushed authorization request, so
  the authorize URL carries only the client id and a `request_uri`.
- **After sign-in:** every sign-in lands on `/signed-in`, which calls `GET /api/users/me`. `200` continues to
  the page the student was heading for; `404` (no profile yet) goes to `/profile/create?returnUrl=...`. The
  return URL is only honoured if it is a path on this site. If the API rejects the token the student sees a
  message instead of being sent round the sign-in again.
- **Sign-out:** `/signout` clears the client's cookie **and** ends the Keycloak session (logout with the id
  token hint, then back to `/signout-callback-oidc`), so signing in again asks for the password.
- **Keycloak registration:** `campusly-client` in `deploy/keycloak/campusly-realm.json` is a public client
  with PKCE `S256` required, no implicit or password flow, and the redirect URIs
  `http://localhost:5100` and `https://localhost:7100` + `/signin-oidc` and `/signout-callback-oidc`. A
  Keycloak that was started before these were added still has the old registration and answers
  `Invalid parameter: redirect_uri`; recreate it with `docker compose -f deploy/keycloak/docker-compose.yml
  down` then `up -d` so the export is imported again.
- **Calling the API:** pages inject `ApiClient`, the single HTTP wrapper. It applies the API base URL from
  config and attaches `Authorization: Bearer <token>`. If the API answers `401`, the user is sent to sign in.
- **Per-environment config** (`appsettings.<Environment>.json`, or environment variables such as
  `Api__BaseUrl`):

  | Key | Purpose |
  | --- | --- |
  | `Api:BaseUrl` | Where the API lives |
  | `Auth:Authority` | Keycloak realm URL |
  | `Auth:ClientId` | Public client id registered in Keycloak (`campusly-client`) |
  | `Auth:Scopes` | API scopes to request |

  The client refuses to start if `Api:BaseUrl`, `Auth:Authority` or `Auth:ClientId` is empty. Development
  values are committed; the Production values are placeholders to replace at deploy time.
- **CORS:** the API only allows browsers on the origins listed in `Cors:AllowedOrigins`
  (`appsettings.Development.json` lists `http://localhost:5100` and `https://localhost:7100`; the default is
  an empty list, which allows none).

## Tests

```powershell
dotnet build CampusMarketplace.sln
dotnet test CampusMarketplace.sln
```

Integration tests need LocalDB. On an ARM64 Windows machine run them as x64:
`dotnet test tests/CampusMarketplace.IntegrationTests -a x64`.
