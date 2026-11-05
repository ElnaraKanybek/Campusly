# Milestone 3: Architecture and Reflection

Team: Semen (SafeGrind), Elnara (ElnaraKanybek), Fanuel (fwara07) · Repository: <https://github.com/ElnaraKanybek/Campusly>

Milestone 1 was one API project and Milestone 2 added the AI-native flow. This milestone splits the code into layers, adds a real identity provider and a first UI. The earlier documents still hold: the M1 design is in `architecture-notes.md` and the M2 reflection is in `reflection.md`.

## 1. Architecture

### Layering

```
CampusMarketplace.Api  ->  CampusMarketplace.Data  ->  CampusMarketplace.Domain
        ^
        | HTTP only
CampusMarketplace.Client (Razor Pages)
```

Dependencies point one way. Each layer has one job:

- **Domain** holds entities, enums, exceptions and the business rules as pure `static` classes (`ListingRules`, `ConversationRules`, ...). It has no package and no project reference, so it cannot touch EF Core, ASP.NET Core, the clock or the database. Time and the caller's id are parameters. This makes every rule a one-line unit test.
- **Data** holds the `DbContext`, one Fluent configuration per entity, the repositories, migrations and `IFileStorage`. It references Domain only. Repositories do data access and nothing else: no rules, no authorization. Inventory, Media and Messaging store a `ListingId` with no foreign key, because listings are soft-deleted.
- **Api** holds thin controllers, DTO records, and application services that orchestrate: load through repositories, call Domain rules, persist. A feature area may reach another area only through its service interface, never its repository.

Why this split: the rules that decide behaviour (who may edit a profile, who may join a conversation, how long a message may be) sit in the one place with no dependencies, so they are cheap to test and cannot be bypassed by a controller. The same boundaries are what the layer agents and the code-review agent check (section 3).

### Security and identity

The API is an OAuth2 resource server. Keycloak issues the tokens and the API validates them (issuer, audience, signature, lifetime). Every action carries `[Authorize(Policy = Scopes.X)]` or an explicit `[AllowAnonymous]`; a reflection test fails the build if an action has neither. The caller's id and email come from the token's `sub` and `email` claims through `ICurrentUser`, never from the request body, so one user cannot act as another. Tests use an in-process token issuer, so no Keycloak and no key is needed to run them.

### Frontend choice: ASP.NET Core Razor Pages

The client is a separate Razor Pages app (`src/CampusMarketplace.Client`) that talks to the API only over HTTP with mirrors of the published DTOs. It has no reference to Api, Data or Domain. We chose Razor Pages over React for three reasons: one toolchain (`dotnet build` compiles every view and `dotnet test` covers the page models, so CI needs no Node), it keeps the team in C# where the review agents and tests already work, and it holds the OAuth tokens server-side in an encrypted cookie instead of in browser JavaScript. Sign-in is Authorization Code with PKCE as a public client, with no client secret. The cost is less client-side interactivity than an SPA; the screens we need are forms and lists, so that was acceptable. Node is also not installed on one of our machines, which removed a setup step.

## 2. How the work was divided

The work was split by **feature area, then by layer**. There are nine areas (Identity, Users, Categories, Listings, Inventory, Filters, Search, Media, Messaging). Each area is a user story with one task per layer (Domain, Data, Api service, Api endpoints, Frontend, Tests) so the layers could be reviewed on their own. GitHub issues are the board: <https://github.com/ElnaraKanybek/Campusly/issues>, with the story and task list also in `docs/work-items.md`.

| Owner | Areas |
|---|---|
| Semen | Identity (OAuth2 and scopes, sign-in), Listings, Inventory; setup: the layered restructure (#67), the identity provider (#68), auth documentation (#73) |
| Elnara | Users, Categories, Messaging; setup: the client project (#69), agents and skills (#72), this document (#74) |
| Fanuel | Filters, Search, Media and the search frontend; setup: the API contracts (#70) and the integration test factory with the token issuer (#71) |

Setup tickets came first because everything depended on them. Of 73 issues, 59 were closed when this was written.

## 3. Where agents helped, and where they needed correction

**Helped.** The review agent found real defects that tests had not:

- **Search (high):** about 600 keywords crashed the whole API process with a stack overflow, on an anonymous endpoint. Reproduced, then fixed by capping terms at 10 so the client gets a 400.
- **Search (medium):** `(page - 1) * pageSize` overflowed `int`, giving a 500 for a huge page number. Fixed with `long`.
- **Media:** a failed write left a partial file behind. Fixed and covered by a unit test.
- **Filters:** the expired-token tests only passed because no bearer handler existed yet, so they did not guard `[AllowAnonymous]`. A test over the routing metadata was added and checked by removing the attribute.
- **Test infrastructure:** the 401 tests would also have passed if the test token issuer were not wired in at all.

Planning first also paid off: the plans recorded decisions such as accepting a documented upload-cap race instead of changing the schema.

**Needed correction.** Agent output was often close but wrong in ways only checking found:

- A conversation rule (a seller cannot message their own listing) was written inline in the service. It was moved into `ConversationRules`, because the spec puts rules in Domain.
- The category slug function silently dropped symbols, so `A&B` became `ab` instead of `a-b`. The spec's edge cases exposed it.
- A change to the client's HTTP wrapper made public pages return 500 when the API was down. The teammate's client integration tests caught it, and the wrapper now reports an unreachable API as a result.
- Merging `main` produced 58 conflicts, because `main` had its own separate restructure and auth work. Taking one side wholesale was not safe: it also staged duplicates (a second migration adding the same columns, a second `ICurrentUser`) and an auto-merged `appsettings.json` with duplicate keys that stopped the API starting. Only running the build and tests exposed these.
- Review findings sometimes described an environment limit rather than a bug: a review run on macOS reported 330 failing integration tests because LocalDB does not exist there. The right response was to rerun on Windows, not to change code.

What changed as a result: the review step now runs build and tests itself and reports real numbers, mutation-checks new guard tests, and the new layer agents state exactly which folders each may edit.

## 4. How effective the human gates were

Each PR carries a checklist: **Gate 1**, the plan is approved before implementation; **Gate 2**, the author reviews the diff locally, runs the tests and checks that no credentials are staged; **Gate 3**, the Code Review agent runs and a different teammate approves.

**What they caught.** Gate 1 stopped work starting without a plan and recorded trade-offs early. Gate 3's agent review found the issues listed above, including one high and several medium findings. It also caught a process error: PR #82 had Gate 3 ticked before any review had happened, which was corrected before merge.

**What slipped through.**
- PRs #79 (API contracts) and #81 (test factory) were merged with no review at all. The agent ran afterwards and found medium problems: missing tests for `UserService.Create` and the participant check, and 401 tests that proved nothing.
- Gate 3's second half (a teammate's approval) was still pending on PR #82 when the rest of its checklist was complete, and it is the one step an author cannot do alone, so the human sign-off is the gate most at risk of being skipped.
- The gates did not catch integration problems between branches (duplicate migrations, merged config). Those appeared only when someone merged and ran the full suite.
- A reviewer on a platform without LocalDB could not run the integration tests, so that gate was only partly checked.

**Assessment.** The gates worked when they were actually run: the best findings came from the agent reading a diff cold and from reproducing a failure instead of trusting a test. They were weakest when skipped for speed or ticked early. The improvements we would keep: make the teammate approval a hard requirement before merge, run the full build and tests on the merged result, not just the branch, and tell reviewers which platform the integration tests need.
