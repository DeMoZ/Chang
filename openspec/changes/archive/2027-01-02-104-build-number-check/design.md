# Design

## Context

See [proposal.md](proposal.md) for motivation and scope (GitHub issue #104).

Current startup and release architecture relevant to this change (`Docs/architecture.md`, `Docs/build-and-deploy.md`):
- `Bootstrap` initializes `ProjectContext` (`ProjectInstaller`), including `LocalizationService` (`IInitializable`, sets device language), `PopupManager`, `AddressablesDownloader`, and `AuthorizationService`, then loads `Reboot`.
- `AppEnvironment` (`[RuntimeInitializeOnLoadMethod(BeforeSceneLoad)]`) resolves `Current` (`dev`, `staging`, `production`) and platform (`WebGL`, `Android`, `iOS`, `StandaloneOSX`), and applies `CcdManager.EnvironmentName`, `CcdManager.BucketId`, and `CcdManager.Badge` (`live`) before any scene loads.
- `Reboot.LoadingSequenceAsync` shows `LoadingUiController`, runs `AddressablesDownloader.PreloadAtGameStartAsync` (which downloads `catalog_<bundleVersion>.json` and `Base` bundles from CCD), then calls `AuthorizationService.AuthenticateAsync()` and loads `Game`.
- `ContentRelease` (`Assets/Project/Scripts/Editor/Build/ContentRelease.cs`) runs `AddressableAssetSettings.BuildAndReleasePlayerContent()`, obtains a Unity Services token via `genesis-token-exchange`, and assigns the `live` badge via the CCD Management REST API (`/api/ccd/management/v1/...`). `Promote` copies the `dev` `live` release into `production` and assigns `production` `live`.
- `Packages/manifest.json` does not include `com.unity.services.remote-config`, and CCD buckets are public (readable via the CCD Client API without Unity Authentication).

## Goals / Non-Goals

**Goals:**
- Keep the expected mobile build version synchronized with each platform and environment's CCD `live` release automatically during `Build & Release` and `Promote`, with no manual dashboard edits.
- Check the version in `Reboot` before Addressables initialization so outdated mobile builds get a clear, blocking store-update prompt instead of failing inside Addressables catalog download.
- Keep all decision logic (platform gating, CCD URL formatting, JSON parsing, strict comparison, store URL resolution) pure and testable in EditMode NUnit tests.

**Non-Goals:**
- Altering WebGL's `index.html` / `ServiceWorker.js` / `WebGLBuildVersion.cs` flow.
- Reordering `AuthorizationService` before `AddressablesDownloader` or adding Unity Remote Config.
- Editing `Assets/Resources/Localization/*.csv` directly (rows are documented for Google Sheets import).

## Decisions

### 1. Version source: `version.json` in the platform's CCD `live` release
- **Choice**: `ContentRelease.BuildAndRelease` uploads `version.json` (`{"version":"<PlayerSettings.bundleVersion>"}`, identical schema to WebGL's `WebGLBuildVersion.cs`) into the active platform's CCD `dev` bucket right after `AddressableAssetSettings.BuildAndReleasePlayerContent()` succeeds, creates a new CCD release from the bucket's current entries (which include the just-uploaded Addressables catalog/bundles plus `version.json`), and assigns the `live` badge to that release.
- **Why**:
  - Automatically per environment (`dev`, `production`) and per platform (`Android`, `iOS`, `WebGL`, `StandaloneOSX`).
  - Promoted atomically alongside catalog and bundles by `ContentRelease.Promote` with zero changes to `Promote` and no manual Dashboard sync.
  - Publicly readable through the CCD Client API before Unity Authentication and before Addressables initialization:
    `https://{cloudProjectId}.client-api.unity3dusercontent.com/client_api/v1/environments/{env}/buckets/{bucketId}/release_by_badge/{badge}/entry_by_path/content/?path=version.json`
- **Alternatives considered**:
  - *Unity Remote Config*: Requires adding `com.unity.services.remote-config`, initializing UGS and authenticating before the check (conflicting with `Reboot` loading Addressables before auth), and manually updating values per environment in the Unity Dashboard.
  - *Public JSON on Cloudflare Pages*: `dev.kruchaang.win` is behind Cloudflare Access, so `dev` APKs could not fetch it without opening another public endpoint, and mobile releases do not deploy Cloudflare Pages.
- **CCD Management API details**: `ContentRelease.cs` already calls `/api/ccd/management/v1/projects/{projectId}/environments/{environmentId}/buckets/{bucketId}/...` with the Editor's exchanged bearer token. For `version.json`, compute UTF-8 bytes, byte size, and lowercase MD5 hash; upsert the `version.json` entry metadata, upload the raw JSON bytes to the entry's content endpoint, then `POST .../releases` to snapshot the bucket and assign `live` to that returned release. Exact entry upsert/upload endpoints should be confirmed against the installed `com.unity.services.ccd.management` 3.0.3 package source in `Library/PackageCache` during implementation. Because `AssignBadge` only runs after `version.json` upload and release creation succeed, any failure leaves `dev` `live` untouched on the previous release.

### 2. CCD entry URL builder in `AppEnvironment`
- **Choice**: Add a public static `AppEnvironment.TryGetCcdEntryUrl(string cloudProjectId, string environmentName, string platform, string entryPath, out string url)` (and a convenience overload using `Application.cloudProjectId`, `Current`, and `GetPlatform()`).
- **Why**: Keeps all CCD bucket/badge/URL knowledge in `AppEnvironment` (single source of truth matching `Remote.LoadPath` in `AddressableAssetSettings.asset`) and makes URL construction unit-testable in `Chang.Tests.EditMode`.

### 3. Runtime service and startup integration (`BuildVersionCheckService` + `Reboot`)
- **Choice**: Add `BuildVersionCheckService` (`Assets/Project/Scripts/Services/BuildVersionCheckService.cs`), bound in `ProjectInstaller` as `AsSingle`, injected into `Reboot`.
  - `Reboot.LoadingSequenceAsync` awaits `_buildVersionCheckService.CheckAsync(_cts.Token)` right after showing `LoadingUiController` and before `_assetDownloader.PreloadAtGameStartAsync`.
  - Platform gating: `ShouldCheckPlatform(RuntimePlatform platform, bool isEditor)` returns `true` only when `!isEditor && (platform == RuntimePlatform.Android || platform == RuntimePlatform.IPhonePlayer)`.
  - HTTP fetch: `UnityWebRequest.Get(url)` with `timeout = 10` seconds and `Cache-Control: no-cache`, awaited via UniTask with the caller's `CancellationToken` (cancellation propagates normally; network/HTTP/timeout/JSON errors log a warning and return `NoMismatch` so startup fails open to Addressables).
  - Comparison: `ParseVersion(string json)` extracts and trims `version`; `IsMismatch(string currentVersion, string expectedVersion)` returns `true` iff `!string.IsNullOrWhiteSpace(expectedVersion)` and `!string.Equals(currentVersion?.Trim(), expectedVersion.Trim(), StringComparison.Ordinal)`.
- **Why**: Matches `Docs/architecture.md` (services in `ProjectInstaller`, `UniTask` `*Async(CancellationToken)`, `DMZLogger`). Failing open preserves offline startup and lets `AddressablesDownloader` + `RetryPopup` remain the single owner of offline/retry UX.

### 4. Store URL configuration (`StoreLinksConfig`)
- **Choice**: Add `StoreLinksConfig` (`ScriptableObject` at `Assets/Project/Scripts/Services/StoreLinksConfig.cs`, asset `Assets/Project/Resources/StoreLinksConfig.asset`), loaded via `StoreLinksConfig.Load()` (same resilient pattern as `GoogleSignInConfig.Load()`: loads from `Resources` and logs a warning if missing), bound in `ProjectInstaller` as `StoreLinksConfig.Load() ?? ScriptableObject.CreateInstance<StoreLinksConfig>()` (so Zenject never receives `null`) and injected into `BuildVersionCheckService`.
  - Fields: `[SerializeField] private string _androidStoreUrl;` (default empty) and `[SerializeField] private string _iosStoreUrl;` (default empty).
  - Pure resolution method `ResolveStoreUrl(RuntimePlatform platform, string bundleId)`:
    - Android: returns trimmed `_androidStoreUrl` if non-empty, otherwise `https://play.google.com/store/apps/details?id={bundleId}` (when `bundleId` is non-empty).
    - iOS: returns trimmed `_iosStoreUrl` if non-empty, otherwise `null`.
    - Other platforms: `null`.
- **Why**: Works immediately on Android using `Application.identifier` (`com.roman.kolychev.Chang`) with zero hard-coded overrides, supports an explicit override if needed, and keeps iOS ready without hard-coding a placeholder URL before the App Store listing exists.

### 5. Blocking Update Popup (`PopupManager` + `UpdatePopupModel`)
- **Choice**: Add `UpdatePopupModel` (`Assets/Project/Scripts/UI/Popup/UpdatePopupModel.cs`) and `PopupManager.ShowUpdatePopup(UpdatePopupModel model)` using existing `PopupView` elements (`PopupHeader`, `PopupLabel`, and a single `PopupButton` added only when `HasStoreUrl` is `true`, using `new DMZState<bool>()` like `ShowRetryPopup`).
  - On mismatch in `Reboot`: stop loading progress simulation (`loadingUiController.SetPercents(0)`) and switch the loading screen to backdrop-only via `_popupManager.ShowLoadingUi(new LoadingUiModel(LoadingElements.Background))` (which disposes the previous `LoadingUiModel` cleanly while keeping the backdrop behind the modal), show the update popup, store `_updatePopupController` (disposed in `Reboot.Dispose()`), and `return` without calling Addressables or Auth.
  - Clicking **Update** calls `Application.OpenURL(storeUrl)` and intentionally does **not** close the popup, so returning to the app without updating keeps it blocked.
- **Localization**: Use `LocalizationService.Localize(key, fallback)` with English fallbacks (the same pattern as `ProjectInstaller.FormatLoginResponse`). `LocalizationService.Initialize()` runs in `Bootstrap`, so the device language is already active in `Reboot`.
  - Rows to add to the Google Sheets `Lobby` sheet (never edit `Assets/Resources/Localization/Lobby.csv` by hand; add translations for Russian and other enabled languages in the sheet):
    - `Lobby.Popup.Update.Title` — English: `Update available`
    - `Lobby.Popup.Update.Message` — English: `A new version of KruChaang is available. Please update the app to continue.`
    - `Lobby.Popup.Update.Button` — English: `Update`

### 6. EditMode testing without adding `.asmdef` files
- **Choice**: Follow the existing `AppEnvironmentTests` convention in `Assets/Project/Tests/EditMode/Chang.Tests.EditMode.asmdef`, invoking pure static helpers in `Assembly-CSharp` (`AppEnvironment`, `StoreLinksConfig`, `BuildVersionCheckService`) and `Assembly-CSharp-Editor` (`ContentRelease`) via reflection (`Type.GetType`) rather than adding new `.asmdef` files under `Assets/Project/Scripts/`.
- **Why**: Keeps `Assets/Project/Scripts/` in `Assembly-CSharp` / `Assembly-CSharp-Editor` as documented in `Docs/architecture.md`.

### 7. Docs to update
- `Docs/build-and-deploy.md`: document CCD `version.json` publishing in **Content builds** / **Release flow**, document mobile build version check & `StoreLinksConfig` in **Build number check**, and remove mobile build number check from **Not done yet**.
- `Docs/architecture.md`: add `BuildVersionCheckService` and `StoreLinksConfig` to the `ProjectInstaller` bindings table and note the version check step in `Reboot`.

## Risks / Trade-offs

- [CCD `Build & Release` creates two releases per run (Addressables' release #N, then release #N+1 with `version.json`)] → Negligible overhead: CCD releases are immutable entry references without duplicate blob storage, and `live` moves directly to #N+1 in a single badge assignment so players never see #N.
- [Existing CCD releases built before this change lack `version.json`] → Mitigated by fail-open on HTTP `404`: older releases continue to work until the next **Chang/Content/Build & Release to dev** + promote populates `version.json`.
- [`dev` APKs are sideloaded, not installed from Google Play] → In `dev`, a mismatch still blocks the outdated APK (preventing confusing Addressables failures) and tapping **Update** opens the Play Store URL (or a tester sees the clear update prompt and installs the new APK via `adb`).
- [CCD Client API `entry_by_path` returns HTTP `307` redirect to the file CDN] → `UnityWebRequest` follows redirects by default (`redirectLimit` > 0); verify redirect handling in a real Android `dev` build test.
- [New `StoreLinksConfig.asset` must be created in Unity / with valid `.meta` and not cause fresh-checkout diffs] → Create the asset cleanly in the Editor (or with consistent YAML/meta) and verify `git status` is clean after reopening Unity.

## Migration Plan

1. Implement code, `StoreLinksConfig.asset`, EditMode tests, and docs on the feature branch.
2. Add the three `Lobby.Popup.Update.*` rows in Google Sheets and sync localization when convenient (English fallbacks work immediately in the meantime).
3. Run **Chang/Content/Build & Release to dev** with the `Android` build target so the `dev` `Android` `live` release contains `version.json`, verify `curl` against `entry_by_path/content/?path=version.json`, and test both matching and mismatched Android APKs.
4. Rollback: if anything misbehaves, moving the CCD `live` badge back to a previous release without `version.json` fails open cleanly and requires no client rebuild.
