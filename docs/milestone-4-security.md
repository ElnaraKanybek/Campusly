# Milestone 4: Security

Branch `feature/milestone-4-security`. Companion documents: [threat-model.md](threat-model.md) (threats and mitigations), [authentication.md](authentication.md) (token validation, scope table), [milestone-4-work-items.md](milestone-4-work-items.md) (board, owners, dependencies).

## 1. What changed

| Area | Change |
|---|---|
| Profile picture | `PUT` / `GET` / `DELETE /api/users/me/picture`. Stored in a private root; the profile row holds only a generated file name and content type. `UserItemDto.hasProfilePicture` tells a client whether to fetch it |
| Validation | `Domain/Services/ProfilePictureRules`: size ≤ 2 MiB, type allow-list, signature, structural completeness (JPEG end marker, PNG `IHDR`/`IEND`, WebP RIFF length) |
| Failure handling | New `DependencyUnavailableException` → 503 with a fixed message. A failed upload never changes the saved picture |
| Token validation | Algorithm pinned to RS256 and clock skew cut from 5 min to 30 s (two M3 known gaps closed). The third M3 gap, owner-only profile edits, was already fixed in `UserService` |
| Client | `IUsersApi.UploadPicture`; `ApiClient` now treats an unparseable 2xx body as "unavailable" instead of throwing (found while writing the contract tests) |
| Secrets | `ConfigurationHygieneTests` fail the build if a credential lands in settings, the realm export, or a tracked `.env`/key file |
| Data | Migration `AddProfilePicture` (two nullable columns on `Users`) |
| Storage | `IFileStorage`'s first parameter renamed `listingId` → `ownerId` (positional callers unaffected); profile pictures use a keyed instance with their own root |

A bug found by the new tests and fixed: `[Produces("image/…")]` on the picture GET made ASP.NET refuse to write the JSON `{ error }` body, so every 404/503 on that route came back as 406. `application/json` is now listed too.

## 2. Contracts agreed before implementation

| Decision | Choice | Why |
|---|---|---|
| Route shape | `/api/users/me/picture`, no `{id}` | Nothing to tamper with; no forbidden-vs-missing difference to probe |
| Scopes | read = `users.read`; write/delete = `users.write` | Reuses the existing least-privilege scopes; no new scope to grant |
| Request | `multipart/form-data`, one part named `file` | Same shape as listing photos |
| Limits | 2 MiB, JPEG / PNG / WebP, configurable downwards in `ProfilePicture:*` | Avatars are small; stricter than listing photos (5 MiB) |
| Response | `PUT` → 200 `UserItemDto`; `GET` → image bytes with `Cache-Control: private, no-store`; `DELETE` → 204 | Matches the existing conventions |
| Errors | `{ "error": string }`; 400 invalid image, 404 none, 503 storage down | Existing error envelope |
| Storage | `IFileStorage` (keyed `profile-pictures`), one folder per owner | Swap in object storage later without touching the service |

## 3. Cross-device flow

The picture follows the **account**, identified by the token's `sub`. No token, cookie or session is copied between devices; no token appears in a URL, a profile field, a log line or a handoff link.

```mermaid
sequenceDiagram
    autonumber
    actor U as Student
    participant A as Device A (client)
    participant B as Device B (client)
    participant K as Keycloak
    participant S as Campusly API
    participant P as Private picture store
    U->>A: sign in
    A->>K: Authorization Code + PKCE
    K-->>A: access token A (sub = X, jti = 1)
    A->>S: PUT /api/users/me/picture (Bearer A)
    S->>S: validate token, scope users.write, size, type, signature, structure
    S->>P: save X/new-guid.png
    S->>S: update profile row (file name, content type)
    S->>P: delete previous file
    S-->>A: 200 hasProfilePicture = true
    U->>B: sign in on the second device
    B->>K: Authorization Code + PKCE (independent)
    K-->>B: access token B (sub = X, jti = 2)
    B->>S: GET /api/users/me (Bearer B)
    S-->>B: 200 hasProfilePicture = true
    B->>S: GET /api/users/me/picture (Bearer B)
    S->>P: open X/new-guid.png
    S-->>B: 200 image bytes, private, no-store
    U->>A: sign out
    A->>K: end session; client cookie cleared
    Note over A,S: Device A has no token, so every call is 401. Device B is unaffected.
```

Another account's token (`sub = Y`) resolves to Y's own profile: `GET` returns 404 when Y has no picture, and `PUT` replaces only Y's. Nothing in the request can select X.

## 4. Test evidence

