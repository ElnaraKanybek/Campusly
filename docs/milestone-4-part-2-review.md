# Milestone 4, Part 2: Review Another Team

## Review identity

- Reviewed repository: https://github.com/ElnaraKanybek/Campusly
- Reviewed branch: `feature/milestone-4-security-part2-Elnara`
- Reviewed commit: `41f44ec15235b3219a2de8796cb7ae376fa1fcd5`
- Reviewer: Elnara Kanybek
- Human confirmation before filing: confirmed by Elnara Kanybek; the finding is approved for filing.

## Confirmed finding

### P1 — Implement an account-scoped profile-picture flow

**Area:** profile picture  
**Status:** Draft work item for the owning team

Milestone 4 requires a user to upload an image on Device A, sign in independently on Device B, and retrieve the same image from shared persistent storage. The reviewed implementation provides media operations only for listing images. It has no account-profile picture field, profile-picture endpoint, or cross-device account retrieval flow.

### Evidence

- `src/CampusMarketplace.Api/Controllers/MediaController.cs`: upload, read, reorder, and delete routes are listing-scoped; no account-profile picture route exists.
- `src/CampusMarketplace.Api/Services/MediaService.cs`: upload authorization calls `EnsureSeller(listingId, ...)`, and the asset is associated with a listing, not a user account.
- `src/CampusMarketplace.Domain/Entities/UserProfile.cs`: no profile-image reference is present.
- `tests/CampusMarketplace.IntegrationTests/Media/MediaEndpointsTests.cs`: tests cover listing-image validation and ownership, but no Device A/Device B account-picture workflow.
- `docs/authentication.md` and `docs/architecture-notes.md`: do not document the required account-picture contract, ownership policy, or device/session behavior.

### User and data impact

A user cannot complete the required secure cross-device profile-picture journey. Listing-image authorization and persistence do not demonstrate that private account data follows the same account across independently authenticated devices.

### Acceptance criteria

- [ ] A signed-in user can upload an allowed profile image through an account-scoped API operation.
- [ ] Unsupported formats, misleading content types, malformed image content, empty files, and oversized files are rejected without changing the saved picture.
- [ ] The image reference and bytes use shared persistent storage; tokens are not stored in profile data, image URLs, logs, or handoff links.
- [ ] Another authenticated user cannot read or replace the picture by changing an identifier.
- [ ] Device B signs in independently and retrieves the image saved on Device A without copying its token or session.
- [ ] Sign-out removes Device A local authenticated access.
- [ ] Unit, integration/API, and focused end-to-end tests cover success and failure cases.

### Work-item disposition

The open and closed Campusly issues were searched for profile-picture and media duplicates. Existing issue #52 (Upload, reorder, and remove listing photos) covers public listing photos, not account-scoped profile pictures, so it is not a duplicate. Existing issue #10 (Create and manage my marketplace profile) covers text profile fields and does not include image storage or the cross-device flow. No duplicate issue was found. A new issue has not been created yet; the owning Campusly team should file this confirmed finding, link it to Milestone 4, and assign ownership themselves. This document contains no patch to the reviewed implementation.

## Findings considered and rejected

- Listing-media upload validation: rejected as a new finding because `MediaRules` validates content type, size, and magic-byte signatures, and `MediaEndpointsTests` exercises invalid and oversized content.
- Listing-media ownership: rejected as a new finding because `MediaService.EnsureSeller` is used and tests cover anonymous, non-owner, missing-listing, and seller paths.
- JWT/scope validation and layering: no additional behavior-based finding was confirmed from the reviewed documentation, implementation, and tests.

## Skills and agents

No skill or agent was changed. The confirmed item is an absent product capability, not a missing repeatable review procedure or an agent layer constraint.

## Validation record

- `git ls-remote` resolved the reviewed branch to commit `41f44ec15235b3219a2de8796cb7ae376fa1fcd5`.
- The targeted MediaEndpointsTests command completed a project build successfully but produced no test summary in this session; the test suite is not claimed as passed.
- The reviewed implementation was not modified.