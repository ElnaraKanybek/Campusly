# Threat model

Milestone 4. Scope: authentication, authorization, profile data, profile-picture upload and storage, and the device/session lifecycle. Written against the code on `feature/milestone-4-security`; where a control is a default rather than a choice, or a risk is accepted, the text says so.

## 1. What we protect

| Asset | Why it matters | Where it lives |
|---|---|---|
| Access token (JWT) | Anyone holding it acts as the student until it expires | Keycloak issues it; the client keeps it inside its encrypted, `HttpOnly` auth cookie; the API only sees it in the `Authorization` header |
| Profile (name, campus, email, phone, bio) | Personal data; edits must be the owner's | `Users` table |
| Profile picture | Personal image, private to its owner | `ProfilePicture:StorageRoot` (separate from the public listing-image root); the row stores only a generated file name and content type |
| Signing keys / admin credentials | Compromise forges every identity | Keycloak only. The API holds none (it verifies with the realm's public keys) |

## 2. Trust boundaries

```mermaid
flowchart LR
    B[Browser / device] -- "cookie (HttpOnly, Secure)" --> C[Razor Pages client]
    C -- "Bearer access token" --> A[Campusly API]
    B -- "login + PKCE" --> K[Keycloak]
    C -- "code exchange" --> K
    A -- "JWKS (public keys)" --> K
    A --> D[(SQL Server)]
    A --> F[(Private picture store)]
```

Everything left of the API is untrusted input. The API trusts exactly one thing: a token whose signature verifies against the realm's keys, with the right issuer, audience, algorithm and lifetime.

## 3. Threats and mitigations

Rating is the residual risk after the listed control: **Low** (control is enforced and tested), **Medium** (partly mitigated or relies on deployment), **Accepted** (known, documented, not fixed in this milestone).

### 3.1 Authentication

| # | Threat | Mitigation | Verified by | Residual |
|---|---|---|---|---|
| A1 | Forged or tampered token | `ValidateIssuerSigningKey`, `RequireSignedTokens`; signature checked against Keycloak's JWKS | `Auth/AuthenticationTests` (bad signature, `alg: none`) | Low |
| A2 | Token for another issuer or API | `ValidateIssuer`, `ValidateAudience` (`campusly-api`) | wrong-issuer / wrong-audience tests, plus `Put_TokenFromAnotherIssuer_Returns401`, `Put_TokenForAnotherAudience_Returns401` | Low |
| A3 | Expired or not-yet-valid token | `ValidateLifetime`, `RequireExpirationTime`; access tokens live 5 min; clock skew 30 s (was the 5 min library default) | expired / not-yet-valid tests; `AuthenticationSetupTests` pins the skew | Low |
| A4 | Algorithm confusion or downgrade | `ValidAlgorithms = [RS256]` (new this milestone) | `Put_TokenSignedWithAnUnpinnedAlgorithm_Returns401` (a validly signed RS512 token is refused) | Low |
| A5 | Token with no subject acts as nobody / everybody | `OnTokenValidated` fails the request without `sub` | no-subject tests | Low |
| A6 | Caller names the acting user in the request | The acting user is only the token `sub` via `ICurrentUser`; picture routes carry no id at all | "id in body/query/header is ignored" tests; `Put_VictimIdInQueryHeaderAndForm_IsIgnored...` | Low |
| A7 | Intercepted authorization code | Authorization Code + PKCE (S256), public client, no client secret | `ClientSignInTests` | Low |
| A8 | Stolen access token replayed | Short lifetime; token is never put in a URL, profile body, log line or handoff link (`ProfileResponse_HoldsNoTokenOrPictureUrl`); transport must be HTTPS (the API redirects to HTTPS; the client adds HSTS outside Development) | tests above; deployment must terminate TLS | Medium: a stolen live token works until `exp` (≤ 5 min + 30 s). No revocation list, which is the normal bearer-token trade-off |

### 3.2 Authorization

| # | Threat | Mitigation | Verified by | Residual |
|---|---|---|---|---|
| Z1 | Signed-in user without the permission calls a protected operation | One policy per scope, policy name = scope; a fallback policy denies anonymous callers on anything unmarked | `ScopePolicyTests`, `AuthorizationReflectionTests` (fails if any action lacks `[Authorize]`/`[AllowAnonymous]`), `Put_ReadOnlyScope_Returns403`, `Get_WriteOnlyScope_Returns403` | Low |
| Z2 | Read or change another user's profile by changing an id (IDOR) | `UserService.Update`/`Delete` call `UserRules.EnsureSelf`; picture routes are `/me/picture` only | `UsersEndpointsTests.Update_AnotherUsersProfile_Returns403` / `Delete_AnotherUsersProfile_Returns403`, `PictureRouteWithSomeoneElsesId_DoesNotExist` | Low |
| Z3 | Over-broad scopes | Least privilege: reading the picture needs `users.read`, changing it needs `users.write`; neither grants listing, inventory, messaging or admin rights | `Get_ListingsScopeOnly_Returns403` | Low |
| Z4 | Scope lookalikes (`users.writer`, `USERS.WRITE`) | Exact, case-sensitive whole-word match | `ScopePolicyTests` | Low |
| Z5 | Picture exposed through a public endpoint | There is no public route to a profile picture. `/api/users/{id}/summary` (anonymous) returns only id, names, campus | `PublicEndpoints_NeverExposeThePicture` | Low |
| Z6 | CORS lets another site call the API from a browser | Allow-list of client origins; empty list allows none | `CorsTests` | Low |

The scope each operation needs is listed in [authentication.md §4](authentication.md) and, for the new routes, below.

### 3.3 Profile data

| # | Threat | Mitigation | Verified by | Residual |
|---|---|---|---|---|
| P1 | Oversized or malformed profile fields | Length and presence rules in `UserRules`, mirrored by column limits | `UserRulesTests`, `Create_InvalidProfile_Returns400WithError` | Low |
| P2 | Account takeover through email collision | Email comes from the validated token, never the body; unique index | `UserService.Create` tests | Low |
| P3 | Secrets or tokens in profile data | `UserItemDto` has no token or URL field; the picture is referenced by a boolean | `ProfileResponse_HasExactlyTheDocumentedFields`, `ProfileResponse_HoldsNoTokenOrPictureUrl` | Low |
| P4 | Personal data in logs | The API logs no request headers, bodies or tokens; EF command logging is at Warning | code review; no logging calls in the Users path | Medium: not enforced by a test; keep it that way in review |

### 3.4 Image upload and storage

| # | Threat | Mitigation | Verified by | Residual |
|---|---|---|---|---|
| I1 | Unsupported or dangerous type (SVG, HTML, GIF, executables) | Allow-list JPEG, PNG, WebP, configured in `ProfilePicture:AllowedContentTypes` (config can only narrow the built-in list) | `Put_UnsupportedFormat_Returns400AndKeepsTheSavedPicture` (gif, svg, html, octet-stream) | Low |
| I2 | Misleading `Content-Type` (script sent as `image/png`) | The bytes must match the type's signature, not just the header | `Put_ScriptClaimingToBeAPng...`, `Put_PngBytesLabelledAsJpeg...` | Low |
| I3 | Truncated or corrupt image, declared-size lies | Structural check: JPEG ends `FFD9`; PNG has `IHDR` with non-zero size and a closing `IEND`; WebP RIFF size equals the file length and starts with a WebP chunk | `ProfilePictureRulesTests`, `Put_TruncatedJpeg/Png...` | Medium: a structure check is not a decode. An image that is well-formed but exploits a decoder bug in a viewer is not detected. Mitigated by `nosniff`, no inline rendering of attacker-controlled HTML, and serving only to the owner |
| I4 | Oversized upload (storage or memory exhaustion) | 2 MiB limit checked on the declared length *before* reading; the read is bounded by it; `[RequestSizeLimit(4 MiB)]` stops Kestrel buffering more | `Put_OneByteOverTheLimit...`, `Put_ExactlyAtTheSizeLimit_Succeeds` | Low. The 4 MiB request cap is not enforced by the in-memory test server; verified by hand against Kestrel (manual step M5: 10 MiB returns 400 "Request body too large") |
| I5 | Path traversal through the stored name | The name is generated (`{guid}.{ext}`), never taken from the client; `LocalFileStorage` additionally rejects `..`, separators and any path escaping the root | `LocalFileStorageTests` | Low |
| I6 | Another user reads or overwrites the file | Files sit under `<root>/<owner id>/`; the service derives the owner from the token and only opens the name on the caller's own row | `Get_AnotherUser_NeverSeesMyPicture`, `Put_AnotherUser_ReplacesOnlyTheirOwnPicture` | Low |
| I7 | Cached or sniffed private image | `Cache-Control: private, no-store`, `X-Content-Type-Options: nosniff`, served with the stored content type | `Get_Picture_IsNeverCachedAndNotSniffed` | Low |
| I8 | Failed upload leaves a half-saved profile | Order: validate → write new file under a new name → update the row → delete the old file. A failed row update deletes the new file; a failed cleanup is ignored (an orphan is harmless) | `UserProfilePictureServiceTests` (storage down, DB down, cleanup fails), `Put_StorageDown...KeepsTheSavedPicture` | Low |
| I9 | Storage error leaks paths, accounts or credentials | `IOException`/`UnauthorizedAccessException` from storage become `DependencyUnavailableException` with a fixed message → 503 `{ "error": "Profile picture storage is unavailable. Try again later." }` | `AssertNoInternalsLeaked` tests with a deliberately leaky fault | Low |
| I10 | Metadata (EXIF location) in the stored image | Not stripped | none | Accepted: the image is private to its owner. Re-encoding on upload is the fix if pictures ever become visible to others |
| I11 | Disk is local to one API instance | Storage sits behind `IFileStorage`; the cross-device guarantee is "shared, persistent storage" | cross-device tests use the same store for both devices | Medium: with more than one API instance the picture root must be a shared volume or an object-store `IFileStorage`. Single-instance deployments are unaffected |

### 3.5 Device and session lifecycle

| # | Threat | Mitigation | Verified by | Residual |
|---|---|---|---|---|
| S1 | Session or token copied between devices | Nothing is copied: each device runs its own sign-in and gets its own token (distinct `jti`). Profile data follows the *account*, which the API looks up by `sub` | `PictureUploadedOnDeviceA_IsServedToDeviceBAfterAnIndependentSignIn` asserts the two tokens differ | Low |
| S2 | Lost device keeps access after sign-out | Sign-out clears the client cookie and ends the Keycloak session (`/signout` → end-session endpoint). That device then has no token; the API rejects anonymous calls | `SigningOutOfDeviceA_RemovesItsAccessButNotDeviceBs`, `SignOut_GoesToTheProvidersEndSessionEndpoint...`; cookie removal is manual step M3 | Medium: a token already exfiltrated stays valid until `exp` (A8) |
| S3 | Auth cookie stolen by script or sent in clear | `HttpOnly`, `SameSite=Lax`, `Secure` outside Development, 8 h absolute lifetime, no sliding expiry | `ClientSignInTests` | Low |
| S4 | CSRF on state-changing client pages | Razor Pages antiforgery on forms. The API itself uses bearer tokens, not cookies, so a cross-site request carries no credentials | framework default | Low |
| S5 | Expired token mid-session | API answers 401; the client redirects to sign-in (or returns 401 JSON to script calls) | `ClientSignInTests`, `ExpiredTokenOnADevice_IsRejectedAndAFreshSignInRecoversTheSamePicture` | Low |

### 3.6 Configuration and secrets

| # | Threat | Mitigation | Verified by | Residual |
|---|---|---|---|---|
| C1 | Secret committed to source control | The API and client hold none. Connection string uses Windows integrated security; the client is a public PKCE client; the realm export has no passwords | `ConfigurationHygieneTests` (settings, realm export, no tracked `.env`/`.pem`/`.pfx`/`.key`) | Low |
| C2 | Secret in client-side code | Browser code only calls the Razor app; the access token stays server-side in the cookie | `ConfigurationHygieneTests.ClientSettings_ContainNoClientSecret` | Low |
| C3 | Dev settings reach production | `Authentication:Authority` is empty in `appsettings.json` and the app refuses to start without it; HTTPS metadata is required unless Development; Swagger and auto-migration only run in Development | `AuthenticationSetupTests.MissingAuthorityOrAudience_RefusesToStart` | Low |
| C4 | Leaked Keycloak admin password | Compose file requires `KEYCLOAK_ADMIN_PASSWORD` from the environment (`:?` fails if unset); `.env` is git-ignored | `KeycloakCompose_TakesTheAdminPasswordFromTheEnvironment`, `Gitignore_ExcludesEnvFilesAndUploadedImages` | Low |

Approved secret store: **environment variables**, never a committed file. On a developer machine they come from a git-ignored `.env` (Keycloak admin password) or `dotnet user-secrets` (any future API secret); on a deployed host they are set in the host's environment as `Section__Key` settings (for example `Authentication__Authority`). Nothing in this repository needs a real secret today: the API verifies tokens with Keycloak's public keys and the client is a public PKCE client. The first secret added must go into the environment, not an `appsettings` file, and `ConfigurationHygieneTests` will fail if it does. Accepted limitation: environment variables are not rotated or audited by a vault; moving to a managed store (Azure Key Vault, Azure DevOps secret variables) is a follow-up if a real secret appears.

## 4. Authorization rules for the new operations

| Operation | Required scope | Who may call | Failure responses |
|---|---|---|---|
| `PUT /api/users/me/picture` | `users.write` | The signed-in user, on their own profile only | 400 invalid image; 401 bad/missing token; 403 missing scope; 404 no profile; 503 storage down |
| `GET /api/users/me/picture` | `users.read` | The signed-in user, own picture only | 401; 403; 404 no picture; 503 |
| `DELETE /api/users/me/picture` | `users.write` | The signed-in user, own picture only | 401; 403; 404 no picture |

Design decision: these routes have no `{id}`. A caller cannot ask for someone else's picture, so there is no id to tamper with and no "forbidden vs not found" difference to leak whether another user has a picture.

## 5. Accepted risks and follow-ups

1. Stolen live token works until `exp` (A8). Mitigation is the 5-minute lifetime; no revocation.
2. Image decoding is not performed (I3), and EXIF is not stripped (I10). Revisit before any picture becomes visible to other users.
3. Local-disk storage (I11) needs a shared volume or object store for multi-instance hosting.
4. Request logging of personal data is controlled by review, not by a test (P4).
5. No concurrency token on the profile row (found in code review): a profile save racing a picture upload can leave the row pointing at a deleted file. Narrow window on a single instance; a rowversion column would close it.
6. No rate limiting on uploads: a signed-in user can upload repeatedly (each upload replaces the last, so storage per user is bounded to one picture of ≤ 2 MiB).
