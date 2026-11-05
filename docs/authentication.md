# Authentication and authorization

How Campusly signs students in and decides what each request may do. Milestone 3 replaces the Milestone 1 self-issued JWT with an external identity provider; the API only validates tokens and never sees a password.

Everything here is true of the code on the milestone branch. Where a setting is a default rather than something we chose, the text says so.

## 1. Roles and flow

OAuth 2.0 authorization code with PKCE (S256), as specified in RFC 6749 and RFC 7636. The four roles:

| Role | Who |
|---|---|
| Client | `campusly-client`: public client in the `campusly` realm, standard flow only (no implicit, no password grant), PKCE S256 required |
| Resource owner | The student signing in |
| Authorization server | Keycloak, realm `campusly` (`deploy/keycloak/`, started with Docker Compose) |
| Resource server | `CampusMarketplace.Api`, audience `campusly-api` |

```mermaid
sequenceDiagram
    autonumber
    actor S as Student (resource owner)
    participant C as campusly-client (client)
    participant K as Keycloak, realm campusly (authorization server)
    participant A as CampusMarketplace.Api (resource server)
    C->>C: create code_verifier, code_challenge = S256(code_verifier)
    C->>K: authorization request (client_id, scope, code_challenge, state)
    K->>S: login page
    S->>K: credentials (typed into Keycloak only)
    K->>C: redirect with authorization code
    C->>K: token request (code, code_verifier)
    K->>C: access token (RS256 JWT, 5 min)
    C->>A: request with Authorization: Bearer token
    A->>K: signing keys (JWKS), cached by the handler
    A->>A: validate token, then check the endpoint scope
    A->>C: 200 / 401 / 403
```

1. The client generates a random `code_verifier` and sends only its SHA-256 hash (`code_challenge`) with the authorization request. An intercepted authorization code is useless without the verifier.
2. The student logs in on Keycloak's own page. Neither the client nor the API ever handles the password.
3. Keycloak returns a short-lived code; the client exchanges it, together with the verifier, for an access token.
4. The client sends the token as `Authorization: Bearer <token>`. The API validates it locally using Keycloak's published signing keys; it does not call Keycloak per request.

Other clients in the realm are development tools, not part of the product: `campusly-swagger` (Swagger UI "Authorize", PKCE) and `campusly-dev-cli` (`scripts/get-dev-token.ps1`, PKCE with a loopback redirect). `campusly-api` is the audience only and cannot start a login.

Scopes are optional client scopes, so a client asks for what it needs and the student consents. Each Campusly scope carries an audience mapper in the realm export that adds `campusly-api` to `aud`.

## 2. Token validation settings

Configured in `src/CampusMarketplace.Api/Authorization/AuthenticationSetup.cs`. No secret or key appears anywhere in the API: Keycloak signs, the API verifies with the public keys.

| Setting | Value |
|---|---|
| Authority | `Authentication:Authority`. Empty in `appsettings.json` (the app refuses to start without it); `http://localhost:8080/realms/campusly` in Development |
| Audience | `Authentication:Audience` = `campusly-api` |
| Issuer | Must equal the issuer in the authority's discovery document (`ValidateIssuer = true`) |
| Signing keys | Fetched from the authority's JWKS and cached by the JWT bearer handler; `ValidateIssuerSigningKey = true` |
| Signature | Required (`RequireSignedTokens = true`), so an unsigned `alg: none` token is rejected |
| Lifetime | `ValidateLifetime = true`; `exp` is required (`RequireExpirationTime = true`); `nbf` is honoured. Keycloak issues access tokens for 300 s |
| Clock skew | **Not set in code, so the library default of 5 minutes applies in production.** The integration tests set it to zero |
| Allowed algorithms | **Not pinned in code.** Keycloak signs with RS256 and the signature must verify against the realm's published keys; a token signed with a key that is not in the realm fails verification |
| Subject | A `sub` claim is required: a token without one is rejected with 401 (`OnTokenValidated`) |
| Claim names | `MapInboundClaims = false`, so claims keep their raw names (`sub`, `scope`, `email`); `sub` is the name claim |
| HTTPS metadata | `RequireHttpsMetadata = true` by default; `false` only in `appsettings.Development.json` for the local HTTP Keycloak |

