# Campusly

Campus marketplace where students buy and sell used items. One ASP.NET Core Web API
(`src/CampusMarketplace.Api`) and one ASP.NET Core Razor Pages client (`src/CampusMarketplace.Client`).
See `CLAUDE.md` for the architecture and conventions.

## Run it locally

Prerequisites: .NET 10 SDK, SQL Server LocalDB, and a Keycloak realm `campusly` on
`http://localhost:8080` (the API validates its tokens; the client signs users in through it).

```powershell
dotnet tool restore
dotnet run --project src/CampusMarketplace.Api      # API:    http://localhost:5000/swagger
dotnet run --project src/CampusMarketplace.Client   # Client: http://localhost:5100
```

The client's home, search and listing-detail pages work without Keycloak. Inbox, My listings and
Profile require sign-in and need Keycloak running.

## Client (`src/CampusMarketplace.Client`)

**Decision:** an ASP.NET Core Razor Pages app rather than a React/Node app, so the whole project uses one
toolchain (`dotnet build`, `dotnet test`) and it needs no Node install. It is a separate web app that talks
to the API only over HTTP and has no project reference to the Api, Data or Domain projects.

- **Routing:** `/` (home), `/search`, `/listings/{id}`, `/my-listings`, `/inbox`, `/profile`. The last three
  require sign-in. `/signin` and `/signout` start and end the session.
- **Sign-in:** OpenID Connect Authorization Code flow with PKCE as a public client. The access token is kept
  in the encrypted sign-in cookie, not exposed to browser JavaScript. There is no client secret.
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
