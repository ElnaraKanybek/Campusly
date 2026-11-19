# Milestone 4: work items

Team board for Milestone 4 (GitHub Issues, as in Milestone 3). Create one issue per row and one sub-issue per task bullet, then link commits and PRs with `#<item>`. Effort is in story points (1 ≈ half a day) so the split balances on complexity, not task count.

**Rules from the brief, applied here**

- One accountable owner per task. Every owner validates their own change (runs the tests listed under *Acceptance*) before opening the PR.
- A *different* member reviews each implementation PR. The reviewer is listed per item; nobody reviews their own.
- Interfaces and rules below are agreed **before** parallel work starts (Decisions D1–D5), so the four tracks can integrate without guessing.
- Documentation and AI-assisted drafts do not count as an owner's contribution on their own. The status column should only say **Done** once the owner has run the checks and addressed review feedback; the draft code and documents in this branch are a starting point for the owners to verify, change and take responsibility for.

## Decisions to record first (D1–D5)

| ID | Decision | Detail |
|---|---|---|
| D1 | Route and scope contract | `PUT/GET/DELETE /api/users/me/picture`; read = `users.read`, write/delete = `users.write`; no id in the route |
| D2 | Limits and types | ≤ 2 MiB; JPEG, PNG, WebP; signature and structure must match |
| D3 | Error contract | `{ "error": string }`; 400 invalid image, 404 none, 503 storage down with a fixed message |
| D4 | Storage interface | `IFileStorage(ownerId, storedFileName)`; keyed instance `profile-pictures`, separate root from listing images; the profile row stores only name + content type |
| D5 | Token rules | Issuer, audience, signature, expiry validated by the API; RS256 only; 30 s skew; acting user is only `sub` |

## Board

Owners are the same three GitHub users as Milestone 3 (`docs/work-items.md`): **Fanuel Wara** (`@fwara07`), **Elnara Kanybek** (`@ElnaraKanybek`), **Semen Kovalenko** (`@SafeGrind`). Each person keeps the area they owned in M3: Semen identity, Elnara users, Fanuel media and the PR. Tasks are published as GitHub Issues in `ElnaraKanybek/Campusly` the same way as in M3 (parent story, one sub-issue per task); issue numbers go in the first column once created.

| ID | Work item | Layer / service | Owner | Reviewer | Effort | Depends on | Status |
|---|---|---|---|---|---|---|---|
| M4-0 | Record decisions D1-D5 in this file and the PR description | docs | Fanuel | Elnara | 1 | none | |
| M4-1 | **Authentication and authorization hardening** | Api / Authorization | Semen | Elnara | 5 | M4-0 | |
| M4-2 | **Profile-picture domain and persistence** | Domain, Data | Elnara | Fanuel | 5 | M4-0 | |
| M4-3 | **Profile-picture endpoints and service** | Api, Client | Fanuel | Semen | 8 | M4-2 | |
| M4-4a | **Picture and cross-device tests** | tests (unit, integration, e2e) | Elnara | Semen | 5 | M4-3 | |
| M4-4b | **Authentication, contract and configuration tests** | tests (unit, integration, contract) | Semen | Fanuel | 3 | M4-1, M4-3 | |
| M4-5a | Threat model: authentication, authorization, session lifecycle, secrets | docs, config | Semen | Elnara | 3 | M4-1 | |
| M4-5b | Threat model: profile data, image upload and storage | docs | Elnara | Semen | 2 | M4-3 | |
| M4-6 | Evidence, manual verification (M1-M5) and the milestone PR | docs / PR | Fanuel | Elnara | 3 | all | |

Balance: Fanuel 12, Elnara 12, Semen 11 points. Nobody reviews their own item, and each person reviews work from both teammates.

The PR targets the Milestone 3 integration branch, `feature/milestone-3-layered-service-development`, from `feature/milestone-4-security`. Keep the branch after merge.

### M4-1 Authentication and authorization hardening (Semen, Api/Authorization)

Tasks
- [ ] Pin `ValidAlgorithms` to RS256 and set clock skew to 30 s in `AuthenticationSetup.cs`
- [ ] Review the endpoint-to-scope table in `authentication.md` §4 and add the three picture routes
- [ ] Mark the three M3 known gaps resolved in `authentication.md` §6 (ownership check was already in `UserService`)

