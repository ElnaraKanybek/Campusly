# Authentication & Authorization

The Campusly API is an OAuth 2.0 **resource server**. It never sees a password and never issues tokens. People sign in at an OpenID Connect identity provider (Keycloak, following Lab 09.1). Their client gets an access token and sends it as `Authorization: Bearer <token>`. The API validates that token with ASP.NET Core's JWT bearer handler and enforces a named scope policy on every protected endpoint.

The earlier home-grown Auth area (`/api/auth/register|login|refresh|password-reset`, password hashes, refresh sessions) has been removed. Migration `ReplaceLocalAuthWithIdentityProvider` drops its tables. Sign-up, sign-in, refresh, and password reset now belong to the identity provider.

## 1. Sign-in flow and roles

Interactive clients use the **authorization code flow with PKCE (S256)**. They are all *public* clients: no client secret exists anywhere, and Keycloak rejects authorization requests that have no PKCE challenge.

| OAuth 2.0 role | Campusly |
|---|---|
| Resource owner | The student using the marketplace |
| Client | `campusly-client` (future React Native / web app), `campusly-swagger` (Swagger UI, the Milestone 1 interactive client), `campusly-dev-cli` (`scripts/get-dev-token.ps1`) |
| Authorization server | Keycloak realm `campusly` (`http://localhost:8080/realms/campusly` in development) |
| Resource server | `CampusMarketplace.Api` (audience `campusly-api`) |

```mermaid
sequenceDiagram
    actor Student as Resource owner (student)
    participant Client as Client (Swagger UI / app)
    participant KC as Authorization server (Keycloak)
    participant API as Resource server (Campusly API)
    Client->>Client: create code_verifier, code_challenge = SHA256(verifier)
    Client->>KC: /auth?response_type=code&client_id&redirect_uri&scope=openid listings.write ...&code_challenge&S256
    KC->>Student: login page (password typed here only)
    Student->>KC: credentials
    KC->>Client: redirect_uri?code=...
    Client->>KC: /token (code + code_verifier, no secret)
    KC->>Client: access token (RS256 JWT: iss, aud=campusly-api, sub, scope, exp)
    Client->>API: Authorization: Bearer <access token>
    API->>KC: (once, cached) discovery document + signing keys (JWKS)
    API->>API: validate signature, issuer, audience, lifetime -> check scope policy -> check ownership
    API->>Client: 200 / 401 / 403
```

### Who the caller is

The caller's identity comes **only** from the validated token's `sub` claim (`ICurrentUser`). Request bodies, query strings and custom headers no longer carry `sellerId`, `buyerId`, `actingUserId`, `senderId`, `readerId`, `userId` or `uploadedByUserId`. Those fields were removed from the contracts, and a stray `sellerId` in a body is ignored (covered by a test).

A token's subject is linked to a marketplace profile through `UserProfile.IdentitySubject`, which has a unique index. After signing in for the first time, a user calls `POST /api/users` (scope `users.write`) to create their profile. Its email is taken from the token's `email` claim, not from the request. Until a profile exists, operations that act as a marketplace user return **403** with guidance to create one.

Scopes say what a client *may* do on the user's behalf. Resource rules still apply on top of them. Only a listing's seller can edit, delete, or add images to it, or mark it sold. Only conversation participants can read or post messages. A user can only change their own profile. These checks live in the Domain rules (`ListingRules.EnsureSeller`, `ConversationRules.EnsureParticipant`, `UserRules.EnsureSelf`, `AvailabilityRules`).

## 2. Token validation settings

Configured in `Authorization/AuthenticationSetup.cs` with `AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(...)`. No token parsing is hand-rolled.

| Setting | Value |
|---|---|
| `Authority` | `Authentication:Authority`. Issuer and signing keys (JWKS) come from its `/.well-known/openid-configuration` |
| `Audience` | `Authentication:Audience` = `campusly-api` |
| `ValidateIssuer` / `ValidateAudience` / `ValidateLifetime` / `ValidateIssuerSigningKey` | `true` |
| `RequireSignedTokens` / `RequireExpirationTime` | `true` (an `alg: none` token is rejected) |
| `ClockSkew` | 30 seconds |
| `MapInboundClaims` | `false`. Claims keep their JWT names (`sub`, `scope`, `email`) |
| `RequireHttpsMetadata` | `true` by default; `false` only in `appsettings.Development.json` because local Keycloak runs on `http://localhost:8080` |
| Subject | A validated token without `sub` is failed in `OnTokenValidated` (401) |
| Middleware order | `UseAuthentication()` then `UseAuthorization()` |

