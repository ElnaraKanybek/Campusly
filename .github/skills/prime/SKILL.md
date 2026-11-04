---
name: prime
description: Research step of R-PIV. Load working context for Campusly before starting a task: repo state, structure, conventions, and the references relevant to the area being touched. Use at the start of a session, when switching feature areas, or when given a GitHub issue to work on.
---

# Prime (Research)

Build an accurate picture of the codebase before doing any work. Read and summarise, but don't change files.

Focus: the feature area, task, or GitHub issue the user gave you.

## 1. Repo state

Run in parallel: `git status --short`, `git branch --show-current`, `git log --oneline -10`, and list `docs/plans/` to see plans in progress.

## 2. Core context

- `.github/copilot-instructions.md` is already loaded, so don't re-read it.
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

For each feature area in the focus, read its slice: controller, service interface + implementation, repositories, DTO file, entities, its `Data/Configurations/<Entity>Configuration.cs`, and any `Domain/Services/<Area>Rules.cs`. Note every other service it injects, and every service that injects it.

## 4. Report

Reply with a short brief (about 25 lines max):

- **State:** branch, uncommitted changes, open plans
- **Problem, restated:** the task in your own words, with assumptions and open questions
- **Area map:** files involved, one line each
- **Rules in play:** validation rules, transactions, concurrency, exceptions
- **Cross-area edges:** what it depends on and what depends on it
- **Gaps / risks:** relevant known gaps from `architecture.md`, plus anything odd

End by suggesting the `planner` agent. Do not change any file.
