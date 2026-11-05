---
name: test-layers
description: Write and run tests for a Campusly change at the right layer: Domain rules, application services, repositories, endpoints (including 401/403) and client page models. Use whenever a rule, endpoint, repository or screen is added or changed.
---

# Test layers

Used by the `testing` agent. Tests live under `tests/`; production code is not changed here.

## 1. Pick the layer

| What changed | Test project and folder | How |
|---|---|---|
| Domain rule | `UnitTests/Domain/<Area>RulesTests.cs` | Call the static rule directly; no substitutes. |
| Application service | `UnitTests/Services/<Name>ServiceTests.cs` | NSubstitute for repositories, other areas' service interfaces, `ICurrentUser`. |
| Repository / configuration | `IntegrationTests/Data/` | Real LocalDB via `CampusApiFactory`; call `ResetDatabaseAsync` first. |
| Endpoint | `IntegrationTests/<Area>/` or `Auth/` | `CampusApiFactory` + `TestTokenIssuer` tokens. |
| Client page model / `ApiClient` | `UnitTests/Client/` | Substitute the `I...Api` modules or stub `HttpMessageHandler`. |
| Client sign-in config | `IntegrationTests/Client/` | Client factory with the API stubbed. |

## 2. Write the tests

1. Name each test `Method_Scenario_Outcome`; one behaviour per test.
2. Boundaries: at the limit, one over, empty, whitespace, `null` optional, `Guid.Empty`. Assert the exact user-facing message.
3. Services: happy path, each error status (400 / 404 / 409), the unique-index race (`DbUpdateException` → `ConflictException`), and that nothing is persisted when validation fails.
4. Identity: the acting user comes from the token; a body, route or query value naming someone else is ignored or rejected.
5. Endpoints: happy status (201 / 200 / 204), each mapped error, and the auth matrix below.

## 3. Auth matrix (every protected endpoint)

- [ ] no token → 401
- [ ] expired token → 401 (`TestTokenIssuer.Expired`)
- [ ] wrong issuer / audience → 401 (`WrongIssuer`, `WrongAudience`)
- [ ] valid token without the scope → 403
- [ ] outsider on an owner- or participant-only resource → 403
- [ ] public endpoint: anonymous → 200

## 4. Run

1. `dotnet build CampusMarketplace.sln -nologo`: 0 errors, no new warnings.
2. `dotnet test tests/CampusMarketplace.UnitTests`.
3. `dotnet test tests/CampusMarketplace.IntegrationTests` needs LocalDB. On an ARM64 Windows machine add `-a x64`.
4. Run the unit and integration projects one after the other, not at the same time.
5. Report the real counts; for a failure quote the cause and name the agent that owns the fix. Never weaken a test to make it pass.

## 5. Checklist before hand-off

- [ ] Every rule / service / endpoint / screen you touched has a test at its layer.
- [ ] Tests do not depend on order or on data from another test.
- [ ] No secrets, tokens or connection strings with passwords in tests.
- [ ] Build has zero new warnings and all tests pass (or the failures are reported honestly).