Per-environment configuration (no secrets are involved, since the API only needs public keys):

| Key | Development | Other environments |
|---|---|---|
| `Authentication:Authority` | `http://localhost:8080/realms/campusly` | **must be supplied** (environment variable `Authentication__Authority`, etc.). The app refuses to start without it |
| `Authentication:Audience` | `campusly-api` | `campusly-api` (overridable) |
| `Authentication:RequireHttpsMetadata` | `false` | `true` |
| `Swagger:OAuthClientId`, `Swagger:AuthorizationUrl`, `Swagger:TokenUrl` | Keycloak `campusly-swagger` endpoints | unset (Swagger offers a paste-a-token button instead) |

Keycloak puts all granted scopes in one space-separated `scope` claim. A policy passes only if the exact scope string is present: `messages.readonly` does **not** satisfy `messages.read` (covered by a test).

## 3. Scopes, policies and endpoint mapping

Each scope has a policy of the same name (`Authorization/Scopes.cs`). A policy requires an authenticated user **and** the scope. Every action is explicitly marked `[AllowAnonymous]` or `[Authorize(Policy = Scopes.X)]`. As a safety net, a **fallback policy** requires an authenticated caller for any endpoint someone forgets to mark.

| Scope / policy | Grants |
|---|---|
| `users.read` | Read profiles including contact details; `GET /api/users/me` |
| `users.write` | Create, update, deactivate **your own** profile |
| `listings.write` | Create/edit/delete **your** listings and their images |
| `inventory.write` | Reserve, release, sell (subject to seller/buyer rules) |
| `messages.read` | Read conversations you participate in |
| `messages.write` | Start conversations, send messages, mark read |
| `catalog.admin` | Manage categories; create/delete availability records directly |

| Endpoint | Access |
|---|---|
| `GET /health`, `GET /swagger` | public |
| `GET /api/categories`, `GET /api/categories/{id}` | public |
| `POST/PUT/DELETE /api/categories…` | `catalog.admin` |
| `GET /api/listings`, `GET /api/listings/{id}` | public |
| `POST /api/listings`, `PUT/DELETE /api/listings/{id}` | `listings.write` (+ seller only) |
| `GET /api/inventory/{listingId}`, `POST /api/inventory/batch`, `GET /api/inventory/{listingId}/history` | public |
| `POST /api/inventory/{listingId}/reserve`, `/release`, `/sell` | `inventory.write` (+ availability rules) |
| `POST /api/inventory`, `DELETE /api/inventory/{listingId}` | `catalog.admin` |
| `GET /api/media/listings/{listingId}`, `GET /api/media/{id}`, `GET /api/media/{id}/content` | public |
| `POST /api/media/listings/{listingId}`, `PUT …/order`, `DELETE /api/media/{id}` | `listings.write` (+ seller only) |
| `GET /api/filters/*`, `POST /api/filters/validate`, `GET /api/search` | public |
| `GET /api/users/{id}/summary` | public (name and campus only) |
| `GET /api/users`, `GET /api/users/{id}`, `GET /api/users/me` | `users.read` |
| `POST /api/users`, `PUT/DELETE /api/users/{id}` | `users.write` (+ self only) |
| `GET /api/conversations`, `GET /api/conversations/{id}`, `GET /api/conversations/{id}/messages` | `messages.read` (+ participant only) |
| `POST /api/conversations`, `POST /api/conversations/{id}/messages`, `POST /api/conversations/{id}/read` | `messages.write` (+ participant only) |

The same mapping is published in `docs/swagger.json`: each protected operation lists its `oauth2` scope plus `401`/`403` responses.

Responses: no token, or a token that fails validation → **401** with `WWW-Authenticate: Bearer`. A valid token without the policy's scope, or a caller who doesn't own the resource → **403**.

## 4. Secrets

