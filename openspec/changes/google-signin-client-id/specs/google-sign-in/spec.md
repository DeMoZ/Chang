# Spec Delta

## Purpose

Defines when players can sign in to KruChaang with their Google account and what Google client configuration the game ships with, so that Google sign-in works on the web game in every environment without any secret in the client.

## ADDED Requirements

### Requirement: Google sign-in on the web game
On WebGL the game SHALL offer Google sign-in on the login screen and in the guest card of the profile, on every hosted environment (`dev.kruchaang.win`, `staging.kruchaang.win`, `kruchaang.win`, `www.kruchaang.win`). Signing in with an allowed Google account SHALL sign the player in to the game's account system.

#### Scenario: Google button is shown on dev
- **WHEN** a signed-out tester (fresh profile, no saved session) opens `dev.kruchaang.win`, presses **Play** and reaches the login screen
- **THEN** the Google sign-in button is shown

#### Scenario: A test user signs in with Google on dev
- **WHEN** a Google account listed as a test user of the consent screen presses the Google button on `dev.kruchaang.win` and picks that account in Google's popup
- **THEN** the popup closes and the game is signed in with that Google account
- **AND** the profile shows the player as signed in with Google, not as a guest

#### Scenario: The player closes Google's popup
- **WHEN** the player closes Google's popup without picking an account
- **THEN** the game stays on the screen it was on, still signed out (or still a guest), and the Google button works again

#### Scenario: A Google account that is not allowed
- **WHEN** a Google account that is not a test user tries to sign in while the consent screen is in Testing
- **THEN** Google refuses it in the popup and the game is not signed in with it

### Requirement: Public Google client configuration only
The game SHALL ship only the public Google Web client ID, one ID shared by all environments. It SHALL NOT contain a Google client secret.

#### Scenario: Repository check
- **WHEN** the game's own files (`Assets/`, `ProjectSettings/`, excluding submodules and third-party packages) are searched for Google client secret values (prefix `GOCSPX-`) and real client IDs (`<digits>-<id>.apps.googleusercontent.com`)
- **THEN** no client secret is found, and the only client ID is the Web client ID in the Google sign-in config
