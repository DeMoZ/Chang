# Spec Delta

## MODIFIED Requirements

### Requirement: Start screen before the game loads
When the page opens, it SHALL show a start screen with the KruChaang logo and a **Play** button, without waiting for any Unity build file. The button SHALL be reachable by keyboard and work with mouse and touch. The start screen SHALL also show a **Privacy policy** link to `privacy/` of the same host; following it SHALL NOT start the game or request any `Build/*` file.

#### Scenario: First visit in a browser tab
- **WHEN** a person opens the game page in a browser tab
- **THEN** the start screen with the logo and the **Play** button is shown
- **AND** no loading progress bar is shown yet

#### Scenario: Privacy policy link on the start screen
- **WHEN** a person on the start screen taps or clicks **Privacy policy** (or reaches it with Tab and presses Enter)
- **THEN** the privacy policy page of the same host opens
- **AND** no `Build/*` file was requested

#### Scenario: Link does not cover the Play button
- **WHEN** the start screen is shown in a 375 × 667 viewport and on a desktop window
- **THEN** the link is fully visible, does not overlap the logo or the **Play** button, and has a touch target at least 44 px high
