# Tasks

Specs: `specs/player-account-deletion/spec.md`, `specs/account-view/spec.md`. How and why: `design.md` (Audit table, Decisions 1–7). Issue: **DeMoZ/Chang#135**.

Paths below are relative to the worktree `/Users/roman/orca/workspaces/Chang/issue-135-delete-account-error`. `<scratch>` is the session scratchpad. Never pass `-nographics` to Unity. Before any Unity batch run, make sure no Editor has this worktree open (`unity status`); an Editor open on another worktree is fine. Code style: no code comments or XML docs in new code, no blank-line or whitespace noise.

## 1. Submodule: confirm status label, Signed-state routing, and response formatting

- [ ] 1.1 Initialize submodules in this worktree (`git submodule update --init Assets/DMZ.Legacy.LoginScreen` and `Assets/Project/Scripts/Utilities/ChangExternal` if needed for Unity compilation). Inside `Assets/DMZ.Legacy.LoginScreen`, fetch `origin`, confirm `origin/main` is at `0cb3565` (or report newer commits first), and create a feature branch `delete-account-error-ui` from `origin/main`. Verify: `git status -sb` inside `Assets/DMZ.Legacy.LoginScreen` shows `## delete-account-error-ui` with a clean tree.
- [ ] 1.2 In `Assets/DMZ.Legacy.LoginScreen/LogInEnums.cs`, append `DeleteFailed` at the end of `ResponseType`. In `Assets/DMZ.Legacy.LoginScreen/LogInController.cs` (`DeleteAccountAsync` catch block), invoke `_model.OnLoginRespond?.Invoke(ResponseType.DeleteFailed);` instead of `ResponseType.Error`. Verify: `git diff` in the submodule shows only the new enum member and the single `DeleteAccountAsync` catch line.
- [ ] 1.3 In `Assets/DMZ.Legacy.LoginScreen/LogInView.cs`:
  - Add `[SerializeField] private TMP_Text _confirmStatusLbl;` under `[Header("Logged State")]`.
  - Add `private Func<ResponseType, string> _formatResponse;` and update `Init` to `public void Init(LogInModel model, Func<ResponseType, string> formatResponse = null)` storing `_formatResponse = formatResponse`.
  - Update `SetStatus(string text)` and `SetOptionalStatus(TMP_Text label, bool isActiveState, string text)` so `SelectLoginType` targets `_selectStatusLbl`, `Signed` with `_confirmContent != null && _confirmContent.activeSelf` targets `_confirmStatusLbl` only, and `Signed` with `_confirmContent` inactive and `_guestContent != null && _guestContent.activeSelf` targets `_guestStatusLbl` only (`_statusLbl` remains updated as before).
  - Call `ClearStatus()` in `EnableConfirmContent(bool isEnable)`, in `_sureBtn.onClick` before `_model.OnDeleteClick?.Invoke()`, and in `_guestBtn.onClick` before `_model.OnAuthenticationTypeClick?.Invoke(AuthenticationType.Guest)`.
  - Update `OnSignUpRespond(ResponseType responseType)` to clear on `ResponseType.None`, format via `_formatResponse?.Invoke(responseType)` with readable English fallbacks (`DeleteFailed` → `"Couldn’t delete account. Please try again."`, `Error` → `"Something went wrong. Please try again."`, `ExistsAlready` → `"This name is already taken."`, `InvalidPassword` → `"Invalid name or password."`, `Success` → `"Success"`), and apply `_invalidInputTextColor` on `ExistsAlready`.
  - Update `Assets/DMZ.Legacy.LoginScreen/README.md` with a brief note on `_confirmStatusLbl` and the optional `formatResponse` delegate in `LogInView.Init`.
  Verify: `git diff --stat` inside `Assets/DMZ.Legacy.LoginScreen` lists only `LogInEnums.cs`, `LogInController.cs`, `LogInView.cs`, and `README.md`.