Run 2026-11-19 on this branch: `dotnet build CampusMarketplace.sln` → **0 warnings, 0 errors**; `dotnet test CampusMarketplace.sln` → **unit 845 passed / 0 failed; integration 439 passed / 0 failed** (xUnit counts each theory row). Integration tests use the production JWT handler with real RS256 signatures from a test issuer, a throwaway LocalDB database, and a fault-injecting storage double; no Keycloak and no real storage are involved.

| Required area | Level | Where | What it proves |
|---|---|---|---|
| Core behavior | Unit | `Domain/ProfilePictureRulesTests`, `Services/UserProfilePictureServiceTests` | Valid images of each type pass; exactly-at-limit passes, one byte over fails; empty, wrong type, misleading type, truncated, zero-size PNG, bad WebP size field, shorter-than-signature all fail; storage down → generic error and profile untouched; DB down after save → new file removed; old-file cleanup failure does not fail the request |
| Core behavior | Integration | `Users/ProfilePictureEndpointsTests` | Status codes, `hasProfilePicture` persisted, exact bytes round-trip, replace, delete, 404 without a picture or profile |
| Service contracts | Integration | `Contracts/UsersContractTests` | The profile has exactly the documented fields; the client's own models parse the live API response; error bodies are exactly `{ error }` for 400, 404, 503; the client reports a real storage outage as "unavailable" without leaking; `docs/swagger.json` equals the live OpenAPI document and describes the three picture operations with their 400/503 responses |
| Service contracts | Unit | `Client/UsersApiContractTests` | Client tolerates extra fields and a missing `hasProfilePicture`; 503/502/500 and an unreachable API become results, not exceptions; invalid 2xx bodies (garbage, HTML, wrong types, an array) become "unavailable"; HTML error pages show no markup; 401 is surfaced for sign-in redirect |
| Authentication | Integration | `Auth/*` (62 existing), plus `Put_ExpiredToken`, `...AnotherAudience`, `...AnotherIssuer`, `...UnpinnedAlgorithm`, `AllPictureRoutes_NoToken` | Missing, expired, wrong issuer, wrong audience, wrong algorithm, bad signature, `alg: none`, malformed, no `sub` → 401; a valid token is accepted |
| Authentication | Unit | `Authorization/AuthenticationSetupTests` | Validation flags, RS256 pin, 30 s skew, refuses to start without authority/audience |
| Authorization | Integration | `ProfilePictureEndpointsTests` (scope and other-user tests), `AuthorizationReflectionTests` | Read-only token cannot `PUT`/`DELETE` (403, picture unchanged); write-only token cannot `GET`; unrelated scopes → 403; another user cannot read, replace or delete; someone else's id in route, query, header or form field is ignored; every action carries an auth attribute |
| Profile-picture upload | Unit + integration | as above | Allowed images succeed; gif/svg/html/octet-stream, script-as-PNG, PNG-as-JPEG, truncated JPEG/PNG, empty, and 2 MiB + 1 are rejected 400 **and** the previously saved picture and flag are unchanged afterwards |
| Cross-device | Integration (API-level end to end) | `Users/CrossDeviceProfilePictureTests` | Device A uploads; Device B signs in independently (different token, asserted) and gets the same bytes; A's later change is seen by B; removal is seen by B; signing out of A makes A 401 while B still works; expired token rejected and a fresh sign-in recovers the picture; another account never sees it; B gets a generic 503 during an outage and recovers |
| Data protection | Integration | `Get_Picture_IsNeverCachedAndNotSniffed`, `PublicEndpoints_NeverExposeThePicture`, `ProfileResponse_HoldsNoTokenOrPictureUrl`, `*_StorageDown_*` | Private caching headers; no public route; no token/URL in profile data; leaky storage errors (path, account, password) never reach the response |
| Configuration | Unit | `Security/ConfigurationHygieneTests` | No credential values in any `appsettings*.json`; no `Password=` in connection strings; no client secret; realm export has no secrets or user credentials; compose reads the admin password from the environment; `.env` ignored and no `.env`/`.pem`/`.pfx`/`.key` tracked |

**Mutation check** (a control was removed temporarily, the picture and auth tests run, the file restored):

| Change | Tests that failed |
|---|---|
| Skip signature/structure validation | 5: script-as-PNG, PNG-as-JPEG, truncated JPEG, truncated PNG, rejected-first-upload |
| Remove the RS256 pin | `Put_TokenSignedWithAnUnpinnedAlgorithm_Returns401` |
| `GET` picture: `[Authorize]` instead of the `users.read` policy | `AuthorizationReflectionTests`, `Get_ListingsScopeOnly_Returns403`, `Get_WriteOnlyScope_Returns403` |
| Pass the raw storage exception message through | `Get_StorageDown...`, `Put_StorageDown...`, `DeviceB_WhileStorageIsDown...` |

## 5. What is not automated, and how to check it by hand

Reproducible with `docker compose -f deploy/keycloak/docker-compose.yml up -d` (needs `KEYCLOAK_ADMIN_USERNAME` / `KEYCLOAK_ADMIN_PASSWORD` in `.env`), the API (`dotnet run --project src/CampusMarketplace.Api`) and the client.

| # | Scope | Steps | Expected |
|---|---|---|---|
| M1 | Real Keycloak sign-in on two devices | Sign in as the seeded seller on browser profile A and, separately, on profile B (or another machine). On A run `PUT /api/users/me/picture` from `CampusMarketplace.Api.http` with token A. On B get a *new* token with `./scripts/get-dev-token.ps1` and run `GET /api/users/me/picture` | B receives the image A uploaded. The two tokens differ |
| M2 | Another user (real identities) | Sign in as the seeded buyer; `GET /api/users/me/picture` | 404; the seller's image is never returned |
| M3 | Sign-out removes local access | In the client, sign in, open DevTools → Application → Cookies, note `.Campusly.Auth`, click Sign out | Cookie is gone, the browser lands on Keycloak's logout page then `/`; `/profile` redirects to sign-in. (The cookie flags `HttpOnly`/`Secure`/`SameSite` can be read in the same panel) |
| M4 | Token not in URLs or logs | Run steps M1 with the API console visible; search the console output and the browser history for the token string | No match |
| M5 | Kestrel's 4 MiB request cap | `curl -X PUT -H "Authorization: Bearer $T" -F "file=@big.jpg;type=image/jpeg" https://localhost:5001/api/users/me/picture` with a file of 10 MiB | 400 with "Request body too large" (Kestrel enforces the `[RequestSizeLimit]` cap and ASP.NET reports it as a form-read error; the in-memory test server does not enforce it) |
| M6 | Deployed storage permissions | On the host, confirm the process account can write `ProfilePicture:StorageRoot` and that no web server serves that folder | The folder is not reachable by URL |

### Results of the manual run

Run 2026-11-19 against the real Keycloak (realm `campusly`, Docker) and the API under Kestrel on `http://localhost:5000`, with tokens from `scripts/get-dev-token.ps1`. Tokens were never printed or committed; only their decoded claims were checked.

| # | Result | What was observed |
|---|---|---|
| M1 | Pass | Seller signed in twice and got two different tokens (different `jti`; both `sub` = the seller's id). Token A created the profile and uploaded `textbook.jpg` (200). Token B, with no copy of A's token, saw `hasProfilePicture = true` and downloaded a byte-identical image with `Content-Type: image/jpeg`, `Cache-Control: private, no-store`, `X-Content-Type-Options: nosniff`. A script sent as `image/png` got 400 and B's picture was unchanged. No token: 401. Note: both seller sign-ins shared one Keycloak browser session (same `sid`), so a sign-in from a browser with no existing session would be the stricter demonstration |
| M2 | Pass | Buyer (different `sub` and `sid`): picture 404 before and after creating a profile, while the seller had one; `/api/users/{sellerId}/picture` 404; `DELETE` 404; a `PUT` with the seller's id in the query string, a header and a form field replaced only the buyer's own picture. The buyer uploaded a different image; the buyer then got that image, the seller still got `textbook.jpg`, unchanged |
| M3 | Pass (run by Fanuel Wara, 2026-11-19; reported, not independently observed) | Signed in to the Razor client, signed out, and the sign-out removed local access as expected. Observation details were not captured; add a screenshot of the cookie panel if one is needed as evidence |
| M4 | Pass | The API log (15 lines) contains neither token, nor `Bearer`, `eyJ` or `password` |
| M5 | Pass, with a different status than first documented | 10 MiB upload: 400 "Request body too large" (the 4 MiB request cap). 3 MiB upload: 400 "The file exceeds the maximum size of 2097152 bytes" (the 2 MiB rule) |
| M6 | Not run | Deployment check; no deployed environment yet |

## 6. Running the checks

```powershell
dotnet build CampusMarketplace.sln                       # 0 warnings
dotnet test CampusMarketplace.sln                        # unit + integration (needs LocalDB)
dotnet test tests/CampusMarketplace.IntegrationTests --filter "FullyQualifiedName~ProfilePicture|FullyQualifiedName~CrossDevice|FullyQualifiedName~Contracts"
```

`docs/swagger.json` was regenerated from the running API; `LiveOpenApiDocument_MatchesTheCommittedOne` keeps it honest.
