# Milestone 4, Part 2: Review Another Team

## Review identity

- Reviewing team repository: https://github.com/ElnaraKanybek/Campusly
- Reviewed repository: https://2468641@dev.azure.com/2468641/Home%20Service%20Booking%20Platform/_git/HomeServiceBookingPlatform
- Reviewed team members: Youana, Carlos, Brianna, and Gabriel
- Reviewed branch: `feature/milestone-4-security`
- Reviewed commit: `f373c14` — Verify Booking and Payment authorization boundaries AB#40
- Reviewer: Elnara Kanybek
- Human confirmation: confirmed by Elnara Kanybek; the finding is approved for filing.

## Confirmed finding

### P1 — Implement secure cross-device account profile pictures

**Area:** profile picture  
**Reviewed team:** HomeServiceBookingPlatform

### Description

Milestone 4 requires an account profile picture that follows the user across independently authenticated devices. The reviewed implementation contains user and provider text profiles and listing media, but no account profile-picture field, upload route, retrieval route, shared profile image reference, or cross-device profile-picture workflow.

### Evidence

- `src/User.Domain/Entities/UserProfile.cs`: the profile contains only `Id`, `Name`, and `Email`; no image reference or picture behavior exists.
- `src/Provider.Domain/Entities/ProviderProfile.cs`: the provider profile contains only text profile fields; no image reference exists.
- `src/User.Api/Controllers/UserController.cs`: only text profile list, get, create, and update endpoints are defined; no profile-picture operation exists.
- `src/Provider.Api/Controllers/ProviderController.cs`: only text provider profile operations are defined; no profile-picture operation exists.
- `src/HomeServiceBookingPlatform.Client/Services/ProfileApiClients.cs`: client profile calls send only name, email, skills, and service area.
- `tests/HomeServiceBookingPlatform.Api.Tests/ProfileApiTests.cs`: tests cover text profile CRUD and validation only.
- `tests/HomeServiceBookingPlatform.Api.Tests/ProfileClientTests.cs`: tests cover profile pages, forms, antiforgery, and API calls, but no profile-picture success or failure cases.

### Impact

The required Device A to Device B account-data handoff cannot be demonstrated. The existing listing or text-profile behavior does not prove that a private picture is stored with the account, protected from another user, or retrieved after an independent sign-in.

### Acceptance criteria

- [ ] An authenticated user can upload an allowed profile image through an account-scoped operation.
- [ ] Unsupported formats, misleading content types, malformed images, and files over the documented limit are rejected without changing the saved picture.
- [ ] The picture reference and bytes use shared persistent storage; tokens are not stored in profile data, image URLs, logs, or handoff links.
- [ ] Another authenticated user cannot read or replace the picture by changing an identifier.
- [ ] Device B signs in independently as the same user and retrieves the picture saved by Device A without copying Device A token or session.
- [ ] Sign-out removes Device A local authenticated access.
- [ ] Automated unit, integration/API, and focused end-to-end tests cover success and documented failure cases.

### Work-item disposition

GitHub Issue #137 was created in the reviewing team repository: https://github.com/ElnaraKanybek/Campusly/issues/137. The issue is linked to Milestone 4 and records the reviewed repository, team members, evidence, severity P1, profile-picture area, and acceptance criteria. No files were changed in the reviewed HomeServiceBookingPlatform repository.

## Findings considered and rejected

- Authentication: rejected as a new finding. `src/HomeServiceBookingPlatform.ApiSecurity/WorkspaceApiSecurity.cs` enables issuer, audience, signature, lifetime, expiration, and signed-token validation, and the security branch adds negative JWT tests.
- Booking authorization: rejected as a new finding. `src/Booking.Api/Controllers/BookingsController.cs` resolves the customer identity from claims and queries by the resolved identity rather than a client-supplied customer ID.
- Payment authorization: rejected as a new finding. `src/Payment.Api/Controllers/PaymentsController.cs` applies the dedicated `WorkspacePolicies.PaymentsManage` policy.
- Configuration transport controls: rejected as a new finding. `WorkspaceApiSecurity.cs` and the client startup validate authority and protected service URL rules.
- Layering: rejected as a new finding. The reviewed code keeps profile entities free of ASP.NET Core and EF Core references, and the client uses API clients over HTTP.

## Skills and agents

No skill or agent change is included in this review record. The confirmed issue is a missing implementation capability. A repeatable profile-picture acceptance check should be added to the reviewing team guidance if its existing review/test guidance does not already require the Device A/Device B, ownership, malformed-content, size, and sign-out checks.

## Validation record

- The reviewed branch and commit were recorded before code inspection.
- Startup, architecture, security, and Milestone 3 evidence were read before implementation files and tests.
- The review was read-only against HomeServiceBookingPlatform; no files were changed in that repository.
- Relevant implementation and test paths are listed above.
- The Campusly branch contains this evidence document; this document does not contain a patch to the reviewed repository.