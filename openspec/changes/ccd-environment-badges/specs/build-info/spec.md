# Spec Delta

## MODIFIED Requirements

### Requirement: Promoted build is unchanged
A release SHALL be promoted between environments without a rebuild: production (`kruchaang.win`, `www.kruchaang.win`) SHALL serve the same build that was checked on `dev.kruchaang.win`. Staging (`staging.kruchaang.win`) is not part of the release flow and is not deployed by a release.

#### Scenario: Staging after promotion
- **WHEN** a release is promoted from dev to production
- **THEN** nothing is deployed to `staging.kruchaang.win` and it keeps serving the build it had before

#### Scenario: Production after promotion
- **WHEN** the release is deployed to production and anyone opens `kruchaang.win` or `www.kruchaang.win`
- **THEN** the login screen shows the same `build:` and `date:` as were recorded for the build checked on dev
