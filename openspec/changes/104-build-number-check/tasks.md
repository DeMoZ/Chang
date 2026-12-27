# Tasks

## 1. CCD version.json publishing

- [x] 1.1 Update `ContentRelease.BuildAndRelease` (`Assets/Project/Scripts/Editor/Build/ContentRelease.cs`) to upload `version.json` (`{"version":"<PlayerSettings.bundleVersion>"}`) to the active platform's CCD `dev` bucket after `AddressableAssetSettings.BuildAndReleasePlayerContent()` succeeds, create a new release containing both the content and `version.json`, and assign `dev` `live` to that release (leaving `dev` `live` unchanged if any step fails); add unit tests for `version.json` serialization and MD5/size helper logic and verify they pass in EditMode.
- [x] 1.2 Document CCD `version.json` publishing and promotion in `Docs/build-and-deploy.md` (**Content builds** and **Release flow**), and verify the documented CCD client API URL matches `Remote.LoadPath` in `Assets/AddressableAssetsData/AddressableAssetSettings.asset`.

## 2. Store URL config and CCD entry URL helper

- [x] 2.1 Add `AppEnvironment.TryGetCcdEntryUrl` in `Assets/Project/Scripts/Game/Resources/AppEnvironment.cs` (both explicit-parameter and current-runtime overloads) matching `Remote.LoadPath`, extend `Assets/Project/Tests/EditMode/AppEnvironmentTests.cs` to verify valid URLs per environment/platform, path escaping, and missing project id or platform handling, and confirm the tests pass.
- [x] 2.2 Create `StoreLinksConfig` (`Assets/Project/Scripts/Services/StoreLinksConfig.cs`) and `Assets/Project/Resources/StoreLinksConfig.asset` with optional `_androidStoreUrl` / `_iosStoreUrl` overrides and `ResolveStoreUrl(RuntimePlatform, string)` (Android defaults to `https://play.google.com/store/apps/details?id=<bundleId>`, iOS defaults to `null`), add EditMode unit tests covering default Android, explicit Android/iOS overrides, empty iOS, and non-mobile platforms, and confirm the tests pass.

## 3. Mobile version check service and blocking update popup

- [x] 3.1 Implement `BuildVersionCheckService` (`Assets/Project/Scripts/Services/BuildVersionCheckService.cs`) with `ShouldCheckPlatform` (Android/iOS players only; skipped in Editor, WebGL, and Standalone), `UnityWebRequest.Get` fetch with `Cache-Control: no-cache` and 10s timeout, strict `!=` version comparison (`ParseVersion` / `IsMismatch`), and fail-open warning behavior on network, HTTP, or JSON errors; add `Assets/Project/Tests/EditMode/BuildVersionCheckTests.cs` covering all branches and verify the tests pass.
- [x] 3.2 Add `UpdatePopupModel` (`Assets/Project/Scripts/UI/Popup/UpdatePopupModel.cs`) and `PopupManager.ShowUpdatePopup` (`Assets/Project/Scripts/UI/Popup/PopupManager.cs`) using existing `PopupView` elements and `LocalizationService.Localize` (`Lobby.Popup.Update.Title`, `Lobby.Popup.Update.Message`, `Lobby.Popup.Update.Button` with English fallbacks), keeping the popup open when **Update** is tapped and omitting the button when no store URL is available; verify the project compiles without errors.
- [ ] 3.3 Bind `StoreLinksConfig` (using `StoreLinksConfig.Load() ?? ScriptableObject.CreateInstance<StoreLinksConfig>()` so a missing asset never breaks DI) and `BuildVersionCheckService` in `ProjectInstaller` (`Assets/Project/Scripts/Game/Installers/ProjectInstaller.cs`), and call `BuildVersionCheckService.CheckAsync(_cts.Token)` in `Reboot.LoadingSequenceAsync` (`Assets/Project/Scripts/Game/Reboot.cs`) before `AddressablesDownloader.PreloadAtGameStartAsync`, stopping startup on mismatch with a clean backdrop (`loadingUiController.SetPercents(0)` + `_popupManager.ShowLoadingUi(new LoadingUiModel(LoadingElements.Background))`) and the blocking update popup (disposed in `Reboot.Dispose()`); update `Docs/architecture.md` and `Docs/build-and-deploy.md` (including **Build number check** and removing mobile check from **Not done yet**), and verify Editor Play mode skips the check and reaches the lobby.

## 4. End-to-end verification

- [x] 4.1 Run all EditMode tests in the Unity Test Runner and verify zero failures and zero `error CS` lines in the Editor log.
- [ ] 4.2 With the `Android` build target active, run **Chang/Content/Build & Release to dev**, verify `curl -sL` on the `dev` `Android` `live` `version.json` entry returns `{"version":"<bundleVersion>"}`, and verify on an Android device that a matching `dev` APK loads normally while a mismatched `dev` APK stops before Addressables, displays the blocking update popup, and opens the Play Store URL when **Update** is tapped (and fails open when launched offline).
- [ ] 4.3 Reopen the project in the windowed Unity Editor and verify `git status --porcelain` shows no unintended rewrites of project settings, `StoreLinksConfig.asset`, or TMP font assets.

## Workflow follow-up

- Add the localization keys to the Google Sheets `Lobby` sheet (do not edit `Assets/Resources/Localization/Lobby.csv` directly; fill translations for Russian and other enabled languages in the sheet) and sync localization:
  - `Lobby.Popup.Update.Title`: English `Update available`
  - `Lobby.Popup.Update.Message`: English `A new version of KruChaang is available. Please update the app to continue.`
  - `Lobby.Popup.Update.Button`: English `Update`
- Archive `104-build-number-check` in a separate session after code review and verification pass.
