# Spec Delta

## Purpose

Defines how the backend knows which player calls it: Unity Authentication stays the identity provider for Chang and every game, and the backend trusts only tokens it verified itself.

## ADDED Requirements

### Requirement: Unity token verification
Every player endpoint SHALL require a bearer Unity Authentication access token and SHALL verify its signature against Unity's published keys, its issuer, its audience containing the configured Unity project, its expiry and not-before time. A request failing any check SHALL get 401 with no player data.

#### Scenario: Valid token
- **WHEN** Chang calls `GET /v1/me` with the token of a signed-in player
- **THEN** the backend answers with that player's id, environment and sign-in provider

#### Scenario: Expired or foreign token
- **WHEN** a request carries an expired token, a token of another Unity project, or a token with a broken signature
- **THEN** the backend answers 401

### Requirement: Player and environment keys
The backend SHALL key all player data by the Unity player id and the Unity environment named in the token. The dev deployment SHALL accept only `dev` tokens; the production deployment SHALL accept `staging` and `production` tokens and keep their data apart.

#### Scenario: Staging data apart
- **WHEN** the same player plays on `staging.kruchaang.win` and on `kruchaang.win`
- **THEN** the progress saved on staging is not shown on production and the other way round

#### Scenario: Dev token on production
- **WHEN** a `dev` token is sent to `api.kruchaang.win`
- **THEN** the backend answers 401

### Requirement: Key cache
The backend SHALL cache Unity's public keys, refresh them at most every few hours, and fetch them again once when a token names an unknown key id.

#### Scenario: Key rotation
- **WHEN** Unity starts signing with a new key
- **THEN** the first token with the new key id makes the backend refetch the keys, and the token is accepted