- The API holds **no** secrets for authentication. It downloads Keycloak's public signing keys. The old `Jwt:SigningKey` is gone from `appsettings.Development.json`.
- All three clients are public PKCE clients, so no client secret exists to leak into a mobile or browser app.
- Keycloak's admin credentials come from a git-ignored `.env` (template: `.env.example`). `docker-compose.yml` refuses to start without them.
- `deploy/keycloak/campusly-realm.json` contains configuration only: no users, passwords, or secrets. Developers self-register on the Keycloak login page.
- Production: point `Authentication:Authority` at the production realm through environment configuration. Keep `RequireHttpsMetadata=true`. Nothing in source control is a production credential.

## 5. Running it locally

```powershell
Copy-Item .env.example .env            # then set KEYCLOAK_ADMIN_PASSWORD in .env
docker compose up -d keycloak          # imports realm "campusly" on first start
dotnet run --project src/CampusMarketplace.Api --launch-profile http
```

- **Swagger UI**: open `http://localhost:5000/swagger`, click **Authorize**, tick the scopes you need, and sign in (register a new account on the Keycloak page the first time). Then call `POST /api/users` once to create your profile.
- **`.http` files / curl**: `./scripts/get-dev-token.ps1 [-Scopes "catalog.admin"]` opens the browser, completes code + PKCE on `http://localhost:5555/callback`, and prints an access token.
- Tokens live for 5 minutes (realm `accessTokenLifespan`).

Known limitation: any signed-in user can request `catalog.admin` from the Swagger and CLI clients in the dev realm. Production should restrict that scope, for example by granting it only to members of an admin role or group in Keycloak.

## 6. Automated verification

`tests/CampusMarketplace.IntegrationTests` runs the real API (`WebApplicationFactory`) with the production JWT bearer handler and validation parameters. The test host replaces only the discovery document, trusting a test issuer and a test RSA key, and mints real RS256 tokens (`TestTokens`). So signature, issuer, audience and lifetime checks run exactly as in production.

| Requirement | Test(s) | Result |
|---|---|---|
| Protected request without a token → 401 | `ProtectedEndpoint_NoToken_Returns401` ×5 endpoints (also asserts `WWW-Authenticate: Bearer`) | Pass |
| Invalid, expired, wrong-issuer, wrong-audience token → rejected | `ProtectedEndpoint_InvalidToken_Returns401` ×7: expired, wrong issuer, wrong audience, wrong signing key (same `kid`), unsigned (`alg: none`), malformed, no `sub` | Pass |
| Valid token lacking the scope → 403 | `ProtectedEndpoint_ValidTokenWithoutRequiredScope_Returns403`, `ScopeMatching_IsExactNotPrefix` | Pass |
| Required scope grants access, a different scope does not | `ReadEndpoint_RequiredScopeGrantsAccess_DifferentScopeDoesNot` (`messages.read` vs `messages.write`), `WriteEndpoint_RequiredScopeGrantsAccess_DifferentScopeDoesNot` (`catalog.admin` vs `listings.write`) | Pass |
| Public endpoints work without a token | `PublicEndpoint_NoToken_Returns200` ×5 (`/health`, categories, listings, search, filters) | Pass |
| Identity comes from the token, not the request | `CreateListing_SellerIdInBody_IsIgnoredInFavourOfTokenSubject`, `GetMe_ValidToken_ReturnsProfileLinkedToSubject`, `Conversation_BuyerAndSeller_ExchangeMessagesAsTokenSubjects` | Pass |
| Resource ownership on top of scopes | `UpdateListing_ByAnotherUserWithScope_Returns403`, `ScopedRequest_WithoutMarketplaceProfile_Returns403WithGuidance`, buyer-cannot-sell step in `UpdateListing_AfterSale_Returns409` | Pass |

Last run (2026-10-16): `dotnet test CampusMarketplace.sln`. **Unit tests 83/83 passed, integration tests 29/29 passed.**

To check that the tests are meaningful, issuer and audience validation were temporarily turned off. Exactly the `wrong-issuer` and `wrong-audience` cases then failed (27/29 passed), and the setting was restored.

The flow was also exercised end to end against a real Keycloak 26.3 container (realm import above):

- an authorization request without PKCE was refused (`Missing parameter: code_challenge_method`);
- a code + PKCE login produced an RS256 token with `aud: campusly-api`, the requested scopes, and `sub`;
- the API returned 401 without a token, 403 for `POST /api/listings` with only `messages.read`, 201 with `listings.write`, and 401 for a token with a tampered signature;
- `scripts/get-dev-token.ps1` completed the browser flow and returned a token.
