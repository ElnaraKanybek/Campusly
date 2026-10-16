---
name: commit
description: Review the working tree, stage the right files, and create a well-formed git commit for Campusly. Use when the user asks to commit, usually after /execute.
argument-hint: "[optional message hint or scope]"
disable-model-invocation: true
---

# Commit

Hint: $ARGUMENTS

## 1. Inspect

Run these in parallel: `git status --short`, `git diff`, `git diff --staged`, `git branch --show-current`, `git log --oneline -5`.

## 2. Guard

Don't stage, and point out:
- `.vs/`, `bin/`, `obj/`, `*.user`
- uploaded files under `src/CampusMarketplace.Api/App_Data/` (not gitignored yet)
- secrets: connection strings with passwords, `.env`, any client secret or Keycloak admin credential

Check the following:
- A changed model or DbContext needs a matching migration **and** the updated `CampusMarketplaceDbContextModelSnapshot.cs` in the same commit.
- Don't commit a build that fails. If the last build result isn't known, run `dotnet build CampusMarketplace.sln -nologo -v q`.
- If the diff covers unrelated changes, propose splitting it into several commits and ask.

Branch: if you're on `main` and the change is larger than a doc tweak, offer to create `feature/<slug>` first. Go ahead on `main` if the user says so.

## 3. Message

Imperative subject, 72 characters or fewer, prefixed with the area when the change is scoped to one:

```
<Area>: <what changed>

<Why, and any notable decisions. Wrap at 72. Reference the plan if one exists:
Plan: .claude/plans/<slug>.md>
```

Areas: `Listings`, `Inventory`, `Auth`, `Users`, `Categories`, `Filters`, `Search`, `Media`, `Messaging`, `Data`, `Docs`, `Tooling`.

## 4. Commit

Stage the files explicitly by path (not `git add -A`), commit, then show `git log --oneline -3` and `git status --short`. Don't push unless asked.
