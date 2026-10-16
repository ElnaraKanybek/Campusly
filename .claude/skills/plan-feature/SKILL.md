---
name: plan-feature
description: Research the codebase and write a step-by-step implementation plan for a Campusly feature or change to .claude/plans/<slug>.md, without writing code. Use before any non-trivial change.
argument-hint: "<feature description>"
---

# Plan Feature

Turn the request into a plan that `/execute` can carry out without re-deciding anything. **Don't edit source files in this step.** The only file you write is the plan.

Feature: $ARGUMENTS

If the request is empty or ambiguous in a way that changes the design (which area owns it, what the new endpoint's contract is, whether the schema changes), ask before planning. Otherwise make a sensible decision and record it under "Decisions".

## 1. Research

- If `/prime` hasn't run this session, do its steps 2–3 for the affected areas.
- Read `.claude/references/vertical-slice-walkthrough.md` and `.claude/references/api-contracts.md`.
- If the schema changes, also read `.claude/references/data-and-migrations.md`.
- Find the closest existing example of each piece you will build and cite it (e.g. "mirror `ListingService.Create`").
- Decide **which area owns** the feature. Cross-area access goes through service interfaces only.

## 2. Write `.claude/plans/<kebab-slug>.md`

Use exactly this structure:

```markdown
# <Feature title>

Status: planned
Created: <YYYY-MM-DD>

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
9. [ ] `.http` requests: happy path, 400, 404, (403/409 if applicable)
10. [ ] Docs: swagger.json / references to update

## Validation
- `dotnet build CampusMarketplace.sln` — 0 errors, no new warnings
- Manual checks (exact requests + expected status codes):
  - …

## Risks / open questions
- …
```

Drop the tasks that don't apply. Keep each task small enough to verify on its own.

## 3. Hand off

Reply with the plan path, a summary of 3–5 bullets, and any open questions. Suggest `/execute .claude/plans/<slug>.md`.
