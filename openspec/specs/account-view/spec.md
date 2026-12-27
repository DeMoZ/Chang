# account-view Specification

## Purpose
Defines the signed-in player's account view (Profile → Log out): what the Account card's buttons do, and in particular that the close button (X) closes the view and returns the player to the game on every platform.

## Requirements

### Requirement: The close button closes the account view
When the Account card is shown, a tap or click on its close button (X, top right of the card) SHALL hide the account view and return the player to the screen it was opened from, signed in as before. This SHALL work the same on WebGL (desktop and phone browsers), Android and in the Editor.

#### Scenario: Close on desktop WebGL
- **WHEN** a signed-in player on the WebGL build in a desktop browser opens Profile → Log out and clicks the X of the Account card
- **THEN** the account view is hidden and the Profile screen is shown
- **AND** the player is still signed in with the same profile and progress

#### Scenario: Close on a phone browser
- **WHEN** a signed-in player on the WebGL build in a phone browser opens Profile → Log out and taps the X of the Account card
- **THEN** the account view is hidden and the Profile screen is shown

#### Scenario: Close in the Editor
- **WHEN** a signed-in player in Play mode in the Editor opens Profile → Log out and clicks the X of the Account card
- **THEN** the account view is hidden and the Profile screen is shown

#### Scenario: Close a guest's account view
- **WHEN** a signed-in guest opens Profile → Log out (the guest card is shown over the Account card) and clicks the X of the Account card
- **THEN** the account view, including the guest card, is hidden and the Profile screen is shown

#### Scenario: Open again after closing
- **WHEN** the player closed the account view with the X and opens Profile → Log out again
- **THEN** the Account card is shown again and its X closes it again

### Requirement: Closing after a failed deletion reloads the game
When the player closes the account view with the X after a **Delete account** that erased the cloud data but failed to delete the account, the game SHALL reload and show the empty profile, as `player-account-deletion` requires for closing the account view.

#### Scenario: X after a failed deletion with erased cloud data
- **WHEN** the cloud data was overwritten with empty data, deleting the account failed and the error is shown, and the player goes Back to the Account card and clicks its X
- **THEN** the game reloads and every screen shows the empty profile and progress
- **AND** the player is still signed in to the same account

### Requirement: Every Account card button responds
Each button the Account card and its delete confirmation show (close, Log out, Delete account, Back, Delete) SHALL be the button the player sees and taps, and SHALL be active whenever its card is shown, so no visible button of the account view is inert.

#### Scenario: Generated account view wiring
- **WHEN** the account view is generated from the design
- **THEN** each of these buttons the view uses is enabled and interactable, lies inside its card, and no object between it and its card is hidden
- **AND** the close button the view uses is the X the card shows, not a hidden copy

#### Scenario: Log out, Delete and Back keep working
- **WHEN** the player uses Log out, Delete account, Back or Delete on the account view
- **THEN** each does what it did before this change

### Requirement: Signed-state errors are visible on the active card
Every signed-in account-view error SHALL appear on the card currently visible to the player—on the delete confirmation card when confirming account deletion, or on the guest card when a guest's external sign-in link or account switch fails—using localized, readable text in the error color, and SHALL NOT appear on hidden cards.

#### Scenario: Delete failure displays on the confirmation card
- **WHEN** a signed-in player (named account or guest) taps **Delete** on the delete confirmation card and the request fails
- **THEN** the localized delete-error message appears on the delete confirmation card between the warning body and the action buttons
- **AND** the confirmation card expands cleanly so the error text wraps inside the card without overflowing or overlapping the **Back** or **Delete** buttons

#### Scenario: Guest provider failure displays on the guest card
- **WHEN** a signed-in guest taps an external sign-in button (such as **Continue with Google**) on the guest card and credential retrieval, account linking, or switching fails
- **THEN** a localized, readable error message appears on the guest card
- **AND** the delete confirmation card has no error text

#### Scenario: Switching cards clears previous status messages
- **WHEN** an error message is shown on the guest card and the guest taps **Delete account**, OR an error message is shown on the delete confirmation card and the player taps **Back**
- **THEN** the previous error message is cleared and hidden on both cards

#### Scenario: Generated account view supports confirmation errors
- **WHEN** the login view prefab is built from the design components
- **THEN** the delete confirmation card contains a dedicated wrapping error label wired to the view, initially hidden, positioned between the body text and the buttons
- **AND** the delete confirmation card automatically sizes its height to fit its visible content
