# Spec Delta

## ADDED Requirements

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
