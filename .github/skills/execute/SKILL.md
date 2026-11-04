---
name: execute
description: Implement a plan from .github/plans/ task by task following Campusly conventions, then validate with a build and manual API checks. Use after /plan-feature.
argument-hint: "<path to plan, e.g. .github/plans/listing-favourites.md>"
---

# Execute

Implement the plan, then prove that it works.

Plan: $ARGUMENTS

If no path was given, use the newest file in `.github/plans/` whose status isn't `done`. Confirm which one with the user if there are several.

## 1. Load

- Read the whole plan.
- Read every file the plan says to mirror, plus the files you're about to edit.
- Set `Status: in-progress` in the plan.

## 2. Implement

Work through the tasks **in order**. For each task:
1. Make the change. Match the surrounding code: block-scoped namespaces, primary constructors, `sealed` services and repositories, braces on every `if`, and `is null`.
2. Hold to the rules in `CLAUDE.md`:
   - services throw, return models, and own validation
   - controllers catch exactly what their service throws and map with `ToDto()`
   - no other area's repository
   - `IUnitOfWork.InTransaction` for writes that span areas
3. Tick the box in the plan (`[x]`).

For schema tasks, run `dotnet ef migrations add <Name> --project src/CampusMarketplace.Data --startup-project src/CampusMarketplace.Api` and read the generated `Up`/`Down` before you continue.

If the plan turns out to be wrong (a missing file, a rule that conflicts, a better existing pattern), **stop and tell the user** before you deviate. Record what you agreed under "Decisions" in the plan.

## 3. Validate

1. `dotnet build CampusMarketplace.sln -nologo`. Fix every error and every new warning.
2. Start the API in the background: `dotnet run --project src/CampusMarketplace.Api --launch-profile http`. Wait until `GET http://localhost:5000/health` returns `Healthy`.
3. Run each manual check from the plan's Validation section with `curl` (or `Invoke-RestMethod`), and compare the status code and body to what the plan expects.
4. Stop the API.
5. Make sure the `.http` file contains the new requests. If routes or DTOs changed, regenerate `docs/swagger.json` from `/swagger/v1/swagger.json`.

If LocalDB isn't available, say so plainly and list the checks that didn't run. Don't report them as passed.

## 4. Close out

- Set `Status: done` in the plan, or `blocked` with the reason.
- Update `.github/references/*` if you added a cross-area dependency, an endpoint, or a convention.
- Report: what changed (files), validation results (each check → pass/fail with the actual status), and anything left over.
- Suggest `/commit`.
