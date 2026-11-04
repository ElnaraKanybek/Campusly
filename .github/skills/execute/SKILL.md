---
name: execute
description: Implement step of R-PIV. Implement an approved plan from docs/plans/ task by task following Campusly conventions, then validate with a build, tests and manual API checks. Use after the plan-feature skill and user approval.
---

# Execute (Implement)

Plan: the path the user gave you. If none, use the newest file in `docs/plans/` whose status isn't `done`; confirm with the user if there are several.

## 1. Load

- Read the whole plan, every file it says to mirror, and the files you're about to edit.
- Set `Status: in-progress` in the plan.

## 2. Implement

Work through the tasks **in order**. For each task:

1. Make the change. Match the surrounding code: block-scoped namespaces, primary constructors, `sealed` services and repositories, braces on every `if`, `is null`.
2. Hold to `.github/copilot-instructions.md`: services throw, return models and own validation; controllers catch exactly what their service throws and map with `ToDto()`; no other area's repository; `IUnitOfWork.InTransaction` for writes that span areas.
3. Tick the box in the plan (`[x]`).
4. Stop, summarise in two or three lines, and wait for the user before the next meaningful task.

For schema tasks, run `dotnet ef migrations add <Name> --project src/CampusMarketplace.Data --startup-project src/CampusMarketplace.Api` and read the generated `Up`/`Down` before continuing.

If the plan turns out to be wrong, **stop and tell the user** before you deviate, and record what you agreed under "Decisions".

## 3. Validate

1. `dotnet build CampusMarketplace.sln -nologo` — fix every error and new warning.
2. `dotnet test CampusMarketplace.sln` — add or update service tests for any rule you added or changed.
3. Start the API: `dotnet run --project src/CampusMarketplace.Api --launch-profile http`, wait for `GET http://localhost:5000/health` to return `Healthy`.
4. Run each manual check from the plan's Validation section and compare status code and body to what the plan expects.
5. Stop the API.
6. Make sure the `.http` file has the new requests; if routes or DTOs changed, regenerate `docs/swagger.json`.

If LocalDB isn't available, say so and list the checks that didn't run. Never report them as passed.

## 4. Close out

- Set `Status: done` in the plan, or `blocked` with the reason.
- Update `.github/references/*` if you added a cross-area dependency, an endpoint, or a convention.
- Report: files changed, each check → pass/fail with the actual status, and anything left over.
- Suggest the `reviewer` agent.
