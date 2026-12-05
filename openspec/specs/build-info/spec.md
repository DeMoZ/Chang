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
A release SHALL be promoted between environments without a rebuild: `staging.kruchaang.win` SHALL serve the same build that was checked on `dev.kruchaang.win`, and production (`kruchaang.win`, `www.kruchaang.win`) the same build that was checked on staging.

#### Scenario: Staging after promotion
- **WHEN** the release is deployed to staging and a tester opens `staging.kruchaang.win`
- **THEN** the login screen shows the same `build:` and `date:` as were recorded for the build checked on dev

#### Scenario: Production after promotion
- **WHEN** the release is deployed to production and anyone opens `kruchaang.win` or `www.kruchaang.win`
- **THEN** the login screen shows the same `build:` and `date:` as were checked on staging
