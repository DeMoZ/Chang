# mobile-build-version-check Specification

## Purpose

Checks at mobile app startup whether the installed build version matches the current environment's CCD `live` content release, and blocks startup with a store update prompt when the client is out of date.

## Requirements

### Requirement: Mobile startup checks CCD version before loading content
On Android and iOS players, the startup sequence SHALL fetch `version.json` from the active environment and platform's CCD `live` release before downloading Addressables content and without requiring player authentication.

#### Scenario: Matching version continues startup
- **WHEN** an Android or iOS player with build version `0.1.3` starts and the environment's CCD `live` release serves `version.json` with `{"version":"0.1.3"}`
- **THEN** startup proceeds to download Addressables content and authenticate as usual

#### Scenario: Check runs before Addressables
- **WHEN** an outdated Android player starts against a newer CCD `live` release whose catalog does not match the client version
- **THEN** the version check detects the mismatch before Addressables initialization runs, so the player sees the update prompt instead of a generic load error

### Requirement: Check is skipped outside mobile players
The mobile build version check SHALL NOT run in the Unity Editor, on WebGL, or on Standalone players.

#### Scenario: Unity Editor Play mode skips the check
- **WHEN** the game starts in the Unity Editor (for any active build target and environment)
- **THEN** no CCD `version.json` request is made and startup continues directly to Addressables loading

#### Scenario: WebGL player keeps its page-level check
- **WHEN** the game starts in a WebGL player
- **THEN** the mobile build version check is skipped and the existing `index.html` `version.json` reload flow remains unchanged

### Requirement: Strict version comparison determines mismatch
The client SHALL treat any non-empty expected version in `version.json` that is not strictly equal (`!=`, after trimming whitespace) to the running player's version as a mismatch.

#### Scenario: Older client version mismatches
- **WHEN** the running client version is `0.1.2` and `version.json` reports `0.1.3`
- **THEN** the check reports a version mismatch

#### Scenario: Newer client version mismatches
- **WHEN** the running client version is `0.1.4` and `version.json` reports `0.1.3`
- **THEN** the check reports a version mismatch

#### Scenario: Empty or whitespace expected version is ignored
- **WHEN** `version.json` returns `{"version":""}` or `{"version":"   "}`
- **THEN** the check treats the response as invalid and does not block startup

### Requirement: Blocking update popup on version mismatch
When a version mismatch is detected, startup SHALL stop before loading content and show a blocking update popup that cannot be dismissed into the game; when a store URL is configured for the platform, the popup SHALL provide an **Update** button that opens that URL and keeps the popup open.

#### Scenario: Mismatch on Android with store URL available
- **WHEN** a version mismatch is detected on an Android player with a resolved store URL
- **THEN** startup stops without downloading Addressables, a blocking update popup is shown with localized title, body, and **Update** button (using English fallbacks when keys are missing), and tapping **Update** opens the store URL while keeping the popup displayed

#### Scenario: Mismatch on a platform with no store URL configured
- **WHEN** a version mismatch is detected on iOS while no App Store URL is configured
- **THEN** startup stops without downloading Addressables and the blocking update popup displays the update message without a store button

### Requirement: Store URL resolution per mobile platform
Mobile store URLs SHALL be read from a project config asset; on Android, an empty override SHALL default to `https://play.google.com/store/apps/details?id=<bundleId>`, while on iOS an empty value SHALL resolve to no store URL.

#### Scenario: Default Android Play Store URL
- **WHEN** the Android store URL field in the config is empty on a player with bundle identifier `com.roman.kolychev.Chang`
- **THEN** the resolved store URL is `https://play.google.com/store/apps/details?id=com.roman.kolychev.Chang`

#### Scenario: Explicit store URL override
- **WHEN** the config specifies a non-empty store URL for the current mobile platform
- **THEN** the resolved store URL is that trimmed URL

#### Scenario: Unconfigured iOS store URL
- **WHEN** the iOS store URL field in the config is empty on an iOS player
- **THEN** no store URL is resolved

### Requirement: Network and parsing errors fail open
If fetching or parsing `version.json` fails due to offline state, timeout, HTTP error (including `404`), malformed JSON, or missing CCD bucket configuration, the version check SHALL log a warning and allow startup to continue to normal content loading.

#### Scenario: Offline launch fails open
- **WHEN** an Android player launches without network access
- **THEN** the version check logs a warning, does not show the update popup, and hands off to Addressables loading where the existing retry flow handles offline errors

#### Scenario: Missing version.json fails open
- **WHEN** the CCD `live` release does not contain `version.json` (HTTP `404`)
- **THEN** the version check logs a warning and allows startup to proceed normally
