# Design

## Context

Motivation: see `proposal.md` → Why (DeMoZ/Chang#135). Requirements: `specs/player-account-deletion/spec.md`, `specs/account-view/spec.md`.

The login and account views follow the project's Controller + View pattern (`Docs/architecture.md`): `LogInController` and `LogInView` live in the standalone git submodule `Assets/DMZ.Legacy.LoginScreen` (`DeMoZ/DMZ.Legacy.LoginScreen`), wired in `ProjectInstaller.BindLogin()` (`Assets/Project/Scripts/Game/Installers/ProjectInstaller.cs`). `Assets/Project/UI/Views/LoginView.prefab` is generated from imported Penpot components by `DesignViewsBuilder.BuildLogin()` (`Assets/Project/Scripts/Editor/DesignSystem/DesignViewsBuilder.Login.cs`) and placed directly in `Bootstrap.unity` (built-in scene, not Addressables/CCD).

### Complete audit of `SetStatus` / `OnLoginRespond` paths

Every `LogInController` call to `_model.OnLoginRespond` and its visibility in `LogInView` today:

| State / Sub-view | Trigger | `LogInController` path | Current `LogInView` behavior | Status after fix |
|---|---|---|---|---|
| `SelectLoginType` | Guest button | `SignInAsync` → `TryRequestAsync` → `Error` | Shown on `_selectStatusLbl` (`"Some Error"`, stale text not cleared on retry click) | Cleared on click; localized `Login.Error` in `Coral · wrong` on `_selectStatusLbl` |
| `SelectLoginType` | Provider button (Google) | `OnProviderClick` / `SignInWithProviderAsync` / `TryRequestCredentialAsync` → `Error` | Cleared on click; shown on `_selectStatusLbl` (`"Some Error"`) | Localized `Login.Error` in `Coral · wrong` on `_selectStatusLbl` |
| `LogIn` / `SignUp` (normal or guest upgrade) | Log in / Sign up | `SignInAsync`, `AddUsernamePasswordAsync`, `SwitchToAccountAsync` (`BeforeAccountSwitch` or `SignInWithUsernamePasswordAsync`) → `ExistsAlready` / `InvalidPassword` / `Error` | Shown on `_statusLbl` (unlocalized English) | Localized via `formatResponse` on `_statusLbl` |
| **`Signed` + Guest card** (`_guestContent` active, `_confirmContent` inactive) | Guest provider button (Google) | `OnProviderClick` (unsupported), `TryRequestCredentialAsync`, `LinkProviderToGuestAsync`, `SwitchToAccountAsync` (after `AccountAlreadyLinked`, `BeforeAccountSwitch` or `provider.SignInAsync`) → `Error` | Cleared on click; shown on `_guestStatusLbl` (`"Some Error"`, `Ink 2` color); NOT cleared when opening Confirm | Localized `Login.Error` in `Coral · wrong` on `_guestStatusLbl`; cleared when opening Confirm |
| **`Signed` + Delete confirm** (`_confirmContent` active, `_logoutContent` & `_guestContent` inactive) | **Delete** (`_sureBtn`) | `DeleteAccountAsync` (`BeforeAccountDelete` cloud erase OR `AuthenticationService.Instance.DeleteAccountAsync`) → `Error` | **BROKEN (#135):** `_statusLbl` is in inactive `_logInState`; `_selectStatusLbl` is hidden (`state != SelectLoginType`); `_guestStatusLbl` is set inside inactive `_guestContent`! Named accounts see nothing; guests see nothing on Confirm and get a leaked `"Some Error"` on GuestCard after tapping **Back** | Raises `ResponseType.DeleteFailed`; cleared on retry click; shown localized (`Login.DeleteFailed`) in `Coral · wrong` on `_confirmStatusLbl` inside `Confirm`; `_guestStatusLbl` stays empty/hidden; cleared on **Back** |
| `Signed` + Account card (`_logoutContent` active) | **Log out**, **Close (X)** | Synchronous local calls (`SignOut(true)`, `OnCloseClick`); no `OnLoginRespond` | N/A | N/A |
| `Signed` entry (`LogOutAsync`) | Open Profile → Log out | `IsGuestAsync()` catches `GetPlayerInfoAsync` failure offline, logs warning, returns `false` (hides `GuestCard`) | Does not call `OnLoginRespond`; offline guest opens Account card without GuestCard, then Confirm → Delete still fails | Works seamlessly because `_confirmStatusLbl` is on `Confirm`, independent of `GuestCard` |

Note: `ResponseType.Success` and `ResponseType.None` are never raised by `LogInController`, so all three optional status labels (`_selectStatusLbl`, `_guestStatusLbl`, `_confirmStatusLbl`) only ever render error messages.

### Layout evidence on `AccountCard/Confirm.prefab`

Inspecting `Assets/Project/UI/Components/AccountCard/Confirm.prefab` (variant of `AccountCard/Default.prefab`) and `DesignViewsBuilder.Login.cs`:

- `Confirm` has a `VerticalLayoutGroup`: `padding = (L:24, R:24, T:28, B:24)`, `spacing = 16`, `childControlWidth = true`, `childControlHeight = true`, **`childForceExpandWidth = false`**, `childForceExpandHeight = false`.
- Its active layout children are `Title` (39 px), `Body` (60 px, `LayoutElement`: `minWidth=0, preferredWidth=0, flexibleWidth=1`), and `Buttons` (64 px). Total height: `28 + 39 + 16 + 60 + 16 + 64 + 24 = 247` px — identical to `DesignSize(Confirm)` (`480 × 247`).
- `BottomCard(...)` fixes `sizeDelta = (480, 247)` with **no `ContentSizeFitter`** and anchors `Confirm` at bottom center (`anchorMin = anchorMax = pivot = (0.5, 0)`, `anchoredPosition = (0, 24)`).
- Therefore, adding a visible status label inside `Confirm` requires **two** layout additions in `DesignViewsBuilder.BuildLogin`:
  1. `ContentSizeFitter` (`verticalFit = PreferredSize`, `horizontalFit = Unconstrained`) on `Confirm` — matching `Card(...)` used for `LogInState` and `GuestCard`. Because `pivot.y = 0`, `Confirm` stays 247 px when `ConfirmStatusLbl` is inactive and grows upward cleanly when an error is shown (`#bg` and `#shadow` have `ignoreLayout = true` and stretch anchors `(0,0)–(1,1)`).
  2. `LayoutElement` with `minWidth = 0, preferredWidth = 0, flexibleWidth = 1` on `ConfirmStatusLbl` (matching `Body`) — required because `Confirm`'s `VerticalLayoutGroup` has `childForceExpandWidth = false`, so without `flexibleWidth = 1` a wrapping `TMP_Text` would expand past 480 px instead of wrapping within 432 px.

### Submodule state (`Assets/DMZ.Legacy.LoginScreen`)

- Chang pins commit `d999d5f` ("Add hooks before and after account deletion").
- `origin/main` in `DeMoZ/DMZ.Legacy.LoginScreen` is at `0cb3565` ("Merge pull request #3 from DeMoZ/privacy-policy-page"), which already merges `d999d5f` on top of `4b3a85a`.
- A new feature branch in `DeMoZ/DMZ.Legacy.LoginScreen` (e.g. `delete-account-error-ui`) branches cleanly from `origin/main` (`0cb3565`) with zero conflicts.
- Note: in this new worktree, submodules are not initialized yet (`git submodule status` shows `-` prefix). During `apply`, initialize `Assets/DMZ.Legacy.LoginScreen` (and `Assets/Project/Scripts/Utilities/ChangExternal` if needed by Unity builds).

## Goals / Non-Goals

**Goals:**
- Make failed **Delete account** errors immediately visible, readable, and localized on the delete confirmation dialog for both guests and named accounts.
- Fix all `Signed`-state `SetStatus` routing and stale-error leaks across `Confirm` and `GuestCard`.
- Keep `DMZ.Legacy.LoginScreen` decoupled from Chang and SimpleLocalization.
- Cover both prefab structure and runtime status routing with fast EditMode tests.

**Non-Goals:**
- Redesigning `AccountCard/Confirm` in Penpot or changing `PenpotUiBuilder.cs`.
- Editing `Assets/Resources/Localization/Lobby.csv` by hand.
- Localizing client-side input validation hints (`Min`, `A-Z`, etc.).
- Changing `ErrorHandler` popups or Cloud Save retry behavior.

## Decisions

### 1. Show Delete errors on the Confirm dialog (`_confirmStatusLbl`), not on the Account card
- **Choice**: Keep the delete confirmation dialog open on failure and show the error on a new optional `_confirmStatusLbl` inside `_confirmContent`, between `Body` and `Buttons`.
- **Rationale**:
  - Matches the existing `account-view` spec scenario (*"X after a failed deletion with erased cloud data"*: *"deleting the account failed and the error is shown, and the player goes Back to the Account card and clicks its X"*).
  - Keeps **Delete** one tap away to retry and **Back** one tap away to dismiss.
  - Works identically for named accounts, online guests, and offline guests (whose `IsGuestAsync()` returned `false` and hid `GuestCard`).
  - Avoids colliding with `GuestCard`, which sits directly above `AccountCard/Default` at a fixed offset (`24 + DesignSize(Default).y + 12`).
- **Alternative rejected**: Closing `Confirm` and showing the error on `AccountCard/Default` — forces two taps to retry, conflicts with the existing spec scenario, and would push `Account` into `GuestCard`.
- **Alternative rejected**: Using Chang's `ErrorHandler` popup — splits delete errors away from `LogInView`'s status pattern and requires coupling `LogInController` or `AuthorizationService` to `ErrorHandler` while `LoginView` already overlays the screen.

### 2. Submodule boundary: `ResponseType.DeleteFailed` + optional `formatResponse` delegate in `LogInView.Init`
- **Choice**:
  - In `LogInEnums.cs`: append `DeleteFailed` at the end of `ResponseType` (preserving existing enum values; `ResponseType` is not serialized anywhere).
  - In `LogInController.DeleteAccountAsync`: invoke `_model.OnLoginRespond?.Invoke(ResponseType.DeleteFailed)`.
  - In `LogInView.Init`: change signature to `public void Init(LogInModel model, Func<ResponseType, string> formatResponse = null)` (default `null` keeps full source compatibility for any other consumer of `DMZ.Legacy.LoginScreen`).
  - When `_formatResponse != null`, `LogInView` calls `_formatResponse(responseType)` for non-`None` responses; otherwise it falls back to readable English defaults (`"Couldn't delete account. Please try again."` for `DeleteFailed`, `"Something went wrong. Please try again."` for `Error` — replacing `"Some Error"`).
  - In Chang's `ProjectInstaller.BindLogin()`: pass `FormatLoginResponse`, which maps each `ResponseType` via `LocalizationService.Localize(key, fallback)`:
    - `ResponseType.DeleteFailed` → `("Login.DeleteFailed", "Couldn't delete account. Check your connection and try again.")`
    - `ResponseType.Error` → `("Login.Error", "Something went wrong. Please try again.")`
    - `ResponseType.ExistsAlready` → `("Login.ExistsAlready", "Already exists")`
    - `ResponseType.InvalidPassword` → `("Login.InvalidPassword", "Invalid login or password")`
    - `ResponseType.Success` → `("Login.Success", "Success")`
- **Rationale**: Keeps `DMZ.Legacy.LoginScreen` completely free of Chang/SimpleLocalization references, evaluates the active language dynamically at error time (after `LocalizationService.Initialize` and `ApplyProfileLanguage`), and immediately displays clean English text even before the Google Sheet rows are downloaded.
- **Alternative rejected**: Adding `LocalizedTMPText` directly onto status labels — `LocalizedTMPText` binds a single static key on `OnEnable`, whereas status labels dynamically switch between empty and multiple response types.
- **Alternative rejected**: Reusing `ResponseType.Error` without `DeleteFailed` — would force generic wording on the delete dialog or hacky view-state branching inside the formatter.

### 3. Explicit sub-view routing and status clearing in `LogInView`
- **Choice**:
  - Add `[SerializeField] private TMP_Text _confirmStatusLbl;` under `[Header("Logged State")]` in `LogInView`.
  - Update `SetStatus(string text)` and `SetOptionalStatus(TMP_Text label, bool isActiveState, string text)`:
    - `isSigned = _model != null && _model.CurrentLoginViewState == LoginViewState.Signed`
    - `isConfirm = isSigned && _confirmContent != null && _confirmContent.activeSelf`
    - `isGuestCard = isSigned && !isConfirm && _guestContent != null && _guestContent.activeSelf`
    - Route to `_selectStatusLbl` when `SelectLoginType`, `_confirmStatusLbl` when `isConfirm`, `_guestStatusLbl` when `isGuestCard`, and `_statusLbl` as before.
  - Call `ClearStatus()` in:
    - `EnableConfirmContent(bool isEnable)` (clears any guest-card error when entering Confirm, and clears any delete error when tapping Back).
    - `_sureBtn.onClick` before `_model.OnDeleteClick?.Invoke()` (clears prior error on Delete retry).
    - `_guestBtn.onClick` before `_model.OnAuthenticationTypeClick?.Invoke(AuthenticationType.Guest)` (parity with provider buttons).
- **Rationale**: Eliminates both the missing-error bug and the guest-card error leak with minimal code in the class that already owns status routing.

### 4. View builder & styling (no Penpot change required)
- **Choice**: In `DesignViewsBuilder.BuildLogin`:
  - Add `ContentSizeFitter` (`verticalFit = PreferredSize`, `horizontalFit = Unconstrained`) to `confirm`.
  - Create `var confirmStatus = Hint(confirm, "ConfirmStatusLbl");` with:
    - `alignment = TextAlignmentOptions.Left` (matches `Title` and `Body` in `Confirm`),
    - `textWrappingMode = TextWrappingModes.Normal`,
    - `color = PenpotDocument.ParseColor("#e04f4a")` (`Coral · wrong`),
    - `LayoutElement` (`minWidth = 0f, preferredWidth = 0f, flexibleWidth = 1f`),
    - sibling index right before `Q(confirm, "Buttons")`,
    - initially hidden (`Hide(confirmStatus.transform)`).
  - Also tint `selectStatus` and `guestStatus` with `PenpotDocument.ParseColor("#e04f4a")` (`Coral · wrong`) for consistent error styling across all optional status labels.
  - Wire `("_confirmStatusLbl", confirmStatus)` in `Set(view, ...)`.
  - Rebuild via `DesignViewsBuilder.BuildAll` and keep only `Assets/Project/UI/Views/LoginView.prefab`.
- **Rationale**: Matches how `SelectStatusLbl`, `StatusLbl`, and `GuestStatusLbl` are already constructed in `DesignViewsBuilder.Login.cs`, requires no Penpot round-trip, and survives future Penpot re-imports cleanly.

### 5. Google Sheets rows (`Lobby` sheet)
Per `openspec/config.yaml` and `Docs/localization.md`, `Assets/Resources/Localization/Lobby.csv` is **not** edited by hand. The rows to paste into the `Lobby` sheet (13 columns: `Key,English,Russian,German,French,ChineseSimplified,ChineseTraditional,Malay,Indonesian,Korean,Japanese,Lao,Vietnamese`) are included in `tasks.md` for Roman to add and sync via **Download Sheets** (matching existing flat `Login.<Name>` naming):
- `Login.DeleteFailed`
- `Login.Error`
- `Login.ExistsAlready`
- `Login.InvalidPassword`

### 6. Automated EditMode tests
- Add `"Unity.TextMeshPro"` to `Assets/Project/Tests/EditMode/Chang.Tests.EditMode.asmdef` so tests can inspect `TMP_Text` properties directly.
- Extend `LoginViewPrefabTests.cs`:
  - Assert `_confirmStatusLbl` exists inside `_confirmContent`, is initially inactive, wraps text, has `LayoutElement.flexibleWidth > 0`, sits before `Buttons`, and uses error color.
  - Assert `_confirmContent` has `ContentSizeFitter` with `verticalFit == PreferredSize`.
- Add `LoginViewStatusTests.cs`:
  - Instantiates `LoginView.prefab` in EditMode (destroyed in `[TearDown]`), constructs `LogInModel` and invokes `LogInView.Init` via reflection on `LogInView`'s assembly (`Assembly-CSharp`), and tests all `Signed`-state and other-state status routing, retry/Back clearing, guest non-leak, formatter localization, and null-formatter fallback.

### 7. Documentation updates
- `Docs/save-and-auth.md` → `Account deletion`: document that failed deletion (before or after cloud erase) displays a localized error on the delete confirmation dialog for both named accounts and guests, and that `ProjectInstaller` supplies a `LocalizationService`-backed response formatter to `LogInView.Init`.
- `Docs/ui-design-system.md` → `Login` and `Tests`: update the note that server messages are now localized via `LocalizationService` (with English fallbacks until added to `Lobby`, while validation hints stay in the submodule), mention `ConfirmStatusLbl` + `ContentSizeFitter` on `Confirm`, and list `LoginViewStatusTests` alongside `LoginViewPrefabTests`.

## Risks / Trade-offs

- **[Global `pre-commit` hook blocks agent commits in `DMZ.Legacy.LoginScreen`]** → `DeMoZ/DMZ.Legacy.LoginScreen` has no `openspec/` directory, so the global hook rejects an agent's commit there. Never bypass the hook; if it refuses, give Roman the one-line commit/push command block (or let Roman commit in the submodule) and then pin the resulting commit in Chang.
- **[Worktree submodules are uninitialized]** → Run `git submodule update --init Assets/DMZ.Legacy.LoginScreen` (and `ChangExternal` if needed for builds) before editing or launching Unity in batch mode.
- **[`DesignViewsBuilder.BuildAll` may rewrite unrelated views or dynamic TMP font assets]** → Restore every changed file outside `Assets/Project/UI/Views/LoginView.prefab` and verify `DynamicFontAssetTests` passes.
- **[Google Sheet rows not added yet at merge time]** → `LocalizationService.Localize(key, fallback)` cleanly falls back to the English string until Roman pastes the rows into Google Sheets and runs **Download Sheets**, so shipping is never blocked by sheet sync.
- **[Forcing post-erase delete failure in manual testing]** → Offline failure (before cloud erase) is trivially reproduced by disconnecting network / DevTools Offline; post-erase failure (`AuthenticationService.Instance.DeleteAccountAsync` failing after `EraseAllAsync`) is covered by unit tests on `LogInView` and optional temporary local throw during Editor verification if Roman wants it.

## Migration Plan

1. Commit and PR submodule changes in `DeMoZ/DMZ.Legacy.LoginScreen` (branch from `origin/main` `0cb3565` → PR into `main`; Roman merges).
2. Pin the merged submodule commit in Chang on `DeMoZ/issue-135-delete-account-error`, along with `ProjectInstaller.cs`, `DesignViewsBuilder.Login.cs`, regenerated `LoginView.prefab`, tests, and docs.
3. Roman optionally pastes the 4 `Lobby` rows into Google Sheets and clicks **Download Sheets** (either in this PR or a follow-up content sync — English fallbacks work immediately either way).
4. Ship with the next client build: local WebGL check → `dev` deploy → `staging` deploy → production (`--branch main`, Roman's step). No CCD content build is required (`LoginView.prefab` is in `Bootstrap.unity`). Rollback: Cloudflare Pages rollback of the client deploy.
