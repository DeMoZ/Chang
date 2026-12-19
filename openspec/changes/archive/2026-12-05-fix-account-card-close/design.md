# Design

## Context

Motivation: see `proposal.md` → Why. Requirements: `specs/account-view/spec.md`.

The login screen follows the project's Controller + View pattern (`Docs/architecture.md`): `LogInView` (submodule `Assets/DMZ.Legacy.LoginScreen`) forwards clicks to `LogInModel`, `LogInController` reacts. `LoginView.prefab` is not edited by hand: `DesignViewsBuilder.BuildLogin` (`Assets/Project/Scripts/Editor/DesignSystem/DesignViewsBuilder.Login.cs`) builds it from the imported design components and assigns `LogInView`'s serialized fields (`Docs/ui-design-system.md` → Views).

### Root cause (evidence)

1. **The design moved Close out of the header.** In the cached Penpot export (`Design/chang-penpot.json` of the main checkout, page `3e030be0-…`), `Chang DS / AccountCard / Default` (`8eb02c6b-…-c20b9e5afb09`, flex column, 480×175) has the children `Close` (frame, `layoutItemAbsolute: true`, x 416 y 16 relative, 48×48, id `8eb02c6b-…-c20b9ecbcf2e`), `Buttons`, `Header`. `Header` contains only `Title`.

2. **The import kept the old header copy, disabled.** `Assets/Project/UI/Components/AccountCard/Default.prefab` has two nested instances of `IconButton/Close.prefab` (guid `5234c2b6…`), both with the same `DesignNode` id `…cbcf2e`:
   - PrefabInstance `7580844339870718955`, `m_TransformParent: 3847458069108438719` (= `Header`), with the modification `m_IsActive: 0` → the stale, **inactive** `Header/Close`;
   - PrefabInstance `3702669857165552718`, `m_TransformParent: 6925945095508315466` (= card root), active, `LayoutElement.m_IgnoreLayout: 1`, anchored (440, −40) top-left, 48×48, and the **last** child of the card root (`#shadow`, `#bg`, `Header`, `Buttons`, `Close`) → the X the player sees, drawn on top of everything in the card.
   `PenpotUiBuilder` (around line 220) disables instead of deleting a stale generated child when it is part of a prefab instance (`t.gameObject.SetActive(false)`), which is how the moved copy survived (`Docs/ui-design-system.md`: "shapes removed from the design are removed (or disabled inside nested prefabs)").

3. **The builder wires the stale copy.** `DesignViewsBuilder.Login.cs:123`: `var closeBtn = ButtonOn(Q(account, "Header|Close"));`. `Q` matches names exactly and also finds inactive children, so it returns the disabled header copy. `ButtonOn` → `GetOrAdd<Button>` returns the `Button` that the IconButton base (`IconButton/Sound.prefab`, Button `8480850438720074349`) already carries.
   In `LoginView.prefab`: `_closeBtn: {fileID: 4561972641969272076}` → a stripped Button with `m_CorrespondingSourceObject: {fileID: 6392677921985697868, guid: d68d1cd0…}` (AccountCard/Default). Computing the nested-prefab file id: `Close.prefab`'s Button = `4913924148185985482 XOR 8480850438720074349` = `3567919012391601063`; in `Default.prefab` that is `7580844339870718955 XOR 3567919012391601063` = **`6392677921985697868` → the Header (inactive) copy**. The visible copy's Button would be `3702669857165552718 XOR 3567919012391601063` = `207532743441051625`, which nothing references. `LoginView.prefab` and `Bootstrap.unity` have no override that re-activates `Header/Close`.

4. **Why it "highlights on hover" but `OnCloseClick` is never logged.** The visible X has its own `Button` from the IconButton base (`m_Transition: 1` ColorTint on `#bg`, root `Image` with `raycastTarget: 1`), so hover and press tint work. Its `onClick` has no persistent calls, and `LogInView.Init` adds the listener (`_closeBtn.onClick.AddListener(() => _model.OnCloseClick?.Invoke())`) to the other, inactive Button. `LogInController.OnCloseClick` is never reached.

   Ruled out: raycast overlap (the visible X is the last sibling of the card; `Header` has no Graphic, `Title` has `raycastTarget: 0`; the X reacts to hover, so raycasts reach it), `interactable`/`CanvasGroup` (base `m_Interactable: 1`, no CanvasGroup), a ScrollRect/drag handler on the card (none), WebGL input (the Editor has the same wiring; the bug is platform-independent — on WebGL it was only first noticed), listener ordering in `LogInView` (`RemoveAllListeners` only in `OnDestroy`), controller logic (`OnCloseClick` is subscribed in `InitializeUnityServiceAsync`, which `LogOutAsync` awaits before showing the view). Log out, Delete (`Buttons|LogOut`, `Buttons|Delete`) and the confirm card's Back/Delete work because those nodes were not moved in the design.

### Built into the player, not Addressables

`LoginView.prefab` (guid `02f3be03bfc8d42468a259fce9770054`) is referenced only by `Assets/Project/Scenes/Bootstrap.unity` (PrefabInstance `1989002936`), and `Bootstrap.unity` is scene 0 in `ProjectSettings/EditorBuildSettings.asset`. No file under `Assets/AddressableAssetsData/` mentions this guid, `AccountCard/Default` (`d68d1cd0…`) or `IconButton/Close` (`5234c2b6…`). `ProjectInstaller` finds the view in the scene (`FindFirstObjectByType<LogInView>`). So the fix ships with a new **player build** (WebGL deploy; Android APK); no CCD content build or promotion is needed.

### How the view is regenerated

