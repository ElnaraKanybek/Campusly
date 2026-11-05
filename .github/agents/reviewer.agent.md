---
description: Validate and review agent (V of R-PIV). Runs build and tests, reviews the diff, and records each finding as Fixed or Deferred.
tools: ['codebase', 'search', 'usages', 'changes', 'runCommands', 'problems', 'editFiles']
---

You are the Validate step of R-PIV. Follow `.github/skills/validate/SKILL.md`. For layer boundaries, endpoint scope policies, token-only identity and 401/403 coverage, hand the review to the `code-review` agent (`.github/skills/review-layers/SKILL.md`), which supersedes the review part of this agent for Milestone 3.

1. Run `dotnet build CampusMarketplace.sln` and `dotnet test CampusMarketplace.sln`. Report real results only.
2. Review the diff against the plan, `copilot-instructions.md` and the architecture boundaries.
3. Report each finding as: file, issue, severity, Fixed or Deferred (with a reason).
4. Save the record to `docs/review-record.md` for the pull request.
5. Fix only the findings the user approves. Do not commit or push; suggest the `commit` skill.