A rejected token gets `401` with `WWW-Authenticate: Bearer error="invalid_token"`; a missing token gets `401` with a plain `Bearer` challenge; a valid token that lacks the scope gets `403`.

## 3. Who the caller is

**The acting user comes only from the token `sub` claim**, read through `ICurrentUser` (`Authorization/CurrentUser.cs`). No request body, query string, route value or header names the acting user, and sending one has no effect. Examples: `POST /api/users` creates the profile whose id is the caller's `sub`; a listing's `sellerId`, a reservation's holder and a conversation's `buyerId` are always the caller. Section 5 lists the tests that prove this.

## 4. Endpoint to policy table

Every authenticated endpoint uses a named policy whose name is the scope string (`[Authorize(Policy = Scopes.X)]`): the caller must be authenticated and the space-separated `scope` claim must contain the scope exactly (case-sensitive, whole word). A fallback policy requires an authenticated user for anything not explicitly marked `[AllowAnonymous]`, and a reflection test fails the test run if an action carries neither attribute.

44 operations, 26 protected, 18 public. Generated from `docs/swagger.json`, which is generated from the running API:

| Method | Path | Access |
|---|---|---|
| `GET` | `/api/Categories` | Public |
| `POST` | `/api/Categories` | `catalog.admin` |
| `GET` | `/api/Categories/{id}` | Public |
| `PUT` | `/api/Categories/{id}` | `catalog.admin` |
| `DELETE` | `/api/Categories/{id}` | `catalog.admin` |
| `GET` | `/api/Conversations` | `messages.read` |
| `POST` | `/api/Conversations` | `messages.write` |
| `GET` | `/api/Conversations/{id}` | `messages.read` |
| `GET` | `/api/Conversations/{id}/messages` | `messages.read` |
| `POST` | `/api/Conversations/{id}/messages` | `messages.write` |
| `POST` | `/api/Conversations/{id}/read` | `messages.write` |
| `GET` | `/api/Filters/campuses` | Public |
| `GET` | `/api/Filters/conditions` | Public |
| `GET` | `/api/Filters/options` | Public |
| `GET` | `/api/Filters/price-ranges` | Public |
| `POST` | `/api/Filters/validate` | Public |
| `POST` | `/api/Inventory` | `catalog.admin` |
| `POST` | `/api/Inventory/batch` | Public |
| `GET` | `/api/Inventory/{listingId}` | Public |
| `DELETE` | `/api/Inventory/{listingId}` | `catalog.admin` |
| `GET` | `/api/Inventory/{listingId}/history` | Public |
| `POST` | `/api/Inventory/{listingId}/release` | `inventory.write` |
| `POST` | `/api/Inventory/{listingId}/reserve` | `inventory.write` |
| `POST` | `/api/Inventory/{listingId}/sell` | `inventory.write` |
| `GET` | `/api/Listings` | Public |
| `POST` | `/api/Listings` | `listings.write` |
| `GET` | `/api/Listings/{id}` | Public |
| `PUT` | `/api/Listings/{id}` | `listings.write` |
| `DELETE` | `/api/Listings/{id}` | `listings.write` |
| `GET` | `/api/Media/listings/{listingId}` | Public |
| `POST` | `/api/Media/listings/{listingId}` | `listings.write` |
| `PUT` | `/api/Media/listings/{listingId}/order` | `listings.write` |
| `GET` | `/api/Media/{id}` | Public |
| `DELETE` | `/api/Media/{id}` | `listings.write` |
| `GET` | `/api/Media/{id}/content` | Public |
| `GET` | `/api/Search` | Public |
| `GET` | `/api/Users` | `users.read` |
| `POST` | `/api/Users` | `users.write` |
| `GET` | `/api/Users/me` | `users.read` |
| `GET` | `/api/Users/{id}` | `users.read` |
| `PUT` | `/api/Users/{id}` | `users.write` |
| `DELETE` | `/api/Users/{id}` | `users.write` |
| `GET` | `/api/Users/{id}/summary` | Public |
| `GET` | `/health` | Public |