Acceptance
- A validly signed RS512 token returns 401 (`Put_TokenSignedWithAnUnpinnedAlgorithm_Returns401`)
- `AuthenticationSetupTests` pass (flags, pin, 30 s, refuses to start without authority/audience)
- `AuthorizationReflectionTests` still pass (every action has an auth attribute)
- Mutation check recorded: removing the pin fails the test above

### M4-2 Profile-picture domain and persistence (Elnara, Domain + Data)

Tasks
- [ ] `ProfilePictureRules.Validate` (size, signature, structure) in Domain, with no I/O
- [ ] `UserProfile.ProfilePictureFileName` / `ProfilePictureContentType` and migration `AddProfilePicture`
- [ ] Rename `IFileStorage` owner parameter; confirm `LocalFileStorage` path-safety tests still pass
- [ ] `DependencyUnavailableException`

Acceptance
- `ProfilePictureRulesTests` pass, including exactly-at-limit and one-byte-over
- `dotnet ef migrations add` produces only the two nullable columns; the app starts and migrates a clean database
- `LocalFileStorageTests` pass

### M4-3 Profile-picture endpoints and service (Fanuel, Api + Client)

Tasks
- [ ] `UserService.SetProfilePicture` / `OpenProfilePicture` / `RemoveProfilePicture` (validate → save new → update row → delete old; clean up on failure; generic message on storage errors)
- [ ] `UsersController` routes with try/catch per action, private headers, `[RequestSizeLimit]`
- [ ] `UserItemDto.HasProfilePicture`; keyed storage registration and `ProfilePicture:*` settings
- [ ] Client: `UsersApi.UploadPicture`, `ApiClient.PutFileResult`, handle unparseable 2xx bodies
- [ ] `CampusMarketplace.Api.http` requests; regenerate `docs/swagger.json`

Acceptance
- `UserProfilePictureServiceTests` and `ProfilePictureEndpointsTests` pass
- 401 / 403 / 404 / 400 / 503 are each demonstrated in the `.http` file
- The 406-on-error bug stays fixed (`Get_NoPictureYet_Returns404WithError`)

### M4-4a / M4-4b Security and cross-device tests (4a Elnara: picture, cross-device; 4b Semen: auth, contract, configuration)

Tasks
- [ ] `ProfilePictureEndpointsTests`: success, each rejection leaves the saved picture unchanged, scope and other-user cases, id tampering, outage
- [ ] `CrossDeviceProfilePictureTests`: independent sign-ins, sign-out, expiry, other account, outage
- [ ] `UsersContractTests` and `UsersApiContractTests`; swagger drift test
- [ ] `ConfigurationHygieneTests`
- [ ] Test doubles: `StorageFaults` (fault-injecting storage), `TestTokenIssuer` (`jti`, wrong algorithm)
- [ ] Mutation check of at least four controls, recorded in `milestone-4-security.md` §4

Acceptance
- `dotnet test CampusMarketplace.sln` passes; every new test asserts a status code and persisted or returned state
- Each mutation fails at least one test
- Tests are deterministic: no Keycloak, no real object store

### M4-5a / M4-5b Threat model, secrets and configuration (5a Semen: sections 3.1, 3.2, 3.5, 3.6; 5b Elnara: sections 3.3, 3.4)

Tasks
- [ ] `threat-model.md` covering authentication, authorization, profile data, image upload/storage, device/session lifecycle, configuration
- [ ] Name the approved secret store and where each environment's values live (the threat model says "environment variables or the team's secret store"; confirm which)
- [ ] Confirm `.env`/`App_Data` ignore rules and `deploy/keycloak` compose behaviour

Acceptance
- Every mitigation in the threat model points at a test or a manual step, and every accepted risk says so
- A reviewer can find, for each threat, the control and its evidence

### M4-6 Evidence, manual verification and PR (Fanuel)

Tasks
- [ ] Record M1–M4 manual results with Keycloak running (screenshots or terminal output)
- [ ] Screenshot of this board showing owners, dependencies and completion
- [ ] Open the PR into `feature/milestone-3-layered-service-development` with the milestone number and title, change summary, security validation results and review notes; link every commit and PR to its item
- [ ] Submit the PR link on Lea

Acceptance
- Evidence list in the PR matches the submission checklist: board, threat model, cross-device flow, test results, manual notes
- Every implementation PR shows an approving review from someone other than its author
