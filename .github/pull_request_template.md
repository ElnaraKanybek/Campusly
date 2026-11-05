<!--
One pull request per user story. Link the issue(s), fill in every section, and tick a box only when it is true.
A reviewer other than the author signs off the human gate before merge.
-->

## Summary
<!-- What changed and why, in a few lines. -->

Part of #
Closes #

## Changes
-

## Validation
- Build: <!-- `dotnet build CampusMarketplace.sln` result -->
- Tests: <!-- unit and integration counts, skipped = 0 -->
- Manual check: <!-- what you ran and saw, or what you could not run -->

## Code Review agent (Gate 3)
<!-- Paste the severity summary of the fresh, read-only Code Review agent run (details in docs/review-record.md).
     List each finding as fixed or accepted, and say if fixes were made after the review and not re-reviewed. -->

## Human gate checklist
Author:
- [ ] Plan approved before coding (Gate 1) and linked or committed under `docs/plans/`
- [ ] Diff and tests reviewed locally (Gate 2)
- [ ] Code Review agent run, report above (Gate 3)
- [ ] The linked issue's acceptance criteria are each met or explained above

Reviewer (not the author):
- [ ] **Layer boundaries:** dependencies stay Api → Data → Domain; Domain has no I/O or framework references; no area calls another area's repository or DbSet (Search → Listings read is the one exception)
- [ ] **Policies and scopes:** every new or changed endpoint has `[AllowAnonymous]` or `[Authorize(Policy = Scopes.X)]` on purpose; the caller comes only from the token `sub`, never a body, query or header
- [ ] **401/403 tests:** protected endpoints are tested for no token (401) and a missing scope or non-owner (403); a test fails if the check is removed
- [ ] **Zero warnings:** `dotnet build CampusMarketplace.sln` reports 0 warnings and `dotnet test CampusMarketplace.sln` passes with nothing skipped
- [ ] **swagger.json updated** when the public API changed (otherwise: "no API change")
- [ ] **Docs and contracts:** `api-contracts.md` and the `.http` file match the code
- [ ] No secrets, tokens or personal data committed

Reviewer: <!-- @username, and approve the PR on GitHub as well as ticking the boxes -->
