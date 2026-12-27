# Spec Delta

## ADDED Requirements

### Requirement: Delete account removes backend player data
After a successful **Delete account**, the game SHALL have completed `DELETE /v1/me` on the KruChaang backend for the active environment, removing the player record, all linked sign-in methods, all active sessions, profile data, learning progress, game saves, and entitlements atomically without affecting other environments.

#### Scenario: Full account deletes itself
- **WHEN** a signed-in player with a username/password or Google account (or multiple linked methods) and saved progress confirms **Delete account**
- **THEN** the game calls `DELETE /v1/me`, the backend deletes the player and all linked methods, sessions, and data in that environment atomically, and the player is signed out
- **AND** subsequent requests with the deleted session token are rejected with `401`

#### Scenario: Guest deletes itself
- **WHEN** a signed-in guest who can reach **Delete account** confirms it
- **THEN** the guest player, its session, and its saved data in that environment are deleted through `DELETE /v1/me` the same way

#### Scenario: Environment isolation on delete
- **WHEN** a tester deletes their account on `staging`
- **THEN** only the `staging` player and links are deleted; any account with the same Google identity on `production` remains intact

#### Scenario: No saved progress yet
- **WHEN** a newly signed-in player without saved profile or progress confirms **Delete account**
- **THEN** `DELETE /v1/me` succeeds and removes the player, identity links, and sessions

### Requirement: Failed backend deletion keeps account and data intact
If `DELETE /v1/me` fails (offline, network error, or server error), the game SHALL NOT clear the player's local data or session. The game SHALL show a readable, localized error message on the delete confirmation dialog for named accounts and guests, keep it open and interactive to retry **Delete** or return **Back**, and SHALL NOT show technical exception text or leak the error onto the guest card or account card.

#### Scenario: Offline deletion
- **WHEN** the device is offline and a signed-in named-account player confirms **Delete account**
- **THEN** a readable, localized error message is shown directly on the delete confirmation dialog
- **AND** the confirmation dialog remains open and interactive (not blocked by a loading overlay)
- **AND** the account still exists, and the backend and local progress are unchanged

#### Scenario: Offline deletion for a guest
- **WHEN** the device is offline and a signed-in guest confirms **Delete account**
- **THEN** a readable, localized error message is shown directly on the delete confirmation dialog
- **AND** the guest account and its progress remain intact
- **AND** returning **Back** to the account card does not display the delete error on the guest card

#### Scenario: Retry after failed deletion
- **WHEN** deletion fails with an error shown on the delete confirmation dialog and the player taps **Delete** again
- **THEN** the previous error message is cleared while the retry runs
- **AND** if the retry succeeds, the account is deleted as usual; if it fails again, the error message is shown again on the confirmation dialog

#### Scenario: Returning Back clears the deletion error
- **WHEN** deletion fails with an error shown on the delete confirmation dialog and the player taps **Back**
- **THEN** the confirmation dialog closes and the error message is cleared
- **AND** opening **Delete account** again shows a clean confirmation dialog with no leftover error text

#### Scenario: Fallback text before sheet translation is downloaded
- **WHEN** deletion fails and the current localization sheet does not yet contain the delete-error key
- **THEN** the confirmation dialog shows the readable English fallback message instead of a raw key or generic placeholder text

## MODIFIED Requirements

### Requirement: Delete account removes the local copy
After a successful **Delete account**, the device SHALL no longer keep that player's profile, progress, or stored refresh token for the active environment in local storage.

#### Scenario: Local data after deletion
- **WHEN** the deletion succeeds and the game returns to the sign-in screen
- **THEN** local storage has no profile, progress, or refresh token of the deleted player
- **AND** a new guest started on this device begins with empty progress

## REMOVED Requirements

### Requirement: Delete account removes the cloud progress
**Reason**: Unity Cloud Save is replaced by the KruChaang backend (`DELETE /v1/me`), which removes all player tables atomically in one transaction instead of overwriting and deleting Cloud Save keys before deleting a Unity Authentication account.
**Migration**: Replaced by `Delete account removes backend player data`.

### Requirement: Failed deletion keeps the account usable
**Reason**: The previous requirement included a Unity Cloud Save half-deleted recovery scenario (`Account deletion fails after the cloud data is gone`) that cannot occur with an atomic `DELETE /v1/me` backend transaction.
**Migration**: Replaced by `Failed backend deletion keeps account and data intact`.
