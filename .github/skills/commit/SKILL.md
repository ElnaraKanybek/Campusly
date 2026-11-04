---
name: commit
description: Review the working tree, stage the right files, and create a well-formed git commit for Campusly. Use when the user asks to commit, usually after the execute or validate skill.
---

# Commit

## 1. Inspect

Run in parallel: `git status --short`, `git diff`, `git diff --staged`, `git branch --show-current`, `git log --oneline -5`, `git config user.email`.

## 2. Guard

Don't stage, and point out: `.vs/`, `bin/`, `obj/`, `*.user`; uploaded files under `src/CampusMarketplace.Api/App_Data/`; secrets (client secrets, tokens, connection strings with passwords, `.env`).

Check:

- `user.email` is the **college account**. If not, stop and tell the user.
- A changed model or DbContext needs a matching migration **and** the updated `CampusMarketplaceDbContextModelSnapshot.cs` in the same commit.
- Don't commit a build that fails; if unknown, run `dotnet build CampusMarketplace.sln -nologo -v q`.
- If the diff covers unrelated changes, propose splitting it into several commits and ask.
- Milestone 2 work belongs on `Milestone2`. If on the integration branch, stop and offer `git switch Milestone2`.

## 3. Message

Imperative subject, 72 characters or fewer, prefixed with the area:

```
<Area>: <what changed>

<Why, and any notable decisions. Wrap at 72. Reference the plan if one exists:
Plan: docs/plans/<slug>.md>
```

Areas: `Listings`, `Inventory`, `Auth`, `Users`, `Categories`, `Filters`, `Search`, `Media`, `Messaging`, `Data`, `Docs`, `Tooling`.

## 4. Commit

Stage files explicitly by path (not `git add -A`), commit, then show `git log --oneline -3` and `git status --short`. Don't push unless asked. The first push is `git push -u origin Milestone2`.
