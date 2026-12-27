# Spec Delta

## MODIFIED Requirements

### Requirement: Every Account card button responds
Each button the Account card, its linked sign-in methods section, its account-switch conflict card, and its delete confirmation show (close, Log out, Delete account, Link/Unlink method buttons, Stay, Switch account, Back, Delete) SHALL be the button the player sees and taps, and SHALL be active whenever its card is shown, so no visible button of the account view is inert.

#### Scenario: Generated account view wiring
- **WHEN** the account view is generated from the design
- **THEN** each of these buttons the view uses is enabled and interactable, lies inside its card, and no object between it and its card is hidden
- **AND** the close button the view uses is the X the card shows, not a hidden copy

#### Scenario: Log out, Delete and Back keep working
- **WHEN** the player uses Log out, Delete account, Back or Delete on the account view
- **THEN** each does what it did before this change

### Requirement: Signed-state errors are visible on the active card
Every signed-in account-view error SHALL appear on the card currently visible to the player—on the delete confirmation card when confirming account deletion, on the guest card when a guest's external sign-in link or account switch fails, or on the account card when a non-guest link or unlink fails—using localized, readable text in the error color, and SHALL NOT appear on hidden cards.

#### Scenario: Delete failure displays on the confirmation card
- **WHEN** a signed-in player (named account or guest) taps **Delete** on the delete confirmation card and the request fails
- **THEN** the localized delete-error message appears on the delete confirmation card between the warning body and the action buttons
- **AND** the confirmation card expands cleanly so the error text wraps inside the card without overflowing or overlapping the **Back** or **Delete** buttons

#### Scenario: Guest provider failure displays on the guest card
- **WHEN** a signed-in guest taps an external sign-in button (such as **Continue with Google**) on the guest card and credential retrieval, account linking, or switching fails
- **THEN** a localized, readable error message appears on the guest card
- **AND** the delete confirmation card has no error text

#### Scenario: Non-guest link or unlink failure displays on the account card
- **WHEN** a signed-in non-guest player taps a Link or Unlink action on the account card and the backend rejects or fails the request
- **THEN** a localized, readable error message appears on the account card
- **AND** neither the guest card nor the delete confirmation card shows stale error text

#### Scenario: Switching cards clears previous status messages
- **WHEN** an error message is shown on the guest card or account card and the player opens **Delete account**, OR an error message is shown on the delete confirmation card and the player taps **Back**
- **THEN** the previous error message is cleared and hidden on all cards

#### Scenario: Generated account view supports confirmation errors
- **WHEN** the login view prefab is built from the design components
- **THEN** the delete confirmation card contains a dedicated wrapping error label wired to the view, initially hidden, positioned between the body text and the buttons
- **AND** the delete confirmation card automatically sizes its height to fit its visible content

## ADDED Requirements

### Requirement: Account card displays and manages linked sign-in methods
When a signed-in non-guest player opens the Account card, the card SHALL display the player's currently linked sign-in methods (with their display label when provided), show link controls for supported methods that are not yet linked, and allow unlinking any linked method only while more than one non-guest method is linked.

#### Scenario: Non-guest views linked and available methods
- **WHEN** a player signed in only with Google opens Profile → Log out
- **THEN** the Account card lists Google as linked (showing its masked email label when available) with its unlink control disabled or guarded because it is the last method
- **AND** the Account card offers adding a username and password (and hides unsupported external providers)

#### Scenario: Non-guest links and then unlinks a method
- **WHEN** a player with username/password links Google from the Account card
- **THEN** both username/password and Google appear as linked and both can be unlinked
- **AND** unlinking Google removes it from the list and disables unlinking on the remaining username/password method

### Requirement: Account card handles non-guest identity conflict explicitly
When a signed-in non-guest player attempts to link a credential that already belongs to another player, the Account view SHALL present a conflict prompt explaining that the account is already in use and offering **Stay** and **Switch account**, without merging the two accounts.

#### Scenario: Conflict prompt Stay keeps current account
- **WHEN** the conflict prompt is shown and the player taps **Stay**
- **THEN** the prompt closes, the Account card returns to normal, and the current player stays signed in unchanged

#### Scenario: Conflict prompt Switch changes account without merging
- **WHEN** the conflict prompt is shown and the player taps **Switch account**
- **THEN** the game signs in to the other account without merging progress and reloads into that account

## REMOVED Requirements

### Requirement: Closing after a failed deletion reloads the game
**Reason**: Account deletion now executes as a single atomic backend transaction (`DELETE /v1/me`) rather than a two-step Unity Cloud Save overwrite followed by Unity `DeleteAccountAsync`, so the half-deleted state (cloud data wiped while the account still exists) can no longer occur.
**Migration**: Failed `DELETE /v1/me` requests leave the player's account and data intact and keep the confirmation card open for retry or **Back**; successful `DELETE /v1/me` clears local data and signs the player out immediately.
