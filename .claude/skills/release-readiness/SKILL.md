---
name: release-readiness
description: Check whether the current main branch or release candidate is ready for staging or production. Use before approving a production release.
---
# Release readiness

Check each item and report Pass / Fail / Not checked with evidence.

1. CI green on the commit: build in Release, all tests, vulnerable package check, CodeQL and dependency review.
2. Pull requests merged have approvals and linked issues; no direct pushes to `main`.
3. Migrations: new migrations present, backward compatible, applied in staging first, rollback path described.
4. Configuration: no new setting missing in Key Vault or `appsettings.json`; no secrets in the repository (search the diff).
5. Security and privacy: `security-reviewer` verdict for this release; privacy policy still matches what the release exposes.
6. Staging: deployed from the same artifact, `/health` ok, sync ran and `LastSyncAt` moved, one report matches a manual count.
7. Operations: runbooks updated, alerts active, backup restore tested within the last quarter.
8. Rollback: previous artifact available and the steps are written down.
9. Communication: release notes written; business owner informed of changes in numbers or definitions.

Finish with GO or NO-GO and the list of blockers. Do not deploy anything yourself.
