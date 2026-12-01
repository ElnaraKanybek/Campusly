# Milestone 4, Part 2: Review Another Team

## Review identity

- **Reviewing repository:** `https://github.com/ElnaraKanybek/Campusly`
- **Reviewing branch:** `feature/milestone-4-part-2-review`
- **Reviewed repository:** `https://github.com/Web-III-Team/Web_III_FinalProject`
- **Reviewed branch:** [`feature/milestone-4-security`](https://github.com/Web-III-Team/Web_III_FinalProject/tree/feature/milestone-4-security)
- **Reviewed commit:** [`f86a6030d0f9de9fcaa687fe44eb8266458fd9ac`](https://github.com/Web-III-Team/Web_III_FinalProject/commit/f86a6030d0f9de9fcaa687fe44eb8266458fd9ac)
- **Review mode:** read-only isolated worktree
- **Review date:** 2026-11-30
- **Human confirmation:** Semen Kovalenko confirmed the review result; no finding was filed

No files were changed, committed, pushed, or issued in the reviewed repository. No solution was copied into this repository.

## Review procedure

The review read the other team’s startup documentation, architecture notes, threat model, Milestone 4 evidence, security audit, existing review records, and available project-review guidance before inspecting implementation and tests. The reviewed branch was checked in a detached isolated worktree.

Commands run against the reviewed branch:

- `dotnet restore ClubEvents.slnx` — succeeded.
- `dotnet test ClubEvents.slnx --no-restore` — succeeded.
- Result: **769 tests passed, 0 failed, 16 skipped**.
- The skipped tests were PostgreSQL checks requiring isolated database configuration, as documented by the reviewed repository. They were not counted as passed.

## Areas reviewed

| Area | Evidence inspected | Result |
|---|---|---|
| Authentication | `src/Profile.Api/Program.cs`, JWT setup, profile authentication tests | Signature, issuer, audience, lifetime, algorithm, malformed, unsigned, missing-sub, and missing-token cases were covered. |
| Authorization and identity | `src/Profile.Api/Security/ProfileSecurity.cs`, `src/Profile.Api/Endpoints/ProfileEndpoints.cs`, `src/Profile.Api/Application/ProfileService.cs` | The acting identity is taken from the validated token subject; profile and picture operations are owner-bound. Changing a route id cannot select another user. |
| Profile picture | Profile endpoints/service and storage implementations | Format, signature/structure, size, replacement cleanup, private response headers, and cross-device behavior were implemented and tested. |
| Secrets and configuration | `appsettings*.json`, configuration hygiene tests, threat model | No committed production credentials, signing keys, or exposed tokens were identified in the reviewed material. |
| Layering | API, service, and persistence paths for profile/security functionality | The reviewed profile flow follows endpoint/API → service → repository/storage boundaries. |
| Client boundary | Client HTTP/auth/profile paths | The client communicates with the API over HTTP; token values are not placed in profile URLs or response fields. |
| Automated tests | Profile integration/auth/failure tests and cross-device tests | Required success and documented failure cases were present for the reviewed security and profile-picture claims. |

## Confirmed findings

**None.** No new P0, P1, P2, or P3 security, correctness, layering, test, or agent-guidance finding was confirmed from the reviewed branch.

The reviewed branch already contained review records and work-item history. No duplicate item was created.

## Candidates considered and rejected

| Candidate | Evidence and decision |
|---|---|
| PostgreSQL tests were skipped | The test run reported 16 skipped tests. The reviewed repository documents these as PostgreSQL checks requiring isolated database configuration. This is an environment limitation, not a confirmed implementation defect. |
| Live Supabase persistence was not verified | The reviewed documentation identifies hosted persistence, TLS, and real-account browser verification as unexecuted prerequisites. Since the repository does not claim those checks passed, this was not filed as a code finding. |
| No independent real-account two-browser test | The documented limitation is explicit, and automated cross-device tests cover shared persistence behavior. This was not enough to confirm an implementation defect. |
| Missing project-review skill files in the initial checkout | The reviewed branch’s available repository evidence and read-only review were used; absence of a local copy in the initial checkout was not treated as an application defect. |

## Work items

No GitHub Issue was created. There is no work-item link to provide because the review produced no confirmed finding. If the human reviewer confirms a finding later, the owning team must create it on the reviewed team’s GitHub tracker with the required severity, area, evidence, acceptance criteria, Milestone 4 link, and reviewing-team identification.

## Skills and agents

No Campusly skill or agent was changed. The reviewed branch did not expose a confirmed missing repeatable check in Campusly’s own process. In particular, the review procedure already requires:

- read-only review of the other repository;
- confirmation of candidate findings in code, tests, docs, or command output;
- build/test validation;
- checks for authentication, authorization, profile-picture behavior, secrets, layering, and tests; and
- recording rejected candidates rather than filing unsupported work items.

The considered finding was “no independent real-account two-browser test.” It does not justify a guidance change because the reviewed team explicitly documented the limitation and supplied automated cross-device coverage. The review record itself preserves that reasoning for repeatability.

## Submission status and remaining external actions

- Review record: this file, on `feature/milestone-4-part-2-review`.
- Skills/agents diff: none; no update was warranted.
- Work-item links: none; no confirmed finding.
- Human confirmation: confirmed by Semen Kovalenko; no finding was filed.
- GitHub PR: not created by this repository-side change. After human confirmation, open a PR from `feature/milestone-4-part-2-review` to `feature/milestone-3-layered-service-development` with the Milestone 4 Part 2 title, reviewed team, this review record, work-item status, and guidance decision.

The reviewed repository remains unchanged.
