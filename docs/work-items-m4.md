# Work items: Milestone 4 (Security)

Generated from `scripts/work-items/items.mjs` by `node scripts/work-items/cli.mjs render`. Published as GitHub Issues in `ElnaraKanybek/Campusly`: one parent **User Story** per service area, with one **sub-issue per task**.

| User story | Area | Assignee | Tasks done |
|---|---|---|---|
| Validate every token strictly and apply least-privilege authorization | Security | @SafeGrind | 0/3 |
| Keep my profile picture with my account across devices | Profile picture | @fwara07 | 0/6 |
| Record decisions, evidence and manual verification for Milestone 4 | Governance | @fwara07 | 0/2 |

## Validate every token strictly and apply least-privilege authorization

**User story:** As a student, I want the API to accept only genuine, current tokens issued for it and to give each operation only the scope it needs, so that nobody can act as me or exceed their permissions.

### Description
Builds on the Milestone 3 resource-server setup (`docs/authentication.md`). Milestone 4 pins the algorithm, shortens clock skew and proves the controls with tests, including mutation checks. Decision D5.

### Acceptance criteria
- [ ] Missing, expired, malformed, wrong-issuer, wrong-audience, badly signed, unsigned and wrong-algorithm tokens return 401; a valid token is accepted.
- [ ] Only RS256 is accepted and clock skew is 30 seconds.
- [ ] A signed-in user without the required scope gets 403 on every protected operation; the scope each operation needs is documented.
- [ ] The acting user is only the token `sub`; changing an id in the route, query, header or body never reaches another user's data.
- [ ] Removing each control (issuer, audience, lifetime, signature, algorithm pin) makes at least one test fail.

### Tasks
- [ ] Api: Pin RS256 and tighten clock skew (5 points, reviewer: Elnara)
- [ ] Tests: Authentication, contract and configuration tests (3 points, reviewer: Fanuel)
- [ ] Docs: Threat model: authentication, authorization, session lifecycle, secrets (3 points, reviewer: Elnara)

**Assignee:** @SafeGrind

| # | Layer | Task | Assignee | Status |
|---|---|---|---|---|
| 1 | Api | Pin RS256 and tighten clock skew (5 points, reviewer: Elnara) | @SafeGrind | To do |
| 2 | Tests | Authentication, contract and configuration tests (3 points, reviewer: Fanuel) | @SafeGrind | To do |
| 3 | Docs | Threat model: authentication, authorization, session lifecycle, secrets (3 points, reviewer: Elnara) | @SafeGrind | To do |

## Keep my profile picture with my account across devices

**User story:** As a student, I want to upload a profile picture once and see it when I sign in on another device, without anyone else being able to read or replace it.

### Description
The picture follows the account (token `sub`), never a copied session or token. Routes are `/api/users/me/picture` (decision D1), validated and stored privately (D2-D4). Flow and evidence: `docs/milestone-4-security.md`.

### Acceptance criteria
- [ ] `PUT /api/users/me/picture` (users.write) accepts JPEG, PNG or WebP up to 2 MiB; unsupported formats, misleading content types, malformed or oversized files return 400 and leave the saved picture unchanged.
- [ ] `GET /api/users/me/picture` (users.read) returns the image with `Cache-Control: private, no-store`; `DELETE` returns 204.
- [ ] Device B signing in independently as the same user receives the picture Device A uploaded; another user's credentials cannot read or replace it.
- [ ] A storage failure returns 503 with a fixed message and leaves the profile consistent; no path, account or credential is exposed.
- [ ] No access token appears in profile data, image URLs, logs or handoff links.

### Tasks
- [ ] Domain: Profile-picture rules and exception (2 points, reviewer: Fanuel)
- [ ] Data: Profile-picture columns, migration and storage interface (3 points, reviewer: Fanuel)
- [ ] Api: Picture service and endpoints (8 points, reviewer: Semen)
- [ ] Frontend client: Client upload call and tolerant response handling (included in the 8 points above)
- [ ] Tests: Picture and cross-device tests (5 points, reviewer: Semen)
- [ ] Docs: Threat model: profile data and image upload/storage (2 points, reviewer: Semen)

**Assignee:** @fwara07

| # | Layer | Task | Assignee | Status |
|---|---|---|---|---|
| 1 | Domain | Profile-picture rules and exception (2 points, reviewer: Fanuel) | @ElnaraKanybek | To do |
| 2 | Data | Profile-picture columns, migration and storage interface (3 points, reviewer: Fanuel) | @ElnaraKanybek | To do |
| 3 | Api | Picture service and endpoints (8 points, reviewer: Semen) | @fwara07 | To do |
| 4 | Frontend client | Client upload call and tolerant response handling (included in the 8 points above) | @fwara07 | To do |
| 5 | Tests | Picture and cross-device tests (5 points, reviewer: Semen) | @ElnaraKanybek | To do |
| 6 | Docs | Threat model: profile data and image upload/storage (2 points, reviewer: Semen) | @ElnaraKanybek | To do |

## Record decisions, evidence and manual verification for Milestone 4

**User story:** As a reviewer, I want the agreed contracts, the test results and the manual verification steps in one place, so that I can confirm the security work passed review and verification.

### Description
Submission evidence: board, threat model, cross-device flow, test results and manual notes in the milestone PR, targeting `feature/milestone-3-layered-service-development`.

### Acceptance criteria
- [ ] Decisions D1-D5 are recorded before parallel work and linked from the PR.
- [ ] Manual steps M1-M5 in `docs/milestone-4-security.md` have recorded results from a run with Keycloak.
- [ ] The PR description lists summary, security validation results and review notes, and every task links its commits and PR.
- [ ] Every implementation PR has an approving review from someone other than its author.

### Tasks
- [ ] Docs: Record decisions D1-D5 (1 point, reviewer: Elnara)
- [ ] Docs: Evidence, manual verification and milestone PR (3 points, reviewer: Elnara)

**Assignee:** @fwara07

| # | Layer | Task | Assignee | Status |
|---|---|---|---|---|
| 1 | Docs | Record decisions D1-D5 (1 point, reviewer: Elnara) | @fwara07 | To do |
| 2 | Docs | Evidence, manual verification and milestone PR (3 points, reviewer: Elnara) | @fwara07 | To do |
