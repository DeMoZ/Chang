# Spec Delta

## ADDED Requirements

### Requirement: Delete account removes the backend data
After a successful **Delete account**, the backend of the game's current environment SHALL hold no profile, progress, game save or entitlement of the player. The game SHALL first ask the backend to delete the player's data and only after that delete the account.

#### Scenario: Full account deletes itself
- **WHEN** a signed-in player with a username or Google account and saved progress confirms **Delete account**
- **THEN** the account is deleted, the player is signed out
- **AND** the backend of that environment has no data for that player id

#### Scenario: Guest deletes itself
- **WHEN** a signed-in guest who can reach **Delete account** confirms it
- **THEN** the anonymous account and its backend data in that environment are deleted the same way

#### Scenario: Data is deleted before the account
- **WHEN** the player confirms **Delete account**
- **THEN** the game first calls the backend's delete of the player's data
- **AND** only after it succeeded the account is deleted

#### Scenario: No cloud data
- **WHEN** a player without any backend data confirms **Delete account**
- **THEN** the backend's delete succeeds without changes and the account is deleted

## MODIFIED Requirements

### Requirement: Failed deletion keeps the account usable
If the backend's delete of the player's data fails (no network, a service error), the game SHALL NOT delete the account and SHALL show the existing error message. The player SHALL stay signed in and can try again.

#### Scenario: Offline deletion
- **WHEN** the device is offline and the player confirms **Delete account**
- **THEN** an error is shown, the account still exists, and the backend and local progress are unchanged

#### Scenario: Account deletion fails after the cloud data is gone
- **WHEN** the backend data was deleted, but deleting the account fails
- **THEN** an error is shown and the player stays signed in
- **AND** from then on the game holds only an empty profile and progress, in memory and in local storage, so nothing old is written back to the backend by a later save
- **AND** when the player closes the account view, the game reloads and every screen shows the empty profile and progress right away
- **AND** confirming **Delete account** again deletes the account and its data

## REMOVED Requirements

### Requirement: Delete account removes the cloud progress
**Reason**: Unity Cloud Save is no longer used; the player's data lives in the backend (capability `player-data-sync`).
**Migration**: Replaced by "Delete account removes the backend data". No production users exist; leftover dev and staging Cloud Save data is cleared once in the Unity Dashboard.
