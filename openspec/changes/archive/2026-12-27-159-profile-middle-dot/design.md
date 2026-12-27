# Design

## Context

See `proposal.md` (Why) for the reported symptom on `dev.kruchaang.win` (WebGL Release build of PR #158, issue #159). Static inspection of the repository established the full causal chain:

### 1. PolitenessCard hierarchy and font coverage

In `Assets/Project/UI/Components/PolitenessCard/PolitenessCard.prefab` (nested inside `Assets/Project/UI/Screens/Profile.prefab` and `Assets/Project/UI/Views/ProfileView.prefab`), `Options` contains two cards (`Male`, `Female`), each with `#bg`, `#stroke`, `Thai` (`TextMeshProUGUI`), and `Phonetics` (`TextMeshProUGUI`). Neither `Thai` nor `Phonetics` has a `LocalizedTMPText` component; their text strings are static:

| Object | Serialized `m_text` | Primary `TMP_FontAsset` | Primary TTF has `·` (U+00B7)? | Fallback `TMP_FontAsset` | Spawns `TMP_SubMeshUI`? |
|---|---|---|---|---|---|
| `Male/Thai` | `ครับ · ผม` | `NotoSansThaiLooped-SemiBold SDF` (`67fc788f...`) | **No** (146 glyphs: Thai + space, no U+00B7) | `Prompt-SemiBold SDF` (`fba92456...`, has U+00B7) | **Yes** — solely for `·` |
| `Female/Thai` | `ค่ะ · ฉัน` | `NotoSansThaiLooped-SemiBold SDF` (`67fc788f...`) | **No** | `Prompt-SemiBold SDF` (`fba92456...`, has U+00B7) | **Yes** — solely for `·` |
| `Male/Phonetics` | `Kráp · Pǒm` | `Prompt-Regular SDF` (`85bb11c0...`) | **Yes** (725 glyphs: covers every char incl. `á`, `ǒ`, `·`) | none | **No** |
| `Female/Phonetics` | `Kâ · Chǎn` | `Prompt-Regular SDF` (`85bb11c0...`) | **Yes** (covers every char incl. `â`, `ǎ`, `·`) | none | **No** |

When `TextMeshProUGUI` renders a glyph from a fallback font (different material/atlas), TMP creates a child GameObject (`TMP SubMeshUI [Prompt-SemiBold SDF Material]`) carrying a `TMPro.TMP_SubMeshUI` component under the `TextMeshProUGUI` GameObject.

### 2. Exact failure sequence on language switch

1. `ProfileController.SetViewActive(true)` activates `ProfileView` and immediately calls `UpdateScreen()` → `_view.SetGender(...)` → `genderSelection.Select(...)`.
2. `DesignSelection.Awake()` / `Capture()` (`Assets/Project/Scripts/UI/DesignSystem/DesignSelection.cs`) runs **before** the Canvas rebuilds and TMP generates text meshes, so neither `Male/Thai` nor `Female/Thai` has a `TMP_SubMeshUI` child yet. `Snapshot` records keys `""`, `"/#bg"`, `"/#stroke"`, `"/0"` (`Thai`), `"/1"` (`Phonetics`).
3. At the end of the frame, TMP renders both Thai labels and creates a `TMP_SubMeshUI` child under each `Thai` object to render `·`. The initial view shows `ครับ · ผม` and `ค่ะ · ฉัน` correctly.
4. When the user changes the interface language, `ProfileController.OnChangeLanguageSubmitAsync` calls `_localizationService.SelectLanguageAsync(language, ct)` (which triggers `LocalizedTMPText` updates on localized labels) and then calls `UpdateScreen()` → `_view.SetGender(...)` → `genderSelection.Select(...)`.
5. `DesignSelection.Paint` walks the entire subtree of `Male` and `Female`, now encountering each `TMP_SubMeshUI` child at path `"/0/0"`. Because `"/0/0"` is absent from `_selected` and `_normal`, `Paint` executes:
   ```csharp
   if (!looks.TryGetValue(path, out var look))
   {
       t.gameObject.SetActive(false);
       return;
   }
   ```
6. Both `TMP_SubMeshUI` GameObjects are deactivated (`activeSelf = false`). TMP does not re-activate a disabled `TMP_SubMeshUI` child, nor does it log a missing-character warning (the glyph was already resolved and its advance width remains in the primary layout), producing `ครับ  ผม` and `ค่ะ  ฉัน`. Any subsequent call to `UpdateScreen()` (another language switch, changing name/gender, returning from the mascot editor, or reopening the Profile tab) hits the same path.

### 3. Other affected UI elements

Searching all usages of `DesignSelection` and `DesignStates` shows the same bug mechanism elsewhere:
- `RepetitionView` (`modeSelection`, `Segmented/Repeat mode.prefab`): labels (`Words`, `Sentences`, `Mixed`) use `Prompt-SemiBold` / `Prompt-Medium`, which have no Cyrillic. After switching to Russian (`Слова`, `Предложения`, `Вперемешку`), TMP renders every character through `LiberationSans SDF - Fallback` (`TMP_SubMeshUI`). Clicking any segment calls `modeSelection.Select(mode)` and deactivates those `TMP_SubMeshUI` children.
- `LoginView` (`tabSelection`, `Log in` / `Sign up` tabs): same `Segmented/Repeat mode` component with `Prompt` fonts and `ToggleSelection` calling `DesignSelection.Select`.
- `DesignStates` (`Assets/Project/Scripts/UI/DesignSystem/DesignStates.cs`): `BuildPaths` caches `_self` on the first `Apply` call. All current prefabs set `_initialState` (so `Awake()` usually runs before first render), but if `Apply` is ever invoked first after a `TMP_SubMeshUI` exists, `Collect` includes it in `_self`, it is absent from `state.Prefab`, and `Apply` calls `target.gameObject.SetActive(false)` on it.

No other script in `Assets/Project/Scripts/` generically deactivates unknown child GameObjects, and no runtime code clears or mutates `TMP_FontAsset` tables.

## Goals / Non-Goals

**Goals:**
- Ensure `DesignSelection` and `DesignStates` never snapshot, match, recolor, or deactivate `TMP_SubMeshUI` children.
- Keep `TMP_Text.color` painting intact so TMP continues to propagate selected/normal vertex colors to its active `TMP_SubMeshUI` children automatically.
- Cover the regression with EditMode tests (including the real `ProfileView.prefab` politeness cards) and verify in Editor Play mode and WebGL.

**Non-Goals:**
- Changing font assets, TTFs, fallback chains, or TMP Settings.
- Modifying `ProfileController`, `ProfileView`, `PolitenessCard.prefab`, or `ProfileView.prefab`.
- Rebuilding views via `DesignViewsBuilder` or re-importing Penpot assets.
- Changing any Zenject installers (`ProjectInstaller` / `GameInstaller`) or introducing new services (`Docs/architecture.md`: `DesignSelection` and `DesignStates` are standalone UI components already owned by `Assets/Project/Scripts/UI/DesignSystem/`).

## Decisions

### Decision 1: Skip `TMP_SubMeshUI` children in `DesignSelection.Walk` and `DesignStates.Collect`

In `DesignSelection.Walk` (`Assets/Project/Scripts/UI/DesignSystem/DesignSelection.cs`, adding `using TMPro;`):
```csharp
for (var i = 0; i < t.childCount; i++)
{
    var child = t.GetChild(i);
    if (child.TryGetComponent<TMP_SubMeshUI>(out _))
    {
        continue;
    }

    var key = child.name.StartsWith("#") ? child.name : (index++).ToString();
    Walk(child, path + "/" + key, visit);
}
```

In `DesignStates.Collect` (`Assets/Project/Scripts/UI/DesignSystem/DesignStates.cs`, already imports `TMPro`):
```csharp
foreach (Transform child in parent)
{
    if (child.TryGetComponent<TMP_SubMeshUI>(out _))
    {
        continue;
    }
    ...
}
```

Why this approach:
- **Exact ownership boundary**: `TMP_SubMeshUI` is exclusively a TextMesh Pro runtime rendering sub-object created and managed by `TextMeshProUGUI`. Skipping it prevents deactivation when it appears after capture, prevents polluting snapshots or sibling indices when it already exists before capture, and leaves `TMP_SubMeshUI.color` at `Color.white` while `TextMeshProUGUI.color` still propagates vertex colors to every sub-mesh on rebuild.
- **Minimal and zero-allocation**: one `TryGetComponent<TMP_SubMeshUI>(out _)` check in each of the two traversal loops; no prefabs, assets, or controllers change.
- **Fixes the entire class of bugs**: simultaneously resolves #159 on Profile, prevents Cyrillic segment disappearance on Repeat and Login, and closes the latent `DesignStates` hazard.

Alternatives rejected:
- *Stop recursing into any `TMP_Text` (`if (t.TryGetComponent<TMP_Text>(out _)) return;`)*: works for current prefabs (verified: zero `TMP_Text` prefabs under `Assets/Project/UI/` have child GameObjects), but would silently ignore any future design child intentionally parented under a `TMP_Text`; checking `TMP_SubMeshUI` directly is more precise with equal simplicity.
- *Skip `SetGender` or `Select` in `ProfileController.UpdateScreen()` when gender did not change*: only masks the symptom on language switch—changing gender, returning from the mascot editor, or clicking Repeat mode segments in Russian would still break.
- *Switch `PolitenessCard` Thai text to `Prompt-SemiBold` or add U+00B7 to `NotoSansThaiLooped`*: changes typography away from the Penpot design (`NotoSansThaiLooped` for Thai words), requires font/prefab churn, and does not fix Cyrillic fallback sub-meshes on `RepetitionView` or `LoginView`.

### Decision 2: Architectural fit (`Docs/architecture.md`)

`ProfileController` / `ProfileView` follow the Controller + View pattern and stay unchanged; no new service is needed, so `ProjectInstaller` and `GameInstaller` are untouched. The fix stays inside the existing UI design-system layer (`Assets/Project/Scripts/UI/DesignSystem/`).

### Decision 3: EditMode regression tests in `Assets/Project/Tests/EditMode/DesignSystemSubMeshTests.cs`

`Chang.Tests.EditMode` (`Assets/Project/Tests/EditMode/Chang.Tests.EditMode.asmdef`) has no direct reference to `Assembly-CSharp` (the game has no asmdef), so following `AppEnvironmentTests.cs` and `LoginViewPrefabTests.cs`:
- Add `"Unity.TextMeshPro"` to `Chang.Tests.EditMode.asmdef` so tests can use `TextMeshProUGUI`, `TMP_SubMeshUI`, and `TMP_Text` directly.
- Resolve `DesignSelection` and `DesignStates` via `Type.GetType("Chang.UI.DesignSystem.DesignSelection, Assembly-CSharp")` / `DesignStates`, configure serialized fields via `SerializedObject`, and invoke `Select(int)` / `Apply(string)` via reflection.
- Include three focused tests (all instantiating temporary GameObjects and cleaning them up with `Object.DestroyImmediate` in `[TearDown]`):
  1. `ProfileView_PolitenessCards_KeepMiddleDotSubMeshActiveAfterRepaint`: instantiate `Assets/Project/UI/Views/ProfileView.prefab`, invoke `genderSelection.Select(0)` before mesh generation (capturing the pre-render snapshot), call `ForceMeshUpdate(true, true)` on `Male/Thai` and `Female/Thai` (confirming real `TMP_SubMeshUI` children are spawned for `·` U+00B7 from `Prompt-SemiBold SDF`), then invoke `Select(0)`, `Select(1)`, `Select(0)` repeatedly. Assert every `TMP_SubMeshUI` under both Thai labels remains `activeSelf` and `activeInHierarchy`, and `Thai.color` updates between selected and normal colors.
  2. `DesignSelection_SubMeshPresentBeforeCapture_RemainsActiveAndUntouched`: create two items with a `TextMeshProUGUI` and an existing `TMP_SubMeshUI` child on only one item (or both) before the first `Select`, switch selection back and forth, and assert the `TMP_SubMeshUI` stays active with its `Graphic.color` unchanged while design-only extra layers (e.g. a `Check` / `#stroke` object) are still hidden/shown normally.
  3. `DesignStates_FirstApplyAfterSubMeshCreated_KeepsSubMeshActive`: create a target with a `TextMeshProUGUI` + `TMP_SubMeshUI` child plus a non-TMP extra child, and a state prefab without either child. Call `Apply` for the first time and assert `TMP_SubMeshUI` stays active while the non-TMP extra child is deactivated.
- Note on dynamic fonts: `ForceMeshUpdate` in EditMode updates the in-memory `NotoSansThaiLooped-SemiBold SDF` and `Prompt-SemiBold SDF` atlases without saving them to disk (`DynamicFontAssetTests` reads the files on disk, and `DynamicFontAssetCleaner` clears any in-memory data on Editor quit). Tasks still verify `git status` is clean after tests and Editor quit.

### Decision 4: Pre-fix Editor diagnostic confirmation

Because this planning phase ran purely statically (no Unity Editor launched), task 2.1 runs a quick read-only diagnostic in the open Editor **before** applying the 2-line fix (or verifies the failing new EditMode test first) to confirm that on unpatched code `Male/Thai`'s and `Female/Thai`'s `TMP_SubMeshUI` children are indeed created on first render and flipped to `activeSelf == false` on the second `genderSelection.Select(...)`. If the pre-fix test did not fail as predicted, implementation stops and reports immediately instead of guessing.

### Decision 5: Docs to update

- `Docs/ui-design-system.md`:
  - Under **Element states come from the design**: add one sentence noting that `DesignSelection` and `DesignStates` ignore runtime-generated `TMP_SubMeshUI` children so fallback glyphs (for example `·` in Thai text or Cyrillic in `Prompt` labels) stay visible across repaints.
  - Under **Tests**: mention `DesignSystemSubMeshTests` next to `LoginViewPrefabTests` and `DynamicFontAssetTests`.
- No changes to `Docs/architecture.md`, `Docs/localization.md`, `Docs/known-issues.md`, or `Docs/build-and-deploy.md`.

### Decision 6: WebGL verification

Per `openspec/config.yaml` and `Docs/build-and-deploy.md`:
- `staging.kruchaang.win` is unused in the release flow; hosted pre-merge verification uses `dev.kruchaang.win` (same gated workflow as #155: Roman runs any CCD `Build & Release to dev` if needed and `npx wrangler pages deploy ... --branch dev`).
- Because this change touches only C# scripts (no Addressables content, prefabs, or assets), a local WebGL build is made and smoke-checked first, and if Roman wants hosted verification on `dev.kruchaang.win`, he runs the dev deploy (and CCD release if this worktree needs matching `monoscripts` bundles per #155 Decision 7).

## Risks / Trade-offs

- [A second, unrelated WebGL-only TMP bug could also hide U+00B7 after language switching] → Mitigated by Decision 4 (confirming the failing test / `TMP_SubMeshUI` deactivation on unpatched code first) and by verifying the full English → Russian → English repro in both Editor Play mode and a WebGL build.
- [`ForceMeshUpdate(true, true)` in the EditMode test populates dynamic font atlases in memory] → `DynamicFontAssetTests` inspects committed files on disk rather than loaded assets, and `DynamicFontAssetCleaner` clears in-memory data on Editor quit; tasks still verify `git status --porcelain` is clean for both font folders after quitting the Editor.
- [A future `TMP_SubMesh` (3D) or other TMP helper child could be added inside a design state] → All UI screens under `Assets/Project/UI/` use uGUI (`TextMeshProUGUI` → `TMP_SubMeshUI`); checking `TMP_SubMeshUI` covers all uGUI fallback sub-meshes cleanly.
- [Hosted `dev.kruchaang.win` verification requires a matching `monoscripts` bundle if built from a separate worktree folder name] → Documented as Roman's gated steps (same protocol as #155 Decision 7); agents never run CCD releases or Wrangler deploys.

## Migration Plan

No data migration, save migration, or server/CCD schema change is required. Merging the PR ships the two-line runtime fix in the next WebGL/Android client build; rollback is a plain git revert.