## 2. Chang: localization formatter, LoginView builder, and regenerated prefab

- [ ] 2.1 In `Assets/Project/Scripts/Game/Installers/ProjectInstaller.cs`, pass `FormatLoginResponse` to `logInView.Init(loginModel, FormatLoginResponse)` inside `BindLogin()` and add `private static string FormatLoginResponse(ResponseType responseType)` mapping `DeleteFailed`, `Error`, `ExistsAlready`, `InvalidPassword`, and `Success` via `LocalizationService.Localize(key, fallback)` (`Login.DeleteFailed` → `"Couldn’t delete account. Check your connection and try again."`, `Login.Error` → `"Something went wrong. Please try again."`, `Login.ExistsAlready` → `"This name is already taken."`, `Login.InvalidPassword` → `"Invalid name or password."`, `Login.Success` → `"Success"`). Verify: `git diff -- Assets/Project/Scripts/Game/Installers/ProjectInstaller.cs` touches only `BindLogin` and the new helper.
- [ ] 2.2 In `Assets/Project/Scripts/Editor/DesignSystem/DesignViewsBuilder.Login.cs` (`BuildLogin`):
  - Add `ContentSizeFitter` (`horizontalFit = Unconstrained`, `verticalFit = PreferredSize`) to `confirm`.
  - Create `var confirmStatus = Hint(confirm, "ConfirmStatusLbl");` with `alignment = TextAlignmentOptions.Left`, `textWrappingMode = TextWrappingModes.Normal`, `color = PenpotDocument.ParseColor("#e04f4a")`, `LayoutElement` (`minWidth = 0f`, `preferredWidth = 0f`, `flexibleWidth = 1f`), placed at sibling index `Q(confirm, "Buttons").GetSiblingIndex()`, and initially hidden (`Hide(confirmStatus.transform)`).
  - Tint `selectStatus.color` and `guestStatus.color` with `PenpotDocument.ParseColor("#e04f4a")`.
  - Add `("_confirmStatusLbl", confirmStatus)` to `Set(view, ...)`.
  Verify: `git diff -- Assets/Project/Scripts/Editor/DesignSystem/DesignViewsBuilder.Login.cs` matches these additions with no unrelated changes.
- [ ] 2.3 Rebuild views in batch (no network, no Penpot import): `/Applications/Unity/Hub/Editor/6000.3.12f1/Unity.app/Contents/MacOS/Unity -batchmode -quit -projectPath /Users/roman/orca/workspaces/Chang/issue-135-delete-account-error -executeMethod Chang.Editor.DesignSystem.DesignViewsBuilder.BuildAll -logFile <scratch>/build-views.log`. Inspect `git status --short`; keep `Assets/Project/UI/Views/LoginView.prefab` and restore any unrelated drift (other view prefabs, TMP font assets, `ProjectSettings/`). Verify: the log contains `[DesignViewsBuilder] [BuildAll] Views built in Assets/Project/UI/Views`, exit code 0, no `error CS` or `Exception`, and `grep -n "_confirmStatusLbl" Assets/Project/UI/Views/LoginView.prefab` shows a non-zero `fileID`.
- [ ] 2.4 Update `Docs/save-and-auth.md` (`Account deletion`: document that failed deletion displays a localized error on the delete confirmation dialog for guests and named accounts, and that `ProjectInstaller` supplies a `LocalizationService`-backed formatter to `LogInView.Init`) and `Docs/ui-design-system.md` (`Login`: server status messages are localized via `LocalizationService` with English fallbacks while input validation hints stay in the submodule; `Confirm` includes `ConfirmStatusLbl` and a vertical `ContentSizeFitter`; `Tests`: mention `LoginViewStatusTests` alongside `LoginViewPrefabTests`). Verify: both docs match the implemented behavior and are in English.

## 3. Automated EditMode tests (prefab structure + runtime Signed-state routing)