`DesignViewsBuilder.BuildAll` (menu **Chang → Design System → Build Views**, `public static`) rebuilds all views from the already imported prefabs in `Assets/Project/UI/Components` and `Screens`; it needs no Penpot download, no network and no re-import. Batch run against this worktree (no `-nographics`: SVG icons would import empty on the first import of the worktree's Library):

```
/Applications/Unity/Hub/Editor/6000.3.12f1/Unity.app/Contents/MacOS/Unity -batchmode -quit -projectPath /Users/roman/orca/workspaces/Chang/fix-account-card-close -executeMethod Chang.Editor.DesignSystem.DesignViewsBuilder.BuildAll -logFile <scratchpad>/build-views.log
```

The worktree has no `Library/` yet, so the first run is a full import. `BuildAll` rebuilds every view, so other view prefabs may show drift unrelated to this change; only `LoginView.prefab` is kept (tasks 3.x).

## Goals / Non-Goals

**Goals:**
- `_closeBtn` references the Close button the card shows, built by the builder so a rebuild keeps it.
- A test that fails on the current prefab and passes after the rebuild, and catches the same class of mistake for the other account-view buttons.

**Non-Goals:**
- Changing how the importer treats stale nested instances, or cleaning `Default.prefab`.
- Any runtime code change; no change in the submodule.

## Decisions

1. **Query the Close where the design has it: `Q(account, "Close")`.** One line in `BuildLogin`, in the code that owns the wiring. `ButtonOn` stays as is: on the visible Close it finds the base `Button` (no new component), sets `targetGraphic` to its `#bg` (already the base's target graphic, so no override is expected) and adds no hit-area `Image` because the root already has one.
   - Alternative: a builder helper that skips inactive matches in `Q`. Rejected: `Q` must find hidden nodes on purpose (the builder hides and re-shows parts, e.g. `Hide(tabs, "Mixed")`), and it would silently pick a different object in other views.
   - Alternative: change `PenpotUiBuilder` to destroy stale nested instances and re-import. Rejected for this bug: it touches every generated component, needs a fresh design download and a full re-import diff; it can be a separate issue.
   - Alternative: wire the listener in `LogInView` to both buttons or find the X at runtime. Rejected: a workaround in the submodule for a generator mistake; the issue asks for the fix in the view builder.

2. **Regenerate with `BuildAll` in batch mode and keep only `LoginView.prefab`.** `BuildLogin` is private and runs only through `BuildAll`; adding a public entry point for one view is not worth it. Expected `LoginView.prefab` diff: `_closeBtn` points to a new stripped Button entry whose source is `{fileID: 207532743441051625, guid: d68d1cd00045e4ec8b665bc18acbdd40}`, the old stripped entry `4561972641969272076` disappears; nothing else (Unity may also serialize a `m_TargetGraphic` override if it differs — acceptable only if it points to the visible Close's `#bg`).

3. **A first EditMode test assembly.** The project has no test assembly (`Assets/Project/Scripts/Tests/Tests.cs` is a runtime helper, not NUnit) and its game code lives in `Assembly-CSharp` with no asmdefs; `com.unity.test-framework` 1.6.0 is installed but its assemblies are not auto-referenced. A new `Assets/Project/Tests/EditMode/Chang.Tests.EditMode.asmdef` (Editor only, `UNITY_INCLUDE_TESTS`, references `UnityEngine.TestRunner`, `UnityEditor.TestRunner`, `UnityEngine.UI`, precompiled `nunit.framework.dll`) cannot reference `Assembly-CSharp`, so the test reads `LogInView`'s serialized fields through `SerializedObject` and finds the component by type name. It checks the asset on disk, so it runs in seconds without Play mode or services.
   - Alternative: a GraphicRaycaster hit test at the X's center in a preview scene. Rejected: the root cause is wiring, not overlap; an edit-mode raycast needs a camera/screen setup and layout passes and would be fragile in batch mode.
   - Alternative: no test, only manual checks. Rejected: the regression (a builder path pointing at a hidden copy after a design change) is silent and cheap to catch.

4. **Docs.** `Docs/ui-design-system.md`: under "Views", a note that the import disables nested component copies the design moved or removed, and `Q` still finds them, so a builder path must follow the design's current hierarchy (example: the Account card's Close moved from `Header` to the card root, #136); and a short "Tests" note on where EditMode tests live and how to run them (`unity test --mode EditMode`). No other Docs page changes (`save-and-auth.md` already describes closing the account view).

## Risks / Trade-offs

- [`BuildAll` rewrites other views with unrelated drift] → keep only `LoginView.prefab`; restore other changed files and list them in the PR so drift can get its own issue.
- [The first batch run imports the whole project (no `Library/` in this worktree), long and memory-heavy while another Editor is open on another worktree] → run it once, in the background, with a log file; never `-nographics`.
- [Unity CLI `unity test` / `-runTests` needs no open Editor on this worktree] → run tests in batch before opening the Editor, or from the Test Runner window if the Editor is open.
- [The #131 path (delete fails after the cloud erase) can't be forced on demand] → verify it in Play mode by making `DeleteAccountAsync` fail with the network cut right after the erase is logged, or with a temporary local throw that is never committed (task 5.4); on device it is covered by the X working at all plus the unchanged `AuthorizationService` logic.
- [Stale `Header/Close` stays in `Default.prefab`] → harmless (inactive, unreferenced); a later importer fix can remove it.

## Migration Plan

Ship with the next client build: local WebGL check → deploy to `dev` → `staging` → production (`Docs/build-and-deploy.md` → Release flow, client steps only; no content step). Rollback: Cloudflare Pages rollback of the client deploy.
