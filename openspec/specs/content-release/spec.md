# content-release Specification

## Purpose
Defines how the game client of each environment finds its remote content in Unity Cloud Content Delivery, and how the content release tooling keeps that pointer on the right release, so that every environment in the release flow keeps loading its content through a full release.

## Requirements

### Requirement: Each environment loads content by a hand-assigned badge
The game client of every configured environment (dev, staging, production) SHALL load its remote content from the release that carries the badge `live` in that environment's bucket for the platform. No environment SHALL use the CCD-managed `latest` badge.

#### Scenario: Badge per environment
- **WHEN** the client resolves its content location for `dev`, `staging` or `production` on any configured platform
- **THEN** it uses that environment's bucket for the platform and the badge `live`, never `latest`

#### Scenario: Client log names the badge
- **WHEN** a WebGL page on `dev.kruchaang.win` (or WebGL on localhost) starts the game
- **THEN** the log line `AppEnvironment: dev, bucket WebGL <bucket-id>, badge live` is written and the content requests go to `.../release_by_badge/live/...`

### Requirement: Release flow is dev to production
The content release tooling SHALL offer exactly two release operations for the active build target: **Build & Release to dev** and **Promote dev to production (live)**. It SHALL NOT offer promotions into or out of staging while staging is out of the release flow.

#### Scenario: Chang/Content menu
- **WHEN** a developer opens the **Chang/Content** menu in the Editor
- **THEN** it lists **Build & Release to dev** and **Promote dev to production (live)**, and no item that promotes to or from staging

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

### Requirement: CCD releases carry version.json
Every dev `live` release produced by **Chang/Content/Build & Release to dev** and every production `live` release promoted from it SHALL include a `version.json` entry containing `{"version":"<bundleVersion>"}` readable through the CCD client API without authentication.

#### Scenario: Dev live release serves version.json
- **WHEN** **Chang/Content/Build & Release to dev** succeeds for a build target with project version `0.1.3`
- **THEN** requesting `entry_by_path/content/?path=version.json` for that platform's dev `live` release returns `{"version":"0.1.3"}`

#### Scenario: Promoted production release carries the same version.json
- **WHEN** **Chang/Content/Promote dev to production (live)** promotes that dev `live` release to production
- **THEN** requesting `entry_by_path/content/?path=version.json` for that platform's production `live` release returns `{"version":"0.1.3"}` without any separate version upload

### Requirement: Promote marks the promoted release in production
**Chang/Content/Promote dev to production (live)** SHALL promote the release that dev `live` points to into the production bucket of the active build target, and SHALL then assign production `live` to the newly promoted release. The console SHALL report the source and target release ids and numbers and the badge.

#### Scenario: Promote dev to production
- **WHEN** Promote dev to production (live) runs with dev `live` on release #n
- **THEN** a new production release #k is created from #n, production `live` points to #k, and the console line names #n, #k and the badge `live`

### Requirement: Source environment keeps loading after a promote
After a promote, the source environment's badge SHALL still resolve through the CCD client API, so the source environment's client keeps loading its content without a new upload.

#### Scenario: Dev after promote to production
- **WHEN** a dev → production promote has finished
- **THEN** `GET https://<project-id>.client-api.unity3dusercontent.com/client_api/v1/environments/dev/buckets/<dev WebGL bucket>/release_by_badge/live/entry_by_path/content/?path=catalog_<version>.hash` answers 307, and `dev.kruchaang.win` loads the game

### Requirement: A broken badge can be healed by hand
If an environment's `live` badge stops resolving through the client API, it SHALL be possible to heal it without a new upload by assigning `live` again (to the same or another release of that bucket) in Unity Cloud or through the management API, also in promotion-only buckets.

#### Scenario: Heal a broken badge
- **WHEN** an environment's `live` answers 404 through the client API and `live` is assigned again to a release of that bucket that answers 307 by release id
- **THEN** the client API answers 307 for that environment's `live` and its page loads the game
