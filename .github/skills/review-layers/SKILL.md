---
name: review-layers
description: Review a Campusly change for layer boundaries, a scope policy on every endpoint, user id from the token only, and 401/403 test coverage. Use before opening a PR, or when reviewing someone else's PR; records each finding as Fixed or Deferred.
---

# Review layers

Used by the `code-review` agent. It is read-only: findings are recorded, fixes go back to the layer agent that owns the code.

## 1. Scope the diff

1. `git fetch` and `git diff --stat origin/feature/milestone-3-layered-service-development...HEAD` (or the PR's files).
2. Group the changed files by project: `Domain`, `Data`, `Api`, `Client`, `tests`, `docs`. Review each group against its section below.

## 2. Run the checks

1. `dotnet build CampusMarketplace.sln -nologo`: 0 errors, no new warnings.
2. `dotnet test CampusMarketplace.sln`. On an ARM64 Windows machine run the integration project as x64: `dotnet test tests/CampusMarketplace.IntegrationTests -a x64`.
3. Report passed / failed / skipped. Never claim a pass without running the commands; list anything that could not run.

## 3. Review checklist

**Layer boundaries**
- [ ] `Domain.csproj` has no `PackageReference` / `ProjectReference`; rules are `static`, pure, take `DateTime now`.
- [ ] `Data.csproj` references Domain only; configuration is in `Configurations/`; no hard FK to `Listings` from Inventory / Media / Messaging.
- [ ] Repositories hold no business or authorization rules; each write calls `SaveChangesAsync`; list reads use `AsNoTracking()`.
- [ ] Controllers are thin: service interface injected, `ToDto()` mapping, explicit `try/catch`, `{ error }` bodies, correct status codes.
- [ ] Services reach other areas only through service interfaces (only exception: `SearchRepository` → `Listings`, read-only) and return models, not DTOs.
- [ ] `Client` has no reference to Api / Data / Domain; HTTP and published DTO shapes only.

**Scope policy on every endpoint**
- [ ] Every action has `[Authorize(Policy = Scopes.X)]` or an explicit, justified `[AllowAnonymous]`.
- [ ] No write endpoint (`POST`/`PUT`/`PATCH`/`DELETE`) is anonymous or guarded only by a `.read` scope; the scope fits the action (`.read` / `.write` / `catalog.admin`).
- [ ] `AuthorizationReflectionTests` still passes (it fails when an action has neither).

**User id from token claims only**
- [ ] The caller's id and email come from `ICurrentUser`; no request DTO, route or query value carries the caller's buyer / sender / reader / seller / user id.
- [ ] Owner and participant checks (`EnsureSelf`, `EnsureParticipant`, seller-only inventory) run in the service via Domain rules.
- [ ] A test proves a spoofed id in the body is ignored or rejected.

**401 / 403 test coverage** (for each new or changed protected endpoint)
- [ ] no token → 401, expired token → 401
- [ ] valid token without the scope → 403 (including a `.read`-only token against every state-mutating endpoint)
- [ ] outsider on an owner- or participant-only resource → 403
- [ ] public endpoints: an anonymous 200

**Client**
- [ ] Authorization Code + PKCE, public client, no secret anywhere in source or config.
- [ ] Client token/session storage matches what the threat model documents (no undocumented persistence in `localStorage`/`sessionStorage`).
- [ ] API base URL, authority and client id come from per-environment config.
- [ ] 401 → sign-in, 403 → no-access message, API `{ error }` shown on 400 / 409, an unreachable API does not crash a public page.

**Housekeeping**
- [ ] A model change has a new migration (applied ones untouched) and `dotnet ef migrations has-pending-model-changes` is clean.
- [ ] New endpoints have `.http` requests; `docs/swagger.json` updated if the public API changed.
- [ ] No secrets, shared service keys, fallback dev credentials in base `appsettings.json`, `bin/`, `obj/`, `.vs/` or uploaded files in the diff.

## 4. Record

Add a table to `docs/review-record.md`, one row per finding:

| # | File:line | Issue | Severity | Status |
|---|---|---|---|---|
| 1 | path:line | what is wrong and why it matters | high / medium / low | Fixed / Deferred (reason) |

Put anything that lets one user act as another, skips a scope check, or breaks a layer boundary at the top.

## 5. Hand off

Summarise in three lines (build, tests, findings fixed vs deferred) and suggest the `commit` skill.
