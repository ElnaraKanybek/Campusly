# Review record

Code Review agent findings per pull request (`.github/agents/reviewer.agent.md` → `.github/skills/validate/SKILL.md`). The review runs in a fresh, read-only agent session on the PR branch diff; fixes are applied afterwards by the author with the user's approval.

## PR #82: Filters (#38: #39, #40, #41, #42, #44)

Reviewed 2026-11-04 on `feature/milestone-3/38-filters` at `822d00d`.

- **Build:** 0 warnings, 0 errors.
- **Tests:**
  - Unit tests: 124 passed.
  - Integration tests (SQL Server 2022 in Docker): 25 passed, 6 skipped (#71's token tests wait on #6).
- **Acceptance criteria:**
  - #39, #41 and #44: met.
  - #42: met where it can be checked today. The fallback-policy and invalid-token criteria can only be fully checked after #6.
- **Behaviour vs the old `FilterService`:** unchanged. Error messages are the same byte for byte and come out in the same order.

| # | File | Issue | Severity | Status |
|---|---|---|---|---|
| 1 | `tests/.../Filters/FiltersEndpointsTests.cs` | The expired-token tests pass today only because no bearer handler is registered, so they don't guard `[AllowAnonymous]` yet | medium | Fixed: added `FilterEndpoints_AllRoutes_AreAllowAnonymous`, which checks routing metadata, plus a why-comment. Mutation-checked: removing `[AllowAnonymous]` makes it fail. |
| 2 | PR #82 body | Gate 3 boxes ticked before any review or approval; "closes #42" although two criteria depend on #6 | medium | Fixed: Gate 3 unticked until it really happens; #42 changed to "Part of" with the #6-dependent criteria listed |
| 3 | `tests/.../Services/FilterServiceTests.cs` | No unit test pins the exact error list and order for "negative min + unknown values + inactive category" | low | Fixed: `ValidateCriteria_NegativeMinAndUnknownValues_ReportsEveryErrorInOrder` |
| 4 | `src/CampusMarketplace.Domain/Services/FilterRules.cs` | `Normalize(string)` differs from the plan's `string?`; the campus-casing case is missing from the rules tests | low | Fixed: plan corrected (callers guard with `IsSet`); added `Normalize_CampusUppercase_ReturnsCanonical` |
| 5 | `tests/.../Filters/FiltersEndpointsTests.cs` | `Validate_LowercaseValues_ReturnsNormalisedCriteria` doesn't check the status code before reading the body | low | Fixed |

**After the fixes:**
- Build: 0 warnings.
- Unit tests: 126 passed.
- Integration tests: 26 passed, 6 skipped.