- [ ] 3.1 Update `Assets/Project/Tests/EditMode/Chang.Tests.EditMode.asmdef` to include `"Unity.TextMeshPro"` in `"references"`. Verify: `python3 -c "import json,sys; json.load(open(sys.argv[1]))" Assets/Project/Tests/EditMode/Chang.Tests.EditMode.asmdef` exits 0.
- [ ] 3.2 Extend `Assets/Project/Tests/EditMode/LoginViewPrefabTests.cs` with tests verifying:
  - `_confirmStatusLbl` (`TMP_Text`) is wired, is a direct child of `_confirmContent`, starts inactive (`!activeSelf`), has `textWrappingMode == TextWrappingModes.Normal`, has `LayoutElement` with `flexibleWidth > 0`, sits immediately before `Buttons` in sibling order, and uses error color (`#e04f4a`).
  - `_confirmContent` has `ContentSizeFitter` with `verticalFit == ContentSizeFitter.FitMode.PreferredSize`.
  Verify: file compiles cleanly in 3.4.
- [ ] 3.3 Create `Assets/Project/Tests/EditMode/LoginViewStatusTests.cs` (no comments), instantiating `LoginView.prefab` in `[SetUp]` and destroying it in `[TearDown]`, creating `LogInModel` and calling `LogInView.Init` via reflection on `LogInView`'s assembly, with tests covering:
  - Named account delete failure (`Signed`, `isGuest = false`, open Confirm via `_deleteBtn`, raise `DeleteFailed`) → `_confirmStatusLbl` active with formatted delete error, `_confirmContent` active, `_guestStatusLbl` inactive.
  - Guest delete failure (`Signed`, `isGuest = true`, open Confirm, raise `DeleteFailed`) → `_confirmStatusLbl` active with formatted delete error, `_guestStatusLbl` inactive and empty even after tapping `_notSureBtn` (no leak onto GuestCard).
  - Delete retry (`_sureBtn.onClick.Invoke()`) → clears `_confirmStatusLbl` (empty and inactive) and invokes `OnDeleteClick`.
  - Returning **Back** (`_notSureBtn.onClick.Invoke()`) → hides Confirm, clears `_confirmStatusLbl` and `_guestStatusLbl`, and re-opening Confirm starts clean.
  - Guest provider failure (`Signed`, `isGuest = true`, Confirm closed, raise `Error`) → `_guestStatusLbl` active with formatted generic error, `_confirmStatusLbl` inactive; opening Confirm via `_deleteBtn` clears `_guestStatusLbl`.
  - Default null formatter (`Init(model)` with no formatter) → `DeleteFailed` and `Error` produce readable non-empty English strings (never `"Some Error"`).
  - Non-Signed states (`SelectLoginType` → `_selectStatusLbl` only; `LogIn`/`SignUp` → `_statusLbl` only, optional labels inactive).
  Verify: file compiles cleanly in 3.4.
- [ ] 3.4 Run EditMode tests in batch: `unity test /Users/roman/orca/workspaces/Chang/issue-135-delete-account-error --mode EditMode -o <scratch>/editmode.xml` (fallback: `/Applications/Unity/Hub/Editor/6000.3.12f1/Unity.app/Contents/MacOS/Unity -batchmode -projectPath /Users/roman/orca/workspaces/Chang/issue-135-delete-account-error -runTests -testPlatform EditMode -testResults <scratch>/editmode.xml -logFile <scratch>/editmode.log`). Verify: all tests in `LoginViewPrefabTests`, `LoginViewStatusTests`, `DynamicFontAssetTests`, and `AppEnvironmentTests` pass (`failed="0"` in XML).

## 4. Localization rows for Google Sheets (owner step — do not edit `Lobby.csv` by hand)

