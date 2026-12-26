# Spec Delta

## ADDED Requirements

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
