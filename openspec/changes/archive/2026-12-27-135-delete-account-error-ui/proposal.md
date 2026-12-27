# Proposal

## Why

In **DeMoZ/Chang#135**, when a player confirms **Delete account** and the request fails (for example, offline with `CloudSaveException: Cloud Save service is currently unavailable`), the "Delete account?" confirmation dialog remains open with no visible error message. `LogInController.DeleteAccountAsync` raises `ResponseType.Error`, which `LogInView.SetStatus` writes to `_statusLbl` (inactive in `Signed` state), `_selectStatusLbl` (`SelectLoginType` only), and `_guestStatusLbl` (inside `_guestContent`, which is inactive both for named accounts and while the delete confirmation dialog is open for guests). Players are left thinking the **Delete** button is broken, and signed-state error strings are also unlocalized (`"Some Error"`).

## What Changes

- **Submodule `Assets/DMZ.Legacy.LoginScreen`**:
  - Add `ResponseType.DeleteFailed` (at the end of the enum) and invoke it in `LogInController.DeleteAccountAsync` when account deletion fails.
  - Add an optional `_confirmStatusLbl` (`TMP_Text`) field to `LogInView`, route `Signed`-state status messages to the active sub-view (`_confirmStatusLbl` when the delete confirmation card is open; `_guestStatusLbl` only when the guest card is active and confirmation is closed), and never leak delete errors onto `_guestStatusLbl`.
  - Clear status messages when toggling between the Account/Guest cards and the delete confirmation dialog (`EnableConfirmContent`), and before retrying Delete (`_sureBtn`) or Guest sign-in (`_guestBtn`).
  - Add an optional `Func<ResponseType, string> formatResponse = null` parameter to `LogInView.Init` so host apps can localize status messages without coupling the submodule to any localization library, and replace the hardcoded fallback `"Some Error"` with readable English copy.
- **Chang (`DesignViewsBuilder`, `LoginView.prefab`, `ProjectInstaller`)**:
  - Update `DesignViewsBuilder.BuildLogin` to add a `ConfirmStatusLbl` inside `Confirm` (between `Body` and `Buttons`, wrapped full-width, tinted with the design error color `Coral · wrong`, initially hidden), add a vertical `ContentSizeFitter` (`PreferredSize`) to `Confirm` so the card expands upward without overflowing its 247 px height when an error appears, wire `_confirmStatusLbl`, and tint the optional error labels (`_confirmStatusLbl`, `_guestStatusLbl`, `_selectStatusLbl`) with `Coral · wrong`.
  - Rebuild `Assets/Project/UI/Views/LoginView.prefab` (keeping only `LoginView.prefab`).
  - Pass a `LocalizationService.Localize`-backed response formatter from `ProjectInstaller.BindLogin` to `LogInView.Init` for `Login.DeleteFailed`, `Login.Error`, `Login.ExistsAlready`, `Login.InvalidPassword`, and `Login.Success` (with readable English fallbacks until the rows are added to the `Lobby` Google Sheet).
- **Localization (Google Sheets, no manual CSV edits)**:
  - Provide the exact `Lobby` sheet rows (`Login.DeleteFailed`, `Login.Error`, `Login.ExistsAlready`, `Login.InvalidPassword`) across all 13 language columns for Roman to paste into Google Sheets and sync with **Download Sheets**.
- **Tests & Docs**:
  - Extend `Assets/Project/Tests/EditMode/LoginViewPrefabTests.cs` to verify `_confirmStatusLbl` wiring/layout and `ContentSizeFitter` on `_confirmContent`.
  - Add `Assets/Project/Tests/EditMode/LoginViewStatusTests.cs` covering all `Signed`-state error paths (named account delete failure, guest delete failure without leaking to `_guestStatusLbl`, retry clearing error, Back clearing error, guest provider link/switch error on `_guestStatusLbl`, formatter localization, and default fallback).
  - Update `Docs/save-and-auth.md` and `Docs/ui-design-system.md`.

## Capabilities

### New Capabilities
<!-- None — this change refines existing account-deletion and account-view capabilities. -->

### Modified Capabilities
- `player-account-deletion`: Require failed account deletion to show a readable, localized error directly on the delete confirmation dialog for both named accounts and guests, keep the dialog interactive for retry or Back, and never leak the error onto the guest card.
- `account-view`: Require all `Signed`-state errors routed through `LogInView` to appear on the currently active card (`_confirmStatusLbl` on the delete confirmation dialog, `_guestStatusLbl` on the guest card), clear status when switching cards or retrying, use localized readable copy, and expand the confirmation card cleanly without clipping or overlapping buttons.

## Impact

- **Submodule (`DeMoZ/DMZ.Legacy.LoginScreen`)**: `LogInEnums.cs`, `LogInController.cs`, `LogInView.cs`, `README.md` (requires a feature branch + PR in `DeMoZ/DMZ.Legacy.LoginScreen` and pinning the new commit in Chang).
- **Chang code & assets**: `Assets/Project/Scripts/Game/Installers/ProjectInstaller.cs`, `Assets/Project/Scripts/Editor/DesignSystem/DesignViewsBuilder.Login.cs`, `Assets/Project/UI/Views/LoginView.prefab`, `Assets/Project/Tests/EditMode/Chang.Tests.EditMode.asmdef`, `Assets/Project/Tests/EditMode/LoginViewPrefabTests.cs`, `Assets/Project/Tests/EditMode/LoginViewStatusTests.cs`.
- **Docs**: `Docs/save-and-auth.md`, `Docs/ui-design-system.md`.
- **Deployment**: `LoginView.prefab` lives in `Bootstrap.unity` (built-in scene, not Addressables/CCD), so the fix ships with a client build (WebGL dev → staging → prod; Android APK). No Penpot download or re-import is required.

## Out of Scope

- Changing Penpot source designs (`AccountCard / Confirm`) or `PenpotUiBuilder.cs` (status labels on `LoginView` are built in `DesignViewsBuilder.Login.cs`, matching `SelectStatusLbl`, `StatusLbl`, and `GuestStatusLbl`).
- Editing `Assets/Resources/Localization/Lobby.csv` by hand (rows are delivered for Google Sheets and synced via **Download Sheets**).
- Localizing client-side username/password validation hints (`Min`, `A-Z`, `1-9`, `@#$`) in `LogInView`.
- Changing `IsGuestAsync()` offline fallback behavior (when a guest opens the account view offline, `GetPlayerInfoAsync` fails and hides `GuestCard`; delete confirmation still works and shows the error on `Confirm`).
- Adding network-error differentiation inside `LogInController` (the submodule has no Cloud Save dependency and keeps `BeforeAccountDelete` opaque).
- Shipping a production deploy or merging PRs automatically.
