# Spec Delta

## ADDED Requirements

### Requirement: CCD releases carry version.json
Every dev `live` release produced by **Chang/Content/Build & Release to dev** and every production `live` release promoted from it SHALL include a `version.json` entry containing `{"version":"<bundleVersion>"}` readable through the CCD client API without authentication.

#### Scenario: Dev live release serves version.json
- **WHEN** **Chang/Content/Build & Release to dev** succeeds for a build target with project version `0.1.3`
- **THEN** requesting `entry_by_path/content/?path=version.json` for that platform's dev `live` release returns `{"version":"0.1.3"}`

#### Scenario: Promoted production release carries the same version.json
- **WHEN** **Chang/Content/Promote dev to production (live)** promotes that dev `live` release to production
- **THEN** requesting `entry_by_path/content/?path=version.json` for that platform's production `live` release returns `{"version":"0.1.3"}` without any separate version upload

## MODIFIED Requirements

### Requirement: Build & Release marks the new dev release
**Chang/Content/Build & Release to dev** SHALL, after a successful Addressables upload, write `version.json` (`{"version":"<bundleVersion>"}`) into the dev bucket of the active build target, create a release that includes both the built content and `version.json`, assign dev `live` to that release, and report its id and number. When the build, upload, or `version.json` publish fails, or no new dev release was created, it SHALL NOT move the badge.

#### Scenario: Successful dev release
- **WHEN** Build & Release to dev finishes the Addressables upload and publishes `version.json` without an error
- **THEN** dev `live` points to the newly created dev release containing both the content and `version.json`, and the console reports that release's id and number with the badge name

#### Scenario: Failed upload
- **WHEN** the Addressables build or upload reports an error
- **THEN** dev `live` stays on the release it pointed to before, and the console reports the error

#### Scenario: Failed version.json publish
- **WHEN** publishing `version.json` or creating the release containing it fails after the Addressables upload
- **THEN** dev `live` stays on the release it pointed to before, and the console reports the error