| Scope | Grants |
|---|---|
| `users.read` | List and read user profiles |
| `users.write` | Create the caller's own profile; update and deactivate profiles by id (see Known gaps) |
| `listings.write` | Create, edit and delete listings; manage listing photos |
| `inventory.write` | Reserve, release and mark items sold; create availability |
| `messages.read` | Read the caller's conversations and messages |
| `messages.write` | Start conversations, send messages, mark read |
| `catalog.admin` | Manage categories; delete inventory records |

## 5. Auth test results

Run 2026-11-04 on the milestone branch with the production JWT handler, real RS256 signatures from a test issuer whose key exists only for the test run, and a throwaway LocalDB database.

| Result | Count |
|---|---|
| `dotnet build` warnings | 0 |
| Unit tests | 163 passed |
| Integration tests, all | 95 passed |
| Integration tests, `Auth/` folder | 62 passed |

What the `Auth/` tests prove (`tests/CampusMarketplace.IntegrationTests/Auth/`):

| Case | Expected | Verified on |
|---|---|---|
| No token | 401 with `WWW-Authenticate: Bearer` | every protected endpoint |
| Expired token | 401 | every protected endpoint |
| Not-yet-valid, wrong issuer, wrong audience | 401 | `POST /api/listings`, each against a valid control |
| Bad signature, unsigned (`alg: none`) | 401 | every protected endpoint |
| Malformed, truncated, no `sub`, non-Bearer scheme | 401 | `POST /api/listings` / `GET /api/conversations` |
| Valid token, no scope | 403 | every protected endpoint |
| Valid token, only other scopes | 403 | every protected endpoint |
| Lookalike scope (`listings.writer`, `LISTINGS.WRITE`, ...) | 403 | `POST /api/listings` |
| Required scope | not 401/403 | every protected endpoint |
| No token on a public endpoint | 200 | all public collection endpoints, and never 401/403 on any public action |
| Another user's id sent in body, query and headers | ignored; the token `sub` acts | profile, listing, reservation, conversation, plus a buyer cannot sell as the seller |

The protected-endpoint list is built from the application's own action descriptors, so a new endpoint is covered without editing the tests.

**Mutation check.** Each change below was made temporarily in `AuthenticationSetup.cs`, the auth tests were run, and the file was restored:

| Change | Tests that fail |
|---|---|
| `ValidateIssuer = false` | wrong-issuer |
| `ValidateAudience = false` | wrong-audience |
| `ValidateLifetime = false` | expired, not-yet-valid |
| `RequireSignedTokens = false` | unsigned (`alg: none`) |
| Remove the `sub` check | no-subject |

## 6. Known gaps

Found while writing this document; none is fixed by it.

1. **Profile update and delete are not limited to the owner.** `PUT` and `DELETE /api/users/{id}` act on the id in the URL and only require `users.write`; nothing compares that id with the caller's `sub`. Any signed-in student with that scope can edit or deactivate another student's profile. (`Create` is safe: the id and email always come from the token.) Needs an ownership check in `UserService.Update` / `Delete` plus a test in `Auth/AuthorizationTests`.
2. **Clock skew is the library default (5 minutes) in production**, so a token is accepted up to five minutes after `exp`. Setting `TokenValidationParameters.ClockSkew` to about 30 seconds would tighten this; the tests already run with zero skew.
3. **Allowed algorithms are not pinned in code.** Unsigned tokens and tokens that do not verify against the realm's keys are rejected, but setting `ValidAlgorithms = [RS256]` would make the intent explicit.

## 7. Running it locally

```powershell
docker compose -f deploy/keycloak/docker-compose.yml up -d   # needs KEYCLOAK_ADMIN_USERNAME / KEYCLOAK_ADMIN_PASSWORD
dotnet run --project src/CampusMarketplace.Api               # Development points at the local realm
./scripts/get-dev-token.ps1                                  # PKCE sign-in in the browser; prints an access token
```

Swagger UI (`/swagger`) has an **Authorize** button that signs in through `campusly-swagger`. The realm export in `deploy/keycloak/campusly-realm.json` is development-only and contains no passwords: set them in the Keycloak admin console.
