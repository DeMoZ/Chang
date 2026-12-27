# Spec Delta

## Purpose

Defines how the Chang client authenticates players, maintains backend sessions across app restarts, links and unlinks sign-in methods, upgrades guests, and resolves identity conflicts against the KruChaang backend.

## ADDED Requirements

### Requirement: Backend session sign-in and restoration
The game SHALL authenticate players through the KruChaang backend for the active environment (`dev`, `staging`, or `production`) using guest sign-in, username and password registration or login, or a supported external provider. It SHALL persist the rotating refresh token locally per environment and restore the session silently on startup without prompting the player to sign in again while the refresh token remains valid.

#### Scenario: Silent session restore on startup
- **WHEN** a player who previously signed in reopens the game in the same environment with a valid stored refresh token
- **THEN** the game exchanges the refresh token for a fresh access token and a rotated refresh token
- **AND** the game enters the lobby without showing the sign-in screen

#### Scenario: Expired or revoked refresh token
- **WHEN** the game starts with a refresh token that the backend rejects as expired, invalid, or revoked
- **THEN** the game clears the stored refresh token for that environment
- **AND** the game shows the sign-in screen

#### Scenario: Per-environment session isolation
- **WHEN** a tester signs in on `dev` and later launches the game against `staging` or `production` on the same machine
- **THEN** each environment stores and reads its own refresh token independently
- **AND** tokens from one environment are never sent to another environment's backend

#### Scenario: Access token stays in memory and out of logs
- **WHEN** the game holds an active backend session
- **THEN** the access token is kept only in memory and is not written to persistent storage
- **AND** neither the access token, the refresh token, nor any provider credential or password is written to logs

### Requirement: Automatic access token refresh on expiry
When an authenticated backend request receives an unauthorized response (`401`) or the in-memory access token is within 60 seconds of expiring, the game SHALL refresh the session once using the stored refresh token and retry the request. Concurrent requests SHALL share a single in-flight refresh so the rotating refresh token is never replayed.

#### Scenario: Concurrent requests trigger one refresh
- **WHEN** multiple authenticated requests run at the same time while the access token is expired
- **THEN** the game sends only one refresh request with the current refresh token
- **AND** once the new access token and rotated refresh token are stored, all waiting requests retry with the new access token

#### Scenario: Refresh fails during gameplay
- **WHEN** a token refresh fails with an unauthorized response (`401`)
- **THEN** the game clears the stored session for the active environment
- **AND** the game returns the player to the sign-in flow

### Requirement: Sign-out revokes the backend session
When a signed-in player logs out, the game SHALL request backend session revocation, clear the stored refresh token and local cached player data for the active environment, and return to the sign-in screen.

#### Scenario: Online log out
- **WHEN** a signed-in player taps **Log out** while online
- **THEN** the game revokes the session on the backend, clears the stored refresh token and local player data, and returns to the sign-in screen

#### Scenario: Offline log out still signs out locally
- **WHEN** a signed-in player taps **Log out** while offline
- **THEN** the game clears the stored refresh token and local player data and returns to the sign-in screen

### Requirement: Guest upgrade and server-side switch-and-merge
When a signed-in guest links a new username/password or external provider, the game SHALL first flush any unsynced local profile and progress changes to the backend and then submit the link request. If the credential is unowned, the guest SHALL remain on the same player account with the method linked. If the credential already belongs to another player, the backend SHALL merge the guest's data atomically and the game SHALL adopt the returned session and reload the merged player's data.

#### Scenario: Guest links an unowned method
- **WHEN** a signed-in guest links a Google account or registers a new username and password that no other player owns
- **THEN** the game flushes local changes, links the method on the backend, updates the active access token and linked identities, and stays in the game without rebooting
- **AND** the player is no longer shown as a guest

#### Scenario: Guest links a credential belonging to another player
- **WHEN** a signed-in guest links a Google account or logs in with a username and password belonging to an existing player
- **THEN** the game flushes local changes before linking
- **AND** upon receiving the switched-and-merged session from the backend, the game stores the target player's tokens, clears local cached player data, and reloads into the target player with the merged progress

#### Scenario: Guest registers a username that is already taken
- **WHEN** a signed-in guest tries to register a username that already exists in the active environment
- **THEN** the game stays signed in as the guest, does not switch accounts, and displays a localized username-taken error

### Requirement: Non-guest linking, conflict refusal, and unlinking
A signed-in non-guest player SHALL be able to link additional supported sign-in methods to the same player and unlink any linked method as long as at least one non-guest method remains. When a non-guest player attempts to link a credential already owned by another player, the game SHALL NOT merge the two accounts and SHALL instead let the player choose whether to stay on the current account or switch to the other account.

#### Scenario: Non-guest links a second method
- **WHEN** a player signed in with username and password links an unowned Google account (or vice versa)
- **THEN** the new method appears in the player's linked methods list
- **AND** signing in later with either method opens the same player and progress

#### Scenario: Non-guest links a credential owned by another player and chooses Stay
- **WHEN** a signed-in non-guest tries to link a Google account or username/password already owned by another player and chooses **Stay**
- **THEN** the game keeps the current session and linked methods unchanged and merges no data

#### Scenario: Non-guest links a credential owned by another player and chooses Switch account
- **WHEN** a signed-in non-guest tries to link a credential already owned by another player and chooses **Switch account**
- **THEN** the game signs in to the other account without merging the two players' data, clears local cached player data, and reloads into the other account

#### Scenario: Unlinking a method when another remains
- **WHEN** a player with two linked non-guest methods unlinks one of them
- **THEN** the backend removes that link and the updated linked-methods list reflects its removal

#### Scenario: Last sign-in method cannot be unlinked
- **WHEN** a player has only one linked non-guest method
- **THEN** the unlink action is unavailable or rejected with a clear localized message explaining that at least one sign-in method must remain
