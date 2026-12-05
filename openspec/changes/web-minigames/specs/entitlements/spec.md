# Spec Delta

## Purpose

Defines the one place that decides what a player owns across Chang, games, stores and platforms: the backend's entitlement ledger.

## ADDED Requirements

### Requirement: Entitlement ledger
The backend SHALL record every grant of a product to a player and environment with the product id, the source (`dev` now; `google`, `apple`, `web`, `stars` in later changes), the source's transaction id, the grant time and a status (`active`, `revoked`). A product SHALL be owned while at least one active record exists.

#### Scenario: Owned on every platform
- **WHEN** a player owns `mytharmy.full` and opens Myth Army on WebGL, in Telegram, on Android or standalone
- **THEN** every one of them reads `mytharmy.full` as owned

### Requirement: Reading entitlements
`GET /v1/me/entitlements` SHALL return the player's owned product ids. Clients SHALL NOT be able to grant or revoke a product through any player endpoint other than the dev grant.

#### Scenario: Client write attempt
- **WHEN** a client sends a request that tries to add an entitlement outside the dev grant
- **THEN** the backend refuses it and the ledger is unchanged

### Requirement: Dev grant only on dev
The dev deployment SHALL offer `POST /v1/me/entitlements/dev-grant` and a matching revoke for products listed in the catalog. The production deployment SHALL NOT have these endpoints.

#### Scenario: Grant on dev
- **WHEN** a signed-in tester calls the dev grant for `mytharmy.full` on `dev-api.kruchaang.win`
- **THEN** the ledger records it with source `dev` and the entitlement read lists it

#### Scenario: Grant on production
- **WHEN** the dev grant path is called on `api.kruchaang.win`
- **THEN** the backend answers 404

### Requirement: Guests cannot own products
A grant SHALL be refused for a player whose token's sign-in provider is anonymous, with an error telling the client that sign-in is needed.

#### Scenario: Guest grant
- **WHEN** a guest calls the dev grant
- **THEN** the backend refuses it with the sign-in-needed error