- [ ] 4.1 Deliver the 4 `Lobby` sheet rows below to Roman so he can paste them into the `Lobby` tab of the Google Sheet and run **Download Sheets** (optional before merge since English fallbacks are built into `ProjectInstaller.FormatLoginResponse`; required for non-English translations):

  ```csv
  Login.DeleteFailed,Couldn’t delete account. Check your connection and try again.,Не удалось удалить аккаунт. Проверьте соединение и попробуйте снова.,Konto konnte nicht gelöscht werden. Prüfe deine Verbindung und versuche es erneut.,Impossible de supprimer le compte. Vérifiez votre connexion et réessayez.,无法删除账户。请检查网络连接后重试。,無法刪除帳戶。請檢查網路連線後重試。,Tidak dapat memadam akaun. Semak sambungan anda dan cuba lagi.,Tidak dapat menghapus akun. Periksa koneksi Anda dan coba lagi.,계정을 삭제할 수 없습니다. 연결을 확인하고 다시 시도해 주세요.,アカウントを削除できませんでした。接続を確認してもう一度お試しください。,ບໍ່ສາມາດລຶບບັນຊີໄດ້. ກະລຸນາກວດສອບການເຊື່ອມຕໍ່ແລ້ວລອງໃໝ່.,Không thể xóa tài khoản. Hãy kiểm tra kết nối và thử lại.
  Login.Error,Something went wrong. Please try again.,Что-то пошло не так. Попробуйте снова.,Etwas ist schiefgelaufen. Bitte versuche es erneut.,Une erreur s’est produite. Veuillez réessayer.,出错了，请重试。,發生錯誤，請重試。,Sesuatu tidak kena. Sila cuba lagi.,Terjadi kesalahan. Silakan coba lagi.,문제가 발생했습니다. 다시 시도해 주세요.,エラーが発生しました。もう一度お試しください。,ເກີດຂໍ້ຜິດພາດ. ກະລຸນາລອງໃໝ່.,Đã xảy ra lỗi. Vui lòng thử lại.
  Login.ExistsAlready,This name is already taken.,Это имя уже занято.,Dieser Name ist bereits vergeben.,Ce nom est déjà pris.,该名称已被使用。,此名稱已被使用。,Nama ini sudah digunakan.,Nama ini sudah dipakai.,이미 사용 중인 이름입니다.,この名前はすでに使われています。,ຊື່ນີ້ຖືກໃຊ້ແລ້ວ.,Tên này đã được sử dụng.
  Login.InvalidPassword,Invalid name or password.,Неверное имя или пароль.,Ungültiger Name oder ungültiges Passwort.,Nom ou mot de passe incorrect.,名称或密码不正确。,名稱或密碼不正確。,Nama atau kata laluan tidak sah.,Nama atau kata sandi salah.,이름 또는 비밀번호가 올바르지 않습니다.,名前またはパスワードが正しくありません。,ຊື່ ຫຼື ລະຫັດຜ່ານບໍ່ຖືກຕ້ອງ.,Tên hoặc mật khẩu không đúng.
  ```

  Verify: if Roman syncs the sheet in this branch, `Assets/Resources/Localization/Lobby.csv` contains the 4 new keys (via **Download Sheets**, never hand-edited) and non-English UI language displays the translated string in tasks 5–6; if deferred, note it in the PR and verify the English fallback.

## 5. Editor verification

Open this worktree in the Unity Editor (`unity open /Users/roman/orca/workspaces/Chang/issue-135-delete-account-error`), start Play mode from `Assets/Project/Scenes/Bootstrap.unity`, environment `dev`. Ask Roman before changing shared Editor PlayerPrefs accounts.

