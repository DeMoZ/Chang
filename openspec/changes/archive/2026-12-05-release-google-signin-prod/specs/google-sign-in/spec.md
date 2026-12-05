# Spec Delta

## MODIFIED Requirements

### Requirement: Google sign-in on the web game
On WebGL the game SHALL offer Google sign-in on the login screen and in the guest card of the profile, on every hosted environment (`dev.kruchaang.win`, `staging.kruchaang.win`, `kruchaang.win`, `www.kruchaang.win`). Signing in with a Google account SHALL sign the player in to the game's account system.

#### Scenario: Google button is shown on dev
- **WHEN** a signed-out tester (fresh profile, no saved session) opens `dev.kruchaang.win`, presses **Play** and reaches the login screen
- **THEN** the Google sign-in button is shown

#### Scenario: A player signs in with Google on dev
- **WHEN** a player presses the Google button on `dev.kruchaang.win` and picks a Google account in Google's popup
- **THEN** the popup closes and the game is signed in with that Google account
- **AND** the profile shows the player as signed in with Google, not as a guest

#### Scenario: The player closes Google's popup
- **WHEN** the player closes Google's popup without picking an account
- **THEN** the game stays on the screen it was on, still signed out (or still a guest), and the Google button works again

#### Scenario: Google buttons on staging and production
- **WHEN** a signed-out player (fresh profile, no saved session) opens `staging.kruchaang.win` (after Cloudflare Access) or `kruchaang.win`, presses **Play** and reaches the login screen, then continues as a guest and opens the profile
- **THEN** the Google sign-in button is shown on the login screen
- **AND** the guest card in the profile shows the Google button

#### Scenario: A player signs in with Google on staging and production
- **WHEN** a player presses the Google button on `staging.kruchaang.win`, `kruchaang.win` or `www.kruchaang.win` and picks a Google account in Google's popup
- **THEN** the popup closes, with no `redirect_uri_mismatch` or origin error, and the game is signed in with that Google account
- **AND** the profile shows the player as signed in with Google, not as a guest

#### Scenario: Any Google account can sign in on production
- **WHEN** a Google account that is not on the consent screen's test user list signs in on `kruchaang.win`
- **THEN** Google does not block it as an unverified or testing app, and the game is signed in with that account
