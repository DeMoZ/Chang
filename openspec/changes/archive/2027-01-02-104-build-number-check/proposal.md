# Proposal

## Why

Completes GitHub issue #104 (Build number check: reload WebGL / open store on mismatch) for mobile platforms. The WebGL reload check (`version.json` in `index.html`) was already merged in PR #114, leaving mobile players (Android, and future iOS) without a version check: an outdated mobile app tries to load a CCD remote catalog (`catalog_<bundleVersion>.json`) that the newer CCD `live` release no longer has, failing with a generic connection error instead of directing the player to update.

## What Changes

- Publish `version.json` (`{"version":"<bundleVersion>"}`) inside the platform's CCD bucket during **Chang/Content/Build & Release to dev** so the `live` release carries the expected build version per environment and per platform, and **Chang/Content/Promote dev to production (live)** promotes it alongside the catalog and bundles without manual Dashboard steps.
- Add a ScriptableObject config (`StoreLinksConfig` in `Assets/Project/Resources/`) holding mobile store URLs (Android defaults to the Google Play URL built from `Application.identifier` when left empty; iOS URL stays empty until the App Store release).
- Add a `BuildVersionCheckService` bound in `ProjectInstaller` and invoked in `Reboot.LoadingSequenceAsync` before `AddressablesDownloader.PreloadAtGameStartAsync` (no Unity Authentication required because CCD buckets are public).
- On mobile platforms (`Android` and `iOS`), fetch `version.json` from the current environment and platform's CCD `live` release, compare strictly (`!=`) against `Application.version`, and on mismatch show a blocking update popup ("Update available" + **Update** button opening the configured store URL, or an informational message without a store button when the store URL is empty).
- Fail open on network/HTTP/JSON/missing-file errors (proceed to normal Addressables loading, which already owns offline retry), skip the check in the Unity Editor and on WebGL/Standalone, and leave the existing WebGL `index.html` `version.json` reload flow unchanged.
- Update `Docs/build-and-deploy.md` to document the CCD `version.json` release step, mobile version check behavior, and store URL configuration, and remove mobile build number check from "Not done yet".

### Out of Scope

- Changing or replacing the existing WebGL `index.html` `version.json` check and Service Worker reload behavior (already shipped in PR #114).
- Adding Unity Remote Config (`com.unity.services.remote-config`) or changing the startup order of `AuthorizationService` vs `AddressablesDownloader`.
- Minimum-version / semver range compatibility (`<` checks) or optional/dismissible updates (remote catalogs are keyed strictly by `bundleVersion`).
- Creating Google Play or App Store listings, AAB/Play App Signing setup, iOS bundle ID setup, or editing `Localization/*.csv` directly (new localization rows are listed for manual entry in Google Sheets).

## Capabilities

### New Capabilities
- `mobile-build-version-check`: Mobile startup build version check against the current environment's CCD `live` `version.json`, store URL configuration, fail-open behavior on fetch errors, and blocking update popup directing players to the store on mismatch.

### Modified Capabilities
- `content-release`: **Chang/Content/Build & Release to dev** also writes `version.json` (`{"version":"<bundleVersion>"}`) into the active platform's CCD `dev` bucket so the `live` release (and any release promoted to `production`) includes the expected build version.

## Impact

- **Editor tooling**: `Assets/Project/Scripts/Editor/Build/ContentRelease.cs` (upload `version.json` to CCD bucket and create/badge the release containing it).
- **Runtime services & config**: `Assets/Project/Scripts/Game/Resources/AppEnvironment.cs` (helper to build CCD entry URL for current/specified environment and platform), new `StoreLinksConfig` ScriptableObject + asset in `Assets/Project/Resources/`, new `BuildVersionCheckService` in `Assets/Project/Scripts/Services/`, wired in `Assets/Project/Scripts/Game/Installers/ProjectInstaller.cs` and `Assets/Project/Scripts/Game/Reboot.cs`.
- **UI**: New update popup model and method in `Assets/Project/Scripts/UI/Popup/PopupManager.cs` using existing `PopupView` elements; new localization keys (`Lobby.Popup.Update.*`) using `LocalizationService.Localize(key, fallback)` with Google Sheets rows provided for sync.
- **Tests**: New EditMode NUnit tests in `Assets/Project/Tests/EditMode/` covering version parsing/comparison, CCD URL construction, platform gating, and store URL resolution.
- **Docs**: `Docs/build-and-deploy.md`.
