# Spec Delta

## MODIFIED Requirements

### Requirement: Failed deletion keeps the account usable
If listing or overwriting the cloud data fails (no network, a service error), the game SHALL NOT delete the account. For any failed deletion (whether before or after cloud data is overwritten), the game SHALL display a readable, localized error message directly on the delete confirmation dialog for both named accounts and guests, keep the confirmation dialog open and interactive so the player can retry **Delete** or return **Back**, and SHALL NOT show technical exception text or leak the error onto the guest card.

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
