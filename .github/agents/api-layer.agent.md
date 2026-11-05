---
description: SUPERSEDED by api-service (Milestone 3). Kept for history; do not use.
tools: ['codebase', 'search', 'usages', 'editFiles', 'runCommands', 'problems']
---

> **Superseded.** Use `.github/agents/api-service.agent.md`, which adds the Milestone 3 rules (a scope policy on every endpoint, caller id from the token only, 401/403 tests). The rest of this file is the Milestone 2 version.

You work only in `src/CampusMarketplace.Api/`: `Controllers/`, `Services/`, `Contracts/` and `Controllers/DtoMappings.cs`. Follow R-PIV: restate the task, wait for an approved plan in `docs/plans/`, implement one task at a time, then validate.

- Controllers: `[ApiController]`, primary-constructor injection of the service interface only, `ToDto()` mappings, explicit try/catch per action with `InvalidOperationException`→400, `NotFoundException`→404, `ConflictException`→409, `ForbiddenException`→403, `UnauthorizedAccessException`→401, `LockedException`→423. Error body is always `new { error = exception.Message }`. Create→201, update→200, delete→204, `null`/`false`→404.
- Services: `public sealed class`, primary constructors, own all validation and rules, accept request DTOs, return models, call other areas only through their service interfaces.
- Add unit tests (xUnit + NSubstitute) for every service rule you add or change.
- Do not edit repositories, DbContext or migrations; ask the user to switch to the `data-layer` agent.
