# build-info Specification

## Purpose
Lets testers and the owner tell which client build a hosted environment serves, so that a release is checked on the build that was actually made, and the build checked on one environment is the build promoted to the next.

## Requirements

### Requirement: Build version and date shown in the game
A player build SHALL show its version and the date and time it was built at the bottom of the login screen, as `build: <version>` and `date: <yyyy-MM-dd HH:mm:ss>`.

#### Scenario: Fresh WebGL build
- **WHEN** a WebGL build is made with **Chang/Build/WebGL Release** and opened on any hosted environment
- **THEN** the login screen shows `build:` with the project version of that build and `date:` with the time that build was made

### Requirement: Deployed page version matches the build
Every WebGL deploy SHALL serve `version.json` with the same version as the game page it was deployed with.

#### Scenario: Version file of a deploy
- **WHEN** someone with access fetches `https://<host>/version.json` of a deployed environment
- **THEN** it returns `{"version":"<version>"}` equal to the `build:` version shown on that environment's login screen

### Requirement: Promoted build is unchanged
A release SHALL be promoted between environments without a rebuild: production (`kruchaang.win`, `www.kruchaang.win`) SHALL serve the same client build that was checked on `dev.kruchaang.win`, together with the CCD content release of that build. Every content promote to production SHALL be paired with a deploy of that client build, even when the version did not change. Staging (`staging.kruchaang.win`) is not part of the release flow and is not deployed by a release.

#### Scenario: Staging after promotion
- **WHEN** a release is promoted from dev to production
- **THEN** nothing is deployed to `staging.kruchaang.win` and it keeps serving the build it had before

#### Scenario: Production after promotion
- **WHEN** the release is deployed to production and anyone opens `kruchaang.win` or `www.kruchaang.win`
- **THEN** the login screen shows the same `build:` and `date:` as were recorded for the build checked on dev

#### Scenario: Content promote paired with the matching client
- **WHEN** the CCD release of a new build is promoted to production
- **THEN** the client build checked on dev with that content is deployed to production in the same step, so production never serves a client that lacks a local bundle the new catalog references
