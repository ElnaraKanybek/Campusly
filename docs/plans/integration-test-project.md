# Integration test project with a test token issuer

Status: implemented
Created: 2026-11-04
Issue: #71

## Goal
`tests/CampusMarketplace.IntegrationTests` boots the real API against an isolated database that is reset between tests, and mints RS256 tokens in-process so auth tests (#9) never call Keycloak.

## Decisions
- **#6 isn't merged yet** (the API has no `AddJwtBearer` or `UseAuthentication()`). The factory still installs the test issuer with `PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, ...)`. That does nothing until #6 registers the scheme, then applies automatically. The six token-behaviour sample tests are written now with `[Fact(Skip = "Enable when #6 merges")]`. Un-skipping them is part of #6/#9's PR.
- **Test issuer** settings:
  - Signs with an RSA-2048 key generated once per test run.
  - Issuer is `https://test-issuer.campusly.invalid/realms/campusly` (the `.invalid` TLD can never resolve). Audience is `campusly-api`, the same as production.
  - The factory sets `Authentication:Authority` to the test issuer and clears `MetadataAddress` / `Authority` on the bearer options, so no discovery call is ever made.
  - `TokenValidationParameters` are set explicitly: `ValidIssuer`, `ValidAudience`, `IssuerSigningKey`, `ClockSkew = 0`.
- **Token helpers** (`TestTokenIssuer`):
  - `Valid(sub, params scopes)`, `Expired(sub, scopes)`, `WrongIssuer(...)`, `WrongAudience(...)`, `BadlySigned(...)` (signed with a second key), `NoSubject(scopes)`, `MissingScope(sub)` (valid but no `scope` claim)
  - `factory.CreateClient(token)` and `factory.CreateAnonymousClient()`
  - The `scope` claim is space-separated, like Keycloak's.
- **Helper self-tests:** `TestTokenIssuerTests` validates each helper against the factory's own `TokenValidationParameters` with `JsonWebTokenHandler`. The valid token passes, and each defective token fails for its intended reason. These run now and need no database, so the helpers are proven before #6 lands.
- **Isolated DB + reset:**
  - Database `CampusMarketplace_IntegrationTests`, dropped and migrated once per factory (as today).
  - **Respawn** wipes every table between tests except `__EFMigrationsHistory` and the seeded tables (`Categories`, `FilterOptions`, `PriceRanges`). In seeded tables, rows that aren't seed data are deleted, using the seed keys read from the EF model.
  - Tests that change a seeded row must put it back; this is documented in the factory.
  - Each test class implements `IAsyncLifetime` and calls `factory.ResetDatabaseAsync()` in `InitializeAsync`.
- **Connection string:**
  - Default is LocalDB (unchanged).
  - The `CAMPUSLY_TEST_SQL` env var overrides the server part, so macOS and Linux can run against SQL Server in Docker.
  - No secret is committed: the Docker `sa` password lives only in the env var.
- **Rename** `CampusMarketplaceApiFactory` → `Infrastructure/CampusApiFactory.cs`, per the ticket's file list.
- **`TestCallerStartupFilter` from #70 stays for now.** `ApiTests`' sold-listing flow needs a caller, and real tokens can't authenticate until #6. It moves to `Infrastructure/` and gets a comment saying #6's PR deletes it and switches `ApiTests` to `CreateClient(token)`.

## Schema changes
None.

## Tasks
1. [ ] Add the `Respawn` package to the IntegrationTests csproj. `Microsoft.IdentityModel.JsonWebTokens` already comes in transitively via the Api's JwtBearer reference; reference it directly if the build says so.
2. [ ] `Infrastructure/TestTokenIssuer.cs`: key generation, `TokenValidationParameters`, the helpers above.
3. [ ] `Infrastructure/CampusApiFactory.cs`:
   - Environment and settings (connection string, media root, Authority, Audience).
   - `PostConfigure<JwtBearerOptions>`.
   - `CreateClient(token)` / `CreateAnonymousClient()`.
   - `ResetDatabaseAsync()` (Respawn + seed-row cleanup).
   - Drop the DB on start.
4. [ ] Move `TestCallerStartupFilter.cs` to `Infrastructure/` and update its comment. Update `ApiTests` to use the new factory and reset.
5. [ ] `Infrastructure/TestTokenIssuerTests.cs`: 7 self-tests (valid passes; expired, wrong issuer, wrong audience and badly signed fail; no `sub` and missing scope still validate, because the API rejects a missing `sub` in `OnTokenValidated` and a missing scope in the policy).
6. [ ] `Auth/TokenValidationTests.cs`:
   - Runs now: public `GET /api/categories` with no token → 200.
   - Skipped until #6: no token → 401 + `WWW-Authenticate: Bearer`; expired → 401; wrong issuer → 401; wrong audience → 401; missing scope → 403; `listings.write` → 2xx on `POST /api/listings`.
7. [ ] Update the testing section of `.github/references/onboarding.md`: the `CAMPUSLY_TEST_SQL` + Docker one-liner for macOS.

## Validation
- `dotnet build`: 0 warnings.
- `dotnet test tests/CampusMarketplace.UnitTests` + `TestTokenIssuerTests`: pass with no database.
- With SQL Server in Docker and `CAMPUSLY_TEST_SQL` set: all integration tests pass (6 skipped until #6).
- `grep -rn "localhost:8080\|keycloak" tests/` → nothing (no real provider).

## Risks / open questions
- If #6 names its scheme something other than `JwtBearerDefaults.AuthenticationScheme`, the `PostConfigure` does nothing and the un-skipped tests fail. Tell Semen to use the default scheme name.
- Integration tests on macOS need Docker Desktop running.
