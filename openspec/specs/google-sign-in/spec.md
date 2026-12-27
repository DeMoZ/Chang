# google-sign-in Specification

## Purpose
Defines when players can sign in to KruChaang with their Google account and what Google client configuration the game ships with, so that Google sign-in works on the web game in every environment without any secret in the client.

## Requirements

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

### Requirement: Public Google client configuration only
The game SHALL ship only the public Google Web client ID, one ID shared by all environments. It SHALL NOT contain a Google client secret.

#### Scenario: Repository check
- **WHEN** the game's own files (`Assets/`, `ProjectSettings/`, excluding submodules and third-party packages) are searched for Google client secret values (prefix `GOCSPX-`) and real client IDs (`<digits>-<id>.apps.googleusercontent.com`)
- **THEN** no client secret is found, and the only client ID is the Web client ID in the Google sign-in config

### Requirement: Google sign-in on Android
On Android the game SHALL offer Google sign-in on the login screen and in the guest card of the profile, through the system Google account picker. Signing in SHALL sign the player in to the game's account system with the same accounts as the web game. It SHALL work for an APK signed with a key whose SHA-1 is registered for the package `com.roman.kolychev.Chang` in the game's Google Cloud project.

#### Scenario: Google button is shown on the dev APK
- **WHEN** a signed-out tester opens a dev APK (fresh install or cleared app data) and reaches the login screen
- **THEN** the Google sign-in button is shown

#### Scenario: A signed-out player signs in with a new Google account
- **WHEN** a signed-out player presses the Google button and picks a Google account that no player has yet
- **THEN** the picker closes and the game is signed in to a new player with that Google account
- **AND** the profile shows the player as signed in with Google, not as a guest

#### Scenario: A signed-out player signs in with a known Google account
- **WHEN** a signed-out player presses the Google button and picks a Google account that already has a player in the same environment (for example one used on `dev.kruchaang.win`)
- **THEN** the game is signed in to that player and shows that player's profile and progress

#### Scenario: A guest links a new Google account
- **WHEN** a signed-in guest presses the Google button in the guest card and picks a Google account that no player has yet
- **THEN** the Google account is added to the guest, the player id and the progress stay, and the profile no longer shows the guest card

#### Scenario: A guest picks a Google account of another player
- **WHEN** a signed-in guest with some progress presses the Google button in the guest card and picks a Google account that another player already has
- **THEN** the game switches to that player, reboots, and the guest's progress is merged into that player's data

#### Scenario: The player cancels the account picker
- **WHEN** the player closes the account picker without picking an account (back gesture or tap outside)
- **THEN** the game stays on the screen it was on, still signed out (or still a guest), shows no error, and the Google button works again

#### Scenario: The signing key is not registered
- **WHEN** the APK is signed with a key whose SHA-1 has no Android client in the game's Google Cloud project and the player presses the Google button
- **THEN** the game stays signed out (or still a guest) and the Google button can be pressed again
- **AND** when Credential Manager returns a non-cancellation error, the game shows the sign-in error status (on Android 13 and older, Play Services returns status `16` / `RESULT_CANCELED`, which `credentials-play-services-auth:1.3.0` maps to `GetCredentialCancellationException` with no error banner)
