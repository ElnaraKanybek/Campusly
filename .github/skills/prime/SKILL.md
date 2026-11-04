---
name: prime
description: Load working context for Campusly before starting a task: repo state, structure, conventions, and the references relevant to the area being touched. Use at the start of a session or when switching feature areas.
argument-hint: "[feature area or task, e.g. 'inventory' or 'add listing favourites']"
---

# Prime

Build an accurate picture of the codebase before doing any work. Read and summarise, but don't change files.

Focus: $ARGUMENTS

## 1. Repo state

Run these in parallel:
- `git status --short` and `git branch --show-current`
- `git log --oneline -10`
- List `.github/plans/` (if it exists) to see plans that are in progress

## 2. Core context

- `CLAUDE.md` is already loaded, so don't re-read it.
- Read `.github/references/architecture.md` every time.
- Then load only the references the focus needs:

| Focus touches… | Also read |
|---|---|
| endpoints, DTOs, status codes | `.github/references/api-contracts.md` |
| a new area / entity / endpoint | `.github/references/vertical-slice-walkthrough.md` |
| models, DbContext, migrations, concurrency | `.github/references/data-and-migrations.md` |
| setup, running, config, errors on startup | `.github/references/onboarding.md` |

If no focus was given, read only `architecture.md` and skip to step 4.

## 3. The area's code

For each feature area in the focus, read its slice: controller, service interface + implementation, repositories, DTO file, models, and its `Data/Configurations/<Entity>Configuration.cs`, and any `Domain/Services/<Area>Rules.cs`. Note every other service it injects, and every service that injects it (`grep -rn "I<Area>Service" src/`).

## 4. Report

Reply with a short brief (no more than about 25 lines):

- **State:** branch, uncommitted changes, open plans
- **Area map:** the files involved and what each one does, in one line each
- **Rules in play:** the validation rules, transactions, concurrency and exceptions that apply to this area
- **Cross-area edges:** what it depends on and what depends on it
- **Gaps / risks:** known gaps from `architecture.md` that are relevant here, plus anything odd you noticed

End by suggesting the next step, which is usually `/plan-feature <task>`.
