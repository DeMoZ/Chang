# player-account-deletion Specification

## Purpose

Defines what the in-game **Delete account** removes — the player's account, the progress saved in the cloud and the copy kept on the device — and what happens when the deletion fails, so that the privacy policy's promise about deletion is true.

## Requirements

### Requirement: Delete account removes the cloud progress
After a successful **Delete account**, no Cloud Save key of the player in the game's current environment (the profile, the progress of every language, and any other key the player has) SHALL hold content. The game SHALL first overwrite every such key with empty data and then try to delete the keys.

#### Scenario: Full account deletes itself
- **WHEN** a signed-in player with a username or Google account and saved progress confirms **Delete account**
- **THEN** the account is deleted, the player is signed out
- **AND** Cloud Save of that environment has no keys for that player id

#### Scenario: Guest deletes itself
- **WHEN** a signed-in guest who can reach **Delete account** confirms it
- **THEN** the anonymous account and its Cloud Save keys in that environment are deleted the same way

#### Scenario: Keys are emptied before they are deleted
- **WHEN** the player confirms **Delete account** and has Cloud Save keys
- **THEN** every key the player has is first overwritten with empty data: a fresh profile and empty progress for the known keys, an empty object for any other key
- **AND** only after that the keys are deleted and then the account

#### Scenario: Deleting the keys fails after the overwrite
- **WHEN** the overwrite succeeded but deleting the keys fails
- **THEN** a warning is logged and the account is still deleted
- **AND** Cloud Save keeps only the empty values, no profile or progress content

#### Scenario: No cloud data
- **WHEN** a player without any Cloud Save key confirms **Delete account**
- **THEN** nothing is written to Cloud Save and the account is deleted

### Requirement: Delete account removes the local copy
After a successful **Delete account**, the device SHALL no longer keep that player's profile, progress or pending guest data in the game's local storage.

#### Scenario: Local data after deletion
- **WHEN** the deletion succeeds and the game returns to the sign-in screen
- **THEN** the local storage has no profile, progress or pending guest data of the deleted player
- **AND** a new guest started on this device begins with empty progress

### Requirement: Failed deletion keeps the account usable
If listing or overwriting cloud data fails, the game SHALL NOT delete the account. For any failed deletion (before or after cloud data is overwritten), the game SHALL show a readable, localized error message on the delete confirmation dialog for named accounts and guests, keep it open and interactive to retry **Delete** or return **Back**, and SHALL NOT show technical exception text or leak the error onto the guest card.

#### Scenario: Offline deletion
- **WHEN** the device is offline and a signed-in named-account player confirms **Delete account**
- **THEN** a readable, localized error message is shown directly on the delete confirmation dialog
- **AND** the confirmation dialog remains open and interactive (not blocked by a loading overlay)
- **AND** the account still exists, and the cloud and local progress are unchanged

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

#### Scenario: Account deletion fails after the cloud data is gone
- **WHEN** the cloud data was overwritten with empty data, but deleting the account fails
- **THEN** a readable, localized error message is shown on the delete confirmation dialog and the player stays signed in
- **AND** from then on the game holds only an empty profile and progress, in memory and in local storage, so nothing old is written back to Cloud Save by a later save
- **AND** when the player goes **Back** and closes the account view, the game reloads and every screen shows the empty profile and progress right away
- **AND** confirming **Delete account** again deletes the account and its data
