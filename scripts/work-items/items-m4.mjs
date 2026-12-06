// Milestone 4 (Security) work items. Same shape as items.mjs; select with `--m4`:
//   node scripts/work-items/cli.mjs render --m4   -> docs/work-items-m4.md
//   node scripts/work-items/cli.mjs create --m4
// Status stays 'open' until the task's owner has run its checks and the reviewer has approved the PR.
// Effort is in story points (1 ~ half a day); the plan, decisions D1-D5 and balance are in docs/milestone-4-work-items.md.

export const repo = 'ElnaraKanybek/Campusly';
export const projectTitle = 'Campusly – Milestone work items';

export const owners = {
  security: 'SafeGrind',
  'profile-picture': 'fwara07',
  governance: 'fwara07',
  client: null
};

const t = (layer, title, description, done, owner, evidence = [], status = 'open') => ({ layer, title, description, done, owner, status, evidence });

export const stories = [
  {
    area: 'security',
    title: 'Validate every token strictly and apply least-privilege authorization',
    story: 'As a student, I want the API to accept only genuine, current tokens issued for it and to give each operation only the scope it needs, so that nobody can act as me or exceed their permissions.',
    context: 'Builds on the Milestone 3 resource-server setup (`docs/authentication.md`). Milestone 4 pins the algorithm, shortens clock skew and proves the controls with tests, including mutation checks. Decision D5.',
    acceptance: [
      'Missing, expired, malformed, wrong-issuer, wrong-audience, badly signed, unsigned and wrong-algorithm tokens return 401; a valid token is accepted.',
      'Only RS256 is accepted and clock skew is 30 seconds.',
      'A signed-in user without the required scope gets 403 on every protected operation; the scope each operation needs is documented.',
      'The acting user is only the token `sub`; changing an id in the route, query, header or body never reaches another user\'s data.',
      'Removing each control (issuer, audience, lifetime, signature, algorithm pin) makes at least one test fail.'
    ],
    tasks: [
      t('Api', 'Pin RS256 and tighten clock skew (5 points, reviewer: Elnara)',
        'Set `ValidAlgorithms = [RS256]` and `ClockSkew = 30 s` in `AuthenticationSetup.cs`; update the known-gaps and endpoint-to-scope tables in `docs/authentication.md` (47 operations).',
        ['A validly signed RS512 token returns 401', '`AuthenticationSetupTests` pass', '`AuthorizationReflectionTests` still pass'], 'SafeGrind',
        ['src/CampusMarketplace.Api/Authorization/AuthenticationSetup.cs', 'docs/authentication.md']),
      t('Tests', 'Authentication, contract and configuration tests (3 points, reviewer: Fanuel)',
        '`AuthenticationSetupTests`, `UsersContractTests` (live OpenAPI equals `docs/swagger.json`, error envelope), `UsersApiContractTests` (client with failing or invalid dependency), `ConfigurationHygieneTests`; record a mutation check for at least four controls in `docs/milestone-4-security.md`.',
        ['Each mutation fails at least one test', 'No Keycloak or real storage is needed to run them'], 'SafeGrind',
        ['tests/CampusMarketplace.UnitTests/Authorization/AuthenticationSetupTests.cs', 'tests/CampusMarketplace.IntegrationTests/Contracts/UsersContractTests.cs', 'tests/CampusMarketplace.UnitTests/Client/UsersApiContractTests.cs', 'tests/CampusMarketplace.UnitTests/Security/ConfigurationHygieneTests.cs']),
      t('Docs', 'Threat model: authentication, authorization, session lifecycle, secrets (3 points, reviewer: Elnara)',
        'Own sections 3.1, 3.2, 3.5 and 3.6 of `docs/threat-model.md`. Confirm the approved secret store (the document says "environment variables or the team\'s secret store") and where each environment\'s values live.',
        ['Every mitigation points at a test or a manual step', 'Every accepted risk is named'], 'SafeGrind',
        ['docs/threat-model.md'])
    ]
  },
  {
    area: 'profile-picture',
    title: 'Keep my profile picture with my account across devices',
    story: 'As a student, I want to upload a profile picture once and see it when I sign in on another device, without anyone else being able to read or replace it.',
    context: 'The picture follows the account (token `sub`), never a copied session or token. Routes are `/api/users/me/picture` (decision D1), validated and stored privately (D2-D4). Flow and evidence: `docs/milestone-4-security.md`.',
    acceptance: [
      '`PUT /api/users/me/picture` (users.write) accepts JPEG, PNG or WebP up to 2 MiB; unsupported formats, misleading content types, malformed or oversized files return 400 and leave the saved picture unchanged.',
      '`GET /api/users/me/picture` (users.read) returns the image with `Cache-Control: private, no-store`; `DELETE` returns 204.',
      'Device B signing in independently as the same user receives the picture Device A uploaded; another user\'s credentials cannot read or replace it.',
      'A storage failure returns 503 with a fixed message and leaves the profile consistent; no path, account or credential is exposed.',
      'No access token appears in profile data, image URLs, logs or handoff links.'
    ],
    tasks: [
      t('Domain', 'Profile-picture rules and exception (2 points, reviewer: Fanuel)',
        '`ProfilePictureRules.Validate` (size, signature, structure) with no I/O, `ProfilePictureContent`, `DependencyUnavailableException`.',
        ['`ProfilePictureRulesTests` pass, including exactly-at-limit and one byte over'], 'ElnaraKanybek',
        ['src/CampusMarketplace.Domain/Services/ProfilePictureRules.cs']),
      t('Data', 'Profile-picture columns, migration and storage interface (3 points, reviewer: Fanuel)',
        '`UserProfile.ProfilePictureFileName` / `ProfilePictureContentType`; migration `AddProfilePicture`; rename `IFileStorage` owner parameter to `ownerId`.',
        ['Migration adds only two nullable columns and applies to a clean database', '`LocalFileStorageTests` pass'], 'ElnaraKanybek',
        ['src/CampusMarketplace.Data/Migrations/20261119193739_AddProfilePicture.cs', 'src/CampusMarketplace.Data/Storage/IFileStorage.cs']),
      t('Api', 'Picture service and endpoints (8 points, reviewer: Semen)',
        '`UserService` set/open/remove (validate, save new, update row, delete old; clean up on failure; generic message on storage errors), the three `UsersController` routes, `hasProfilePicture` on `UserItemDto`, keyed storage and `ProfilePicture:*` settings, `.http` requests, regenerated `docs/swagger.json`.',
        ['`UserProfilePictureServiceTests` and `ProfilePictureEndpointsTests` pass', '401, 403, 404, 400 and 503 are each shown in the `.http` file'], 'fwara07',
        ['src/CampusMarketplace.Api/Services/UserService.cs', 'src/CampusMarketplace.Api/Controllers/UsersController.cs']),
      t('Client', 'Client upload call and tolerant response handling (included in the 8 points above)',
        '`IUsersApi.UploadPicture`, `ApiClient.PutFileResult`; an unparseable 2xx body is reported as unavailable instead of throwing.',
        ['`UsersApiContractTests` pass'], 'fwara07',
        ['src/CampusMarketplace.Client/Api/UsersApi.cs', 'src/CampusMarketplace.Client/Services/ApiClient.cs']),
      t('Tests', 'Picture and cross-device tests (5 points, reviewer: Semen)',
        '`ProfilePictureEndpointsTests` (success, each rejection leaves the picture unchanged, scope and other-user cases, id tampering, outage) and `CrossDeviceProfilePictureTests` (independent sign-ins, sign-out, expiry, other account, outage), with the `StorageFaults` test double.',
        ['Every test asserts a status code and returned or persisted state', 'Tests are deterministic'], 'ElnaraKanybek',
        ['tests/CampusMarketplace.IntegrationTests/Users/ProfilePictureEndpointsTests.cs', 'tests/CampusMarketplace.IntegrationTests/Users/CrossDeviceProfilePictureTests.cs']),
      t('Docs', 'Threat model: profile data and image upload/storage (2 points, reviewer: Semen)',
        'Own sections 3.3 and 3.4 of `docs/threat-model.md`, including the accepted risks for EXIF, decoding and local-disk storage.',
        ['Each threat names its control and evidence'], 'ElnaraKanybek',
        ['docs/threat-model.md'])
    ]
  },
  {
    area: 'governance',
    title: 'Record decisions, evidence and manual verification for Milestone 4',
    story: 'As a reviewer, I want the agreed contracts, the test results and the manual verification steps in one place, so that I can confirm the security work passed review and verification.',
    context: 'Submission evidence: board, threat model, cross-device flow, test results and manual notes in the milestone PR, targeting `feature/milestone-3-layered-service-development`.',
    acceptance: [
      'Decisions D1-D5 are recorded before parallel work and linked from the PR.',
      'Manual steps M1-M5 in `docs/milestone-4-security.md` have recorded results from a run with Keycloak.',
      'The PR description lists summary, security validation results and review notes, and every task links its commits and PR.',
      'Every implementation PR has an approving review from someone other than its author.'
    ],
    tasks: [
      t('Docs', 'Record decisions D1-D5 (1 point, reviewer: Elnara)',
        'Route and scope, limits and types, error contract, storage interface, token rules, in `docs/milestone-4-work-items.md` and the PR description.',
        ['Decisions are merged before the dependent items start'], 'fwara07',
        ['docs/milestone-4-work-items.md']),
      t('Docs', 'Evidence, manual verification and milestone PR (3 points, reviewer: Elnara)',
        'Run manual steps M1-M5 with Keycloak and record results, screenshot the board, open the PR into `feature/milestone-3-layered-service-development`, submit the link on Lea.',
        ['Evidence list matches the submission checklist', 'Review approvals are visible on every PR'], 'fwara07',
        ['docs/milestone-4-security.md'])
    ]
  }
];