- [ ] 5.1 Named account offline Delete failure: sign in with a test named account on `dev`, open **Profile → Log out → Delete account**, disconnect network, tap **Delete**. Verify: loading blocker clears, the "Delete account?" dialog stays open, expands cleanly without clipping or overlapping buttons, shows the readable (localized if sheet synced, else English) error in red between Body and Buttons, console logs `DeleteAccountAsync, Failed to delete account`, and tapping **Back** → **X** keeps the player signed in with progress intact. Re-opening **Delete account** shows no leftover error.
- [ ] 5.2 Guest offline Delete failure & retry: as a guest on `dev`, open **Profile → Log out → Delete account**, disconnect network, tap **Delete**. Verify: error appears on the Confirm dialog; tapping **Back** clears the error and does NOT show it on `GuestCard`; tapping **Delete account** → **Delete** again clears the error while loading and re-shows it on failure. Reconnect network and confirm retry works (on a throwaway guest only, with Roman's OK).
- [ ] 5.3 Non-English localization check (if Roman synced `Lobby.csv` in 4.1): switch Profile interface language to Russian (or another non-English language), repeat offline Delete failure. Verify: the Confirm dialog shows the translated Russian error with no missing glyphs or layout overflow.

## 6. Local WebGL build & staging deploy verification

No Addressables/CCD content release is needed (`LoginView.prefab` is in built-in `Bootstrap.unity`).

- [ ] 6.1 Build WebGL locally (**Chang → Build → WebGL Release**), serve `Builds/WebGL/Chang` locally with `npx wrangler pages dev Builds/WebGL/Chang --port <free port>` (environment `dev`), and test in Orca's browser on desktop and mobile (`iPhone 12` viewport): open **Profile → Log out → Delete account**, toggle browser offline (DevTools / network offline), tap **Delete**. Verify: the Confirm dialog expands cleanly on both desktop and phone (~375 px) with readable wrapped error text and unobstructed **Back** / **Delete** buttons; tapping **Back** and **X** returns cleanly to Profile with account intact. Capture screenshots in `<scratch>` and stop the dev server afterwards.
- [ ] 6.2 Deploy checks (Roman runs deploys as command blocks): ask Roman whether to bump `bundleVersion` first; give him `npx wrangler pages deploy Builds/WebGL/Chang --project-name kruchaang --branch dev` and verify offline Delete error on `https://dev.kruchaang.win/` (desktop and phone), then give him `npx wrangler pages deploy Builds/WebGL/Chang --project-name kruchaang --branch staging` and verify on `https://staging.kruchaang.win/` (desktop and phone) for both named account and guest (including checking guest Google link failure error if triggered, and confirming **Back** and **X** work cleanly).

## 7. Submodule PR and main-repo pointer

- [ ] 7.1 Commit the changes in `Assets/DMZ.Legacy.LoginScreen` on branch `delete-account-error-ui` (English message, no AI attribution; if the global `pre-commit` hook refuses because the submodule has no `openspec/`, stop and give Roman the one-line commit command block — never bypass the hook), push to `origin`, and open a PR in `DeMoZ/DMZ.Legacy.LoginScreen` (`gh pr create --repo DeMoZ/DMZ.Legacy.LoginScreen --base main`). After Roman merges the submodule PR, checkout the merged `origin/main` commit inside `Assets/DMZ.Legacy.LoginScreen` and stage the updated submodule pointer (`git add Assets/DMZ.Legacy.LoginScreen`) in Chang. Verify: `git diff --cached --submodule` in Chang points cleanly to the merged commit on `DeMoZ/DMZ.Legacy.LoginScreen` `main`, and `git status` inside the submodule is clean.

## Workflow follow-up

- Fresh review agent audits the full diff (submodule + Chang + tests + docs) against `specs/player-account-deletion/spec.md` and `specs/account-view/spec.md`; fix findings and re-review until clean (max 3 rounds).
- Verify `DynamicFontAssetTests` passes and no dirty TMP font assets or unrelated view drift are staged (`git diff --cached --stat`).
- Run `/opsx:archive` in a separate session, commit, push `DeMoZ/issue-135-delete-account-error`, and open the Chang PR referencing `Fixes #135` and linking the merged `DeMoZ/DMZ.Legacy.LoginScreen` PR.
- Production deploy (`--branch main`) and PR merge to `main` are Roman's steps.
