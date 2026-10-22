---
name: validate
description: Validate step of R-PIV. Run build and tests, review the diff against Campusly rules, and record every finding as Fixed or Deferred before opening a PR.
---

# Validate

## 1. Run the checks

1. `dotnet build CampusMarketplace.sln -nologo` — 0 errors, no new warnings.
2. `dotnet test CampusMarketplace.sln` — report passed / failed / skipped and the cause of each failure.
3. Never claim success without having run the commands. If something could not run, say so and list it as not run.

## 2. Review the diff

Compare `git diff` against the plan and `.github/copilot-instructions.md`:

- No controller or service uses another area's repository or DbSet (only Search → Listings is allowed).
- Services own validation and return models; controllers map with `ToDto()` and catch the right exceptions.
- Cross-area writes use `IUnitOfWork.InTransaction`.
- A changed model or DbContext has a migration plus the updated model snapshot.
- New or changed service rules have unit tests named `Method_Scenario_Outcome`.
- New endpoints have `.http` requests; `docs/swagger.json` is updated if the public API changed.
- No secrets, `bin/`, `obj/`, `.vs/` or uploaded files in the diff.

## 3. Review record

Save a table to `docs/review-record.md`, one row per finding:

| # | File | Issue | Severity | Status |
|---|---|---|---|---|
| 1 | path | what is wrong | high / medium / low | Fixed / Deferred (reason) |

## 4. Hand off

Summarise in three lines (build, tests, findings fixed vs deferred) and suggest the `commit` skill.
