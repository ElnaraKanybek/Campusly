---
name: plan-feature
description: Plan step of R-PIV. Research the codebase and write a step-by-step implementation plan for a Campusly feature or change to docs/plans/<slug>.md, without writing code. Use before any non-trivial change.
---

# Plan Feature

Turn the request into a plan that the implement step can carry out without re-deciding anything. **Don't edit source files in this step.** The only file you write is the plan.

Feature: the request or GitHub issue the user gave you.

If it is ambiguous in a way that changes the design (which area owns it, the endpoint contract, whether the schema changes), ask before planning. Otherwise decide and record it under "Decisions".

## 1. Research

- If `prime` hasn't run this session, do its steps 2–3 for the affected areas.
- Read `.github/references/vertical-slice-walkthrough.md` and `.github/references/api-contracts.md`. If the schema changes, also read `.github/references/data-and-migrations.md`.
- Find the closest existing example of each piece you will build and cite it (e.g. "mirror `ListingService.Create`").
- Decide **which area owns** the feature. Cross-area access goes through service interfaces only.

## 2. Write `docs/plans/<kebab-slug>.md`

```markdown
# <Feature title>

Status: planned
Created: <YYYY-MM-DD>
Issue: <link or number of the GitHub issue>

## Goal
<1–3 sentences: user-visible outcome>

## Decisions
- Owning area: <area> — why
- <contract / schema / rule decisions and their rationale>

## API contract
| Method | Route | Request | Success | Errors |
|---|---|---|---|---|

## Schema changes
<models, DbContext config, migration name, or "None">

## Tasks
Ordered; each task names exact files and the pattern to mirror.
1. [ ] Entity — `Domain/Entities/X.cs` (+ rules in `Domain/Services/XRules.cs`) …
2. [ ] `Data/Configurations/XConfiguration.cs` + DbSet + migration `AddX` …
3. [ ] DTOs — `Api/Contracts/XRequest.cs` …
4. [ ] Repository …
5. [ ] Service — rules: … ; throws: …
6. [ ] DtoMappings …
7. [ ] Controller — catches: …
8. [ ] Program.cs registrations
9. [ ] Unit tests — `tests/CampusMarketplace.UnitTests/Services/XServiceTests.cs` (+ `Domain/XRulesTests.cs`)
10. [ ] `.http` requests: happy path, 400, 404, (403/409 if applicable)
11. [ ] Docs: swagger.json / references to update

## Validation
- `dotnet build CampusMarketplace.sln` — 0 errors, no new warnings
- `dotnet test CampusMarketplace.sln` — all pass
- Manual checks (exact requests + expected status codes):
  - …

## Risks / open questions
- …
```

Drop the tasks that don't apply. Keep each task small enough to verify on its own.

## 3. Hand off

Reply with the plan path, 3–5 summary bullets, and open questions. Stop and wait for the user to review and approve, then suggest the `implementer` agent.
