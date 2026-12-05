# Spec Delta

## MODIFIED Requirements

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
