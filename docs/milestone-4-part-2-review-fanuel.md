# Milestone 4, Part 2: Cross-Team Security Review

## Review target

- **Reviewed team / project:** The Missing Piece
- **Repository:** https://github.com/MariyaBenlazrek/TheMissingPiece
- **Branch reviewed:** `master` (contains all combined Milestone 4 security slices from PR #27 and PR #39)
- **Commit:** `5dadf8b359068b33a6c377084ea39163c54a6090`
- **Review mode:** Read-only local clone outside Campusly; no commits, pushes, or PRs made to the reviewed repository
- **Confirmed by (human gate):** Fanuel Wara (reviewed and confirmed all 4 findings before filing)

## Verification run

- Checked open issues on `MariyaBenlazrek/TheMissingPiece` (`0` open issues) to avoid duplicates.
- Ran `dotnet test FinalProject.slnx --verbosity minimal` from the read-only clone: all unit, integration, and platform E2E test suites passed (`0` failures). Restore/build emitted `NU1903` high-severity NuGet advisories on `EvidenceService.Api` and `InvestigationService.Api` (`Microsoft.OpenApi` 2.3.0 and `SQLitePCLRaw.lib.e_sqlite3` 2.1.10).

## Filed work items

| # | Severity | Area | Title | Issue link |
|---|---|---|---|---|
| 1 | P1 | authorization, tests | Require `progress.write` scope on `POST /api/progress/{investigationId}/accusation` | https://github.com/MariyaBenlazrek/TheMissingPiece/issues/40 |
| 2 | P1 | secrets, authorization, tests | Remove hardcoded `Services:Key` from base `appsettings.json` and test solution endpoint | https://github.com/MariyaBenlazrek/TheMissingPiece/issues/41 |
| 3 | P2 | secrets, agent guidance | Align client token storage with threat model and frontend agent | https://github.com/MariyaBenlazrek/TheMissingPiece/issues/42 |
| 4 | P2 | agent guidance | Remove or disable obsolete Milestone 2 agent files in `.github/agents` | https://github.com/MariyaBenlazrek/TheMissingPiece/issues/43 |

## Findings considered and rejected

| Candidate | Reason rejected |
|---|---|
| `SessionsController.TryExpiry` calling `JwtSecurityTokenHandler.ReadJwtToken` | `Logout` is protected by `[Authorize]`; `TryExpiry` reads the validated `exp` claim first and verifies `jwt.Id == jti` on the fallback path, so unvalidated tokens cannot bypass auth. |
| `GET /api/revocations/{jti}` marked `[AllowAnonymous]` | Explicitly documented as an accepted residual risk in `Docs/Milestone4-ThreatModel.md`; returns only empty `204`/`404` with no account data or bearer token. |
| Structural PNG/JPEG validation instead of full image decode (`ProfilePictureRules.cs`) | Explicitly documented as an accepted Milestone 4 limit in `Docs/Milestone4-ProfilePicture.md` and `Docs/Milestone4-ThreatModel.md`. |
| `NU1903` NuGet advisories on `EvidenceService.Api` and `InvestigationService.Api` | Transitive dependency version lag (EF Core 9.0.2 / `Swashbuckle` 10.0.1 vs. 10.0.14 on the other four services); lower risk than the filed P1/P2 findings, noted for awareness. |

## Updates to our own skills and agents

Based on the confirmed findings, we updated `.github/skills/review-layers/SKILL.md` with two general, repeatable checks:

1. **Write-endpoint scope & read-only-token 403 check** (prompted by #40): Explicitly verify that every state-mutating endpoint (`POST`/`PUT`/`PATCH`/`DELETE`) requires a `.write` or `.admin` scope (never `.read`) and has a read-only-token `403` test in the auth matrix.
2. **Base config secrets & client token storage alignment** (prompted by #41 and #42): Explicitly verify that no shared service keys or fallback dev secrets are committed in base `appsettings.json`, and that client token storage matches what the threat model documents.

No update was needed for #43 (superseded agent files) because Campusly's older agent files (such as `.github/agents/api-layer.agent.md`) already carry a `SUPERSEDED` notice pointing to the current Milestone 3/4 agents.
