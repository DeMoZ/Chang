# Spec Delta

## MODIFIED Requirements

### Requirement: Google sign-in on the web game
On WebGL the game SHALL offer Google sign-in on the login screen, in the guest card, and in the account card's linked-methods section, on every hosted environment (`dev.kruchaang.win`, `staging.kruchaang.win`, `kruchaang.win`, `www.kruchaang.win`). Signing in or linking with a Google account SHALL verify the Google ID token (and the generated OIDC nonce) on the KruChaang backend and resolve to the canonical backend player.

#### Scenario: Google button is shown on dev
- **WHEN** a signed-out tester (fresh profile, no saved session) opens `dev.kruchaang.win`, presses **Play** and reaches the login screen
- **THEN** the Google sign-in button is shown

#### Scenario: A player signs in with Google on dev
- **WHEN** a player presses the Google button on `dev.kruchaang.win` and picks a Google account in Google's popup
- **THEN** the popup closes, the game sends the Google ID token and nonce to the KruChaang backend, and the game is signed in with that Google account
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
- **THEN** the popup closes, with no `redirect_uri_mismatch` or origin error, and the game is signed in with that Google account on the KruChaang backend
- **AND** the profile shows the player as signed in with Google, not as a guest

#### Scenario: Any Google account can sign in on production
- **WHEN** a Google account that is not on the consent screen's test user list signs in on `kruchaang.win`
- **THEN** Google does not block it as an unverified or testing app, and the game is signed in with that account

### Requirement: Google sign-in on Android
On Android the game SHALL offer Google sign-in on the login screen, in the guest card, and in the account card's linked-methods section, through the system Google account picker. Signing in SHALL authenticate against the KruChaang backend and reach the same canonical player as the web game in the same environment. It SHALL work for an APK signed with a key whose SHA-1 is registered for the package `com.roman.kolychev.Chang` in the game's Google Cloud project.

#### Scenario: Google button is shown on the dev APK
- **WHEN** a signed-out tester opens a dev APK (fresh install or cleared app data) and reaches the login screen
- **THEN** the Google sign-in button is shown

#### Scenario: A signed-out player signs in with a new Google account
- **WHEN** a signed-out player presses the Google button and picks a Google account that no player has yet
- **THEN** the picker closes and the game is signed in to a new backend player with that Google account
- **AND** the profile shows the player as signed in with Google, not as a guest

#### Scenario: A signed-out player signs in with a known Google account
- **WHEN** a signed-out player presses the Google button and picks a Google account that already has a player in the same environment (for example one used on `dev.kruchaang.win`)
- **THEN** the game is signed in to that same backend player and shows that player's profile and progress

#### Scenario: A guest links a new Google account
- **WHEN** a signed-in guest presses the Google button in the guest card and picks a Google account that no player has yet
- **THEN** the Google account is linked to the guest on the backend, the player id and progress stay, and the profile no longer shows the guest card

#### Scenario: A guest picks a Google account of another player
- **WHEN** a signed-in guest with some progress presses the Google button in the guest card and picks a Google account that another player already has
- **THEN** the game flushes local guest changes, the backend atomically merges the guest's progress into that player and deletes the guest record, and the game switches to that player and reloads with the merged data

#### Scenario: The player cancels the account picker
- **WHEN** the player closes the account picker without picking an account (back gesture or tap outside)
- **THEN** the game stays on the screen it was on, still signed out (or still a guest), shows no error, and the Google button works again

#### Scenario: The signing key is not registered
- **WHEN** the APK is signed with a key whose SHA-1 has no Android client in the game's Google Cloud project and the player presses the Google button
- **THEN** the game stays signed out (or still a guest) and the Google button can be pressed again
- **AND** when Credential Manager returns a non-cancellation error, the game shows the sign-in error status (on Android 13 and older, Play Services returns status `16` / `RESULT_CANCELED`, which `credentials-play-services-auth:1.3.0` maps to `GetCredentialCancellationException` with no error banner)
