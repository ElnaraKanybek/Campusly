# Milestone 4: security, and a profile picture that follows the account

Status: implemented on `feature/milestone-4-security`; PR #132
Created: 2026-11-19
Issues: #118 (security, tasks #119, #120, #121), #122 (profile picture, tasks #123 to #128), #129 (governance, tasks #130, #131)

> **Process note.** The other plans in this folder were written and approved before coding (Gate 1). This one was written after the implementation, from the code and the decisions D1 to D5 that guided it (see `docs/milestone-4-work-items.md`). It records what was decided and why so a reviewer can check the code against it; it does not claim a prior approval. The PR checklist item for Gate 1 is left for the reviewer to judge.

## Goal
Protect the service and show that a user's profile data follows their *account* across devices:
- Tokens are validated strictly (issuer, audience, signature, algorithm, expiry) and each operation needs only its own scope.
- A user uploads a profile picture on Device A, signs in independently on Device B, and gets the same picture. Another user cannot read or replace it, and signing out of a device removes that device's access.
- Threats and mitigations are documented, secrets stay out of source control, and every control has a test.

## What already existed (Milestone 3)
- **Authentication:** JWT bearer against Keycloak, issuer/audience/lifetime/signature checks, `sub` required, one policy per scope, a fallback policy, `ICurrentUser` (`Authorization/`). 62 tests in `Auth/`.
- **Ownership:** `UserService.Update` and `Delete` already call `UserRules.EnsureSelf` (so the M3 known gap 1 in `docs/authentication.md` was already fixed, only the document was stale).
- **Storage:** `IFileStorage` and `LocalFileStorage` with path-safety checks, used for listing photos.
- **Client:** OIDC code + PKCE, an `HttpOnly` auth cookie holding the tokens, `/signout` ending the Keycloak session.

## Gaps against the brief
1. No profile picture exists, so the cross-device journey cannot be shown.
2. The access token accepts any signing algorithm the key verifies, and clock skew is the 5 minute default (M3 known gaps 2 and 3).
3. No threat model, no test that secrets stay out of configuration, no contract tests, no cross-device test.
4. `ApiClient.Send` catches only network errors, so a 2xx body that does not parse would crash a page.

## Decisions
- **D1, routes and scopes.** `PUT/GET/DELETE /api/users/me/picture`. No `{id}`: the acting user is the token `sub`, so there is nothing to tamper with and no "403 versus 404" difference that reveals whether another user has a picture. Read needs `users.read`; write and delete need `users.write` (existing scopes, nothing new to grant).
- **D2, validation (`Domain/Services/ProfilePictureRules`).** At most 2 MiB (configurable downwards), JPEG/PNG/WebP, signature must match the declared type, and the file must be structurally complete (JPEG end marker, PNG `IHDR` with non-zero size and closing `IEND`, WebP RIFF length equals the file length). The size is checked on the declared length before the file is read, so a large upload is never buffered. `[RequestSizeLimit(4 MiB)]` caps the body at the server.
- **D3, errors.** `{ "error": string }`: 400 invalid image, 404 no profile or no picture, 503 storage failure. A new `DependencyUnavailableException` maps to 503 with a fixed message, so storage errors (paths, accounts) never reach the caller.
- **D4, storage.** The profile row stores only a generated file name and content type, never a path or a URL. Pictures live in their own root (`ProfilePicture:StorageRoot`), separate from the publicly served listing photos, through a keyed `IFileStorage`. The interface's first parameter is renamed `ownerId` (callers are positional). Each upload gets a new file name; order is validate, save new, update row, delete old, so a failure at any step leaves the saved picture intact (a failed cleanup leaves a harmless orphan).
- **D5, tokens.** `ValidAlgorithms = [RS256]` and `ClockSkew = 30 s`. Nothing about the token goes into profile data, URLs or logs.
- **Picture is private.** There is no public route to it. It is served only to its owner, with `Cache-Control: private, no-store` and `X-Content-Type-Options: nosniff`.
- **Cross-device test is API-level.** Each "device" is a separate `HttpClient` with its own independently issued token (distinct `jti`, asserted different). A full browser journey is covered by the manual steps M1 to M3 instead.

## Tasks (by issue)
- **#119 Api:** pin RS256 and 30 s skew; update `docs/authentication.md`.
- **#123 Domain:** `ProfilePictureRules`, `ProfilePictureContent`, `DependencyUnavailableException`.
- **#124 Data:** two nullable columns on `Users`, migration `AddProfilePicture`, `ownerId` rename.
- **#125 Api:** `UserService` set/open/remove, three controller routes, `hasProfilePicture` on `UserItemDto`, keyed storage registration, `.http`, `api-contracts.md`, `swagger.json`.
- **#126 Client:** `UsersApi.UploadPicture`, `ApiClient.PutFileResult`, tolerate unparseable 2xx bodies.
- **#127 Tests:** picture endpoints and cross-device tests, `StorageFaults` test double.
- **#120 Tests:** token settings, contract tests (client and live OpenAPI), configuration hygiene.
- **#121, #128 Docs:** `docs/threat-model.md`.
- **#130, #131 Governance:** decisions, evidence and manual verification (`docs/milestone-4-security.md`), board, PR.

## Test plan
- **Unit:** `ProfilePictureRulesTests` (boundaries, each malformed shape), `UserProfilePictureServiceTests` (each failure leaves the profile unchanged), `AuthenticationSetupTests`, `UsersApiContractTests`, `ConfigurationHygieneTests`.
- **Integration (real JWT handler, LocalDB, fault-injecting storage):** `ProfilePictureEndpointsTests`, `CrossDeviceProfilePictureTests`, `UsersContractTests`.
- **Mutation check:** remove image validation, the algorithm pin, the read scope and the generic storage error in turn; each must fail a test.
- **Manual (real Keycloak):** M1 to M6 in `docs/milestone-4-security.md`.

## Out of scope (accepted risks, listed in `docs/threat-model.md`)
Decoding or re-encoding images, stripping EXIF, access-token revocation, rate limiting uploads, and object storage for multi-instance hosting.
