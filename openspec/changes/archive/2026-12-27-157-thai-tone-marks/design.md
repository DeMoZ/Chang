# Design

## Context

See [proposal.md](proposal.md) for motivation and scope.

Static inspection of Unity `6000.3.12f1` (`com.unity.ugui@2.0.0`) and the Chang repository established the exact mechanics behind issue #157:

1. **TMP OpenType feature tags and YAML serialization** (`com.unity.ugui/Runtime/TMP/FontFeatureCommon.cs`):
   ```csharp
   public enum OTL_FeatureTag : uint
   {
       kern = 'k' << 24 | 'e' << 16 | 'r' << 8 | 'n', // 0x6b65726e
       liga = 'l' << 24 | 'i' << 16 | 'g' << 8 | 'a', // 0x6c696761
       mark = 'm' << 24 | 'a' << 16 | 'r' << 8 | 'k', // 0x6d61726b
       mkmk = 'm' << 24 | 'k' << 16 | 'm' << 8 | 'k', // 0x6d6b6d6b
   }
   ```
   Unity serializes `List<OTL_FeatureTag>` (`m_ActiveFontFeatures`) as packed little-endian 32-bit unsigned integers in hex (8 hex chars per element):
   - `kern` = `6e72656b`
   - `liga` = `6167696c`
   - `mark` = `6b72616d`
   - `mkmk` = `6b6d6b6d`
   - Legacy sentinel `{ 0 }` = `00000000`
   - Canonical `[kern, mark, mkmk]` (matching `TMP_BaseEditorPanel.k_FontFeatures` / `TMP_SettingsEditor.k_FontFeatures` order `{"kern", "liga", "mark", "mkmk"}`) = `6e72656b6b72616d6b6d6b6d`.

2. **How TMP initializes and reads `m_ActiveFontFeatures`** (`TMP_Settings.cs:486-492`, `TMP_Text.cs:5963-6020`, `TextMeshProUGUI.cs:2679-2681`, `TextMeshProUGUI.cs:3046-3120`):
   - `TMP_Settings.instance` loads `Assets/TextMesh Pro/Resources/TMP Settings.asset`. Because it currently stores `m_ActiveFontFeatures: 00000000` and `m_enableKerning: 1`, `TMP_Settings.instance` migrates `[0]` to `[kern]` in memory.
   - `TMP_Text.LoadDefaultSettings()` copies `TMP_Settings.fontFeatures` **only** when `m_fontSize == -99 || m_isWaitingOnResourceLoad` (brand-new component whose `Awake()` runs before `fontSize` is assigned). Existing components with a serialized `m_fontSize` never re-read `TMP_Settings.fontFeatures`; if they still have `[0]`, `LoadDefaultSettings()` clears it and re-adds `kern` only when `m_enableKerning` is true.
   - During text generation, `TextMeshProUGUI` (and `TextMeshPro` / `TMP_Text` preferred-size calculation) checks `m_ActiveFontFeatures.Contains(OTL_FeatureTag.mark)` and `.Contains(OTL_FeatureTag.mkmk)` before querying `m_MarkToBaseAdjustmentRecordLookup` and `m_MarkToMarkAdjustmentRecordLookup`.
   - `TMP_TextParsingUtilities.IsBaseGlyph(uint c)` treats Thai combining marks (`U+0E31`, `U+0E34..U+0E3A`, `U+0E47..U+0E4E`) as non-base marks and Thai consonants (`U+0E01..U+0E2E`) and `U+0E33` (Sara Am) as base glyphs.

3. **Why three distinct serialized states exist in the repository** (325 non-stripped `TextMeshProUGUI` components across 90 files; 0 `TextMeshPro` 3D components; 0 `m_ActiveFontFeatures` prefab overrides):
   - `Assets/Project/UI/Components/` (30 prefabs, 82 components): all `6e72656b`.
   - `Assets/Project/UI/Screens/` (22 prefabs, 164 components): 124 `6e72656b` + **40 `00000000`** (2 per screen across 20 screens: the `9:41` and `●●● ▮` children of `StatusBar`). `PenpotUiBuilder.Apply` calls `go.SetActive(false)` on `StatusBar` *before* creating its text children, so `AddComponent<TextMeshProUGUI>()` never ran `Awake()`/`LoadDefaultSettings()`, leaving `m_ActiveFontFeatures: 00000000` and `m_enableKerning: 0` (which resolves to empty `[]` if ever enabled).
   - `Assets/Project/UI/Mascot/` (7 prefabs, 7 components): all `6e72656b`.
   - `Assets/Project/UI/Views/` (4 prefabs, 9 non-stripped components; 47 stripped components inherit from base prefabs): `LoginView.prefab` (6 `Hint` texts via `CopyText`), `Popup/Header.prefab` (1), `Popup/Label.prefab` (1), `Popup/LabelAndInput.prefab` (1 `Field/Text Area/Text` created directly via `GetOrAdd<TextMeshProUGUI>` in `DesignViewsBuilder.Popup.cs:62`) — all `6e72656b`.
   - `Assets/Project/Prefabs/` (26 prefabs, 62 components): 49 `6e72656b` + **13 missing `m_ActiveFontFeatures`** (pre-Unity-6 TMP serialization with `m_enableKerning: 1`, across `Elements/{BtnContinue,BtnReturn,DescriptionWord,QuestionWord}.prefab` and `RepetitionScreen/{OverviewItem,OverviewLogItem}.prefab`). `Ui/BuildVersionData.prefab` is actively instantiated in `Bootstrap.unity` and `Reboot.unity`; the other legacy prefabs are referenced only by `UITest.unity` or unused.
   - `Assets/Project/Scenes/UITest.unity`: 1 component (`6e72656b`). `Bootstrap.unity`, `Game.unity`, `Reboot.unity`, and `DesignPreview.unity` contain 0 own TMP components (all inherited from prefabs).
   - **Runtime C# scripts**: zero runtime scripts call `AddComponent<TextMeshProUGUI>()` or `AddComponent<TextMeshPro>()`. Only `PenpotUiBuilder.cs` and `DesignViewsBuilder.Popup.cs` (both editor-only) instantiate TMP components.

4. **Font assets and TTF OpenType tables**:
   - All 9 dynamic project font assets (`NotoSansThaiLooped-{Regular,Medium,SemiBold,Bold}`, `Prompt-{Regular,Medium,SemiBold,Bold}`, `Charmonman-Bold`) and `LiberationSans SDF - Fallback` already have `m_GetFontFeatures: 1` and `m_ClearDynamicDataOnBuild: 1`.
   - Direct inspection of the TTF `GPOS` and `GSUB` tables confirms:
     - `NotoSansThaiLooped-*.ttf`: GPOS has `dist`, `kern`, `mark` (lookup 1 covers `ก ด ท น ป ว` + `ั ี ่ ้`), `mkmk` (lookup 7 covers `ั ี ่ ้` over `ั ี ่ ้`). GSUB has **no `liga`**.
     - `Prompt-*.ttf`: GPOS has `kern`, `mark` (lookup 2 covers tall-ascender `ป` + `ั ี ่ ้`), `mkmk` (lookup 4 covers `ั ี ่ ้` over `ั ี ่ ้`). GSUB `liga` has 4 rules: `f+i→ﬁ`, `f+l→ﬂ`, `ฤ+ๅ`, `ฦ+ๅ`.
     - `Charmonman-Bold.ttf`: GPOS has `kern`, `mark`, `mkmk`. GSUB `liga` has 9 rules: `ff`, `fi`, `fl`, `ll`, `of`, `th`, `tt`, `ฤ+ๅ`, `ฦ+ๅ`.
     - `LiberationSans.ttf`: GPOS has `kern`, `mark` (no `mkmk`). GSUB has **no `liga`**.

5. **Architecture (`Docs/architecture.md`)**: No runtime Controller/View classes or Zenject bindings (`ProjectInstaller`/`GameInstaller`) are modified.

## Goals / Non-Goals

**Goals:**
- Ensure every TMP text component in `Assets/` and `TMP Settings.asset` uses `[OTL_FeatureTag.kern, OTL_FeatureTag.mark, OTL_FeatureTag.mkmk]` (`6e72656b6b72616d6b6d6b6d`).
- Make `PenpotUiBuilder` and `DesignViewsBuilder` preserve these features on fresh objects, updated existing objects, inactive-parent objects, and prefab variants/instances without creating spurious prefab overrides.
- Keep YAML diffs minimal (only `m_ActiveFontFeatures` lines touched, zero Unity re-serialization noise, zero dynamic font asset churn).
- Add EditMode tests catching regressions in `TMP Settings.asset`, prefabs, scenes, and `PenpotUiBuilder`.
- Verify lifted Thai tone-mark rendering in both Editor Play mode and a WebGL Release build on `dev.kruchaang.win`.

**Non-Goals:**
- Implementing HarfBuzz/GSUB `ccmp` shaping beyond Unity TMP's built-in `OTL_FeatureTag` set (`kern`, `liga`, `mark`, `mkmk`).
- Changing dynamic font asset storage or `DynamicFontAssetCleaner` (#155).
- Modifying submodules (`Assets/DMZ.Legacy.LoginScreen`, `Assets/Project/Scripts/Utilities/ChangExternal`).

## Decisions

### Decision 1: Feature set — `[kern, mark, mkmk]`, keeping `liga` OFF
- **Chosen**: `OTL_FeatureTag.kern`, `OTL_FeatureTag.mark`, `OTL_FeatureTag.mkmk` → hex `6e72656b6b72616d6b6d6b6d`.
- **Why**:
  - `kern` preserves existing kerning behavior.
  - `mark` enables mark-to-base positioning (required for base consonants + upper/lower vowels and tall-ascender consonants like `ป` in `ปี่`).
  - `mkmk` enables mark-to-mark positioning (required to lift tone marks like `่` U+0E48 above upper vowels like `ี` U+0E35 in `ที่นี่`, `ที่`, `ปี่`, `กี่`).
  - `liga` is **excluded** because: (a) `NotoSansThaiLooped` has no `liga` table at all; (b) `Prompt`'s `fi`/`fl` and `Charmonman-Bold`'s `ff`/`fi`/`fl`/`ll`/`of`/`th`/`tt` merge two characters into one ligature glyph, which can interfere with non-zero `characterSpacing` from Penpot, `TMP_InputField` caret/selection indexing, and dynamic font atlas growth (`m_LigatureSubstitutionRecords` + extra glyphs); (c) `ฤ+ๅ`/`ฦ+ๅ` are rare archaic forms unrelated to tone marks.
- **Alternative considered**: Enabling all four (`kern`, `liga`, `mark`, `mkmk` → `6e72656b6167696c6b72616d6b6d6b6d`). Rejected as default due to unintended Latin visual changes and input-field/atlas side effects; surfaced as an explicit confirmation point for Roman before apply.

### Decision 2: Deterministic YAML update with the Editor closed (not Unity batch re-serialization)
- **Chosen**: Update `TMP Settings.asset` and the 90 prefab/scene files with a verified Python script while Unity Editor is closed:
  - Replace `m_ActiveFontFeatures: 6e72656b` and `m_ActiveFontFeatures: 00000000` inside `TextMeshProUGUI`/`TMP_Settings` YAML blocks with `m_ActiveFontFeatures: 6e72656b6b72616d6b6d6b6d`.
  - For the 13 legacy `TextMeshProUGUI` components in 6 `Assets/Project/Prefabs/` files that lack `m_ActiveFontFeatures`, insert `  m_ActiveFontFeatures: 6e72656b6b72616d6b6d6b6d` immediately after `  m_enableKerning: 1` (exact field order serialized by Unity 6000.3.12f1).
  - Verify exact counts (1 `TMP Settings.asset` + 90 prefab/scene files, 325 components: 272 `6e72656b` + 40 `00000000` + 13 inserted) and preserve LF line endings.
- **Why**: Matches the clean-diff precedent from #155 (`repoint.py`). Re-saving 90 prefabs through Unity's `PrefabUtility.SaveAsPrefabAsset` risks noisy unrelated YAML re-serialization across old prefabs and scenes, whereas exact YAML editing touches only the `m_ActiveFontFeatures` line per component and leaves prefab inheritance untouched. Opening the Editor afterwards and running EditMode tests via `TMP_Text.fontFeatures` validates that Unity 6000.3.12f1 deserializes every single component identically to `[kern, mark, mkmk]`.
- **Alternative considered**: An Editor menu script iterating `PrefabUtility.LoadPrefabContents` + `SaveAsPrefabAsset`. Rejected because it introduces unnecessary YAML diff noise on untouched fields in legacy prefabs and `UITest.unity`.

### Decision 3: Builder helper in `PenpotUiBuilder` + call from `DesignViewsBuilder.Popup`
- **Chosen**:
  - Add a shared static helper on `PenpotUiBuilder` (e.g., `internal static readonly OTL_FeatureTag[] DefaultFontFeatures = { OTL_FeatureTag.kern, OTL_FeatureTag.mark, OTL_FeatureTag.mkmk };` and `internal static void EnsureFontFeatures(TMP_Text text)`).
  - `EnsureFontFeatures` checks whether `text.fontFeatures` is non-null, has the same length, and matches `DefaultFontFeatures` element-for-element; **only if different** does it assign `text.fontFeatures = new List<OTL_FeatureTag>(DefaultFontFeatures);` (always a fresh list instance, since `TMP_Text.fontFeatures` stores the reference directly).
  - Call `EnsureFontFeatures(tmp)` inside `PenpotUiBuilder.ApplyText` (right alongside `overflowMode` / `margin` / `raycastTarget`).
  - Call `PenpotUiBuilder.EnsureFontFeatures(text)` inside `DesignViewsBuilder.Popup.cs` for `LabelAndInput.prefab`'s `Field/Text Area/Text` (line 62) and inside `CopyText` (line 124, defensive guard after `EditorUtility.CopySerialized`).
- **Why**:
  - Checking before assigning preserves `PenpotUiBuilder`'s invariant of creating zero prefab overrides on matching instances/variants.
  - Explicitly assigning in `ApplyText` handles both re-importing existing prefabs and texts created under inactive parents (`StatusBar`).
  - Calling it in `DesignViewsBuilder.Popup` ensures `Build Views` keeps `LabelAndInput.prefab` updated even when rebuilding an existing prefab in place.
- **Alternative considered**: Relying solely on `TMP Settings.asset`. Rejected because `LoadDefaultSettings()` never runs on existing components during re-import or on components created under inactive GameObjects (`StatusBar`).

### Decision 4: Scope includes all 26 legacy prefabs and `UITest.unity`
- **Chosen**: Update all 90 prefab/scene files under `Assets/` uniformly (including all 26 `Assets/Project/Prefabs/` files and `Assets/Project/Scenes/UITest.unity`).
- **Why**: `Assets/Project/Prefabs/Ui/BuildVersionData.prefab` is actively used in `Bootstrap.unity` and `Reboot.unity`, and updating all prefabs/scenes under `Assets/` (same precedent as #155) allows a single strict EditMode test with zero fragile directory exclusions. If Roman prefers scoping out unused legacy prefabs, the test and update script can easily exclude them before apply.

### Decision 5: EditMode test coverage (`TmpFontFeaturesTests.cs`)
- **Chosen**: Add `"Unity.TextMeshPro"` to `Assets/Project/Tests/EditMode/Chang.Tests.EditMode.asmdef` and create `Assets/Project/Tests/EditMode/TmpFontFeaturesTests.cs`:
  1. `TmpSettings_HasRequiredDefaultFontFeatures`: verifies both `TMP_Settings.fontFeatures` (contains `kern`, `mark`, `mkmk`, not `liga`, not `0`) and raw YAML of `Assets/TextMesh Pro/Resources/TMP Settings.asset` (`m_ActiveFontFeatures: 6e72656b6b72616d6b6d6b6d`, `m_GetFontFeaturesAtRuntime: 1`).
  2. `PrefabTmpTexts_HaveRequiredFontFeatures`: iterates all `.prefab` files under `Assets/` (via `AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" })`), loads each root, checks every `TMP_Text` (`GetComponentsInChildren<TMP_Text>(true)`) has `kern`, `mark`, `mkmk` (and not `0` or `liga`), AND checks the raw prefab YAML has no `m_ActiveFontFeatures` entries in `m_Modifications` and no `00000000` / `6e72656b` non-stripped TMP components.
  3. `SceneTmpTexts_HaveRequiredFontFeatures`: checks all `.unity` files under `Assets/Project/` for non-stripped TMP components having `m_ActiveFontFeatures: 6e72656b6b72616d6b6d6b6d` and no `m_ActiveFontFeatures` prefab overrides (avoiding opening scenes in EditMode tests, keeping tests fast and non-destructive).
  4. `PenpotUiBuilder_SetsRequiredFontFeatures`: invokes `PenpotUiBuilder.EnsureFontFeatures` (via reflection against `Assembly-CSharp-Editor`, since game/editor scripts have no asmdef) on (a) a newly created `TextMeshProUGUI` under an inactive parent (whose `fontFeatures` starts as `[0]`), and (b) an existing `TextMeshProUGUI` set to `[kern]`, asserting both end up with `[kern, mark, mkmk]` and distinct `List` instances; plus invokes `PenpotUiBuilder.BuildRoot` on a minimal synthetic Penpot `text` `JObject` (with `Newtonsoft.Json.Linq` or verifying `ApplyText` path) — keeping reflection minimal and robust.
  - Note: Let's verify in implementation whether `Chang.Tests.EditMode.asmdef` needs `"Newtonsoft.Json"` if constructing a `JObject`, or whether testing `EnsureFontFeatures` + testing a full `Build Views` / `PenpotUiBuilder` regeneration check in the Editor session (plus `PrefabTmpTexts_HaveRequiredFontFeatures` on the regenerated views) is simpler. Prefer minimal asmdef additions (`Unity.TextMeshPro` only) and reflecting `PenpotUiBuilder.EnsureFontFeatures` + verifying `Build Views` regeneration in the Editor tasks.

### Decision 6: Documentation updates
- **Pages changed**: `Docs/ui-design-system.md` only:
  - `## Tests`: mention `TmpFontFeaturesTests` alongside `LoginViewPrefabTests` and `DynamicFontAssetTests`.
  - `## Fonts`: add a short note under `### Dynamic font assets` (or a new `### Active font features` subsection) stating that all TMP texts and `TMP Settings.asset` must enable `kern`, `mark`, and `mkmk` (`6e72656b6b72616d6b6d6b6d`) so stacked Thai tone marks lift above upper vowels, that `liga` stays off, and that `PenpotUiBuilder` / `DesignViewsBuilder` preserve these features automatically.
- `Docs/conventions.md`, `Docs/known-issues.md`, `Docs/localization.md`: unchanged.

## Risks / Trade-offs

- **[`น้ำ` (`U+0E19 U+0E49 U+0E33`) and Sara Am `ccmp` shaping]** → Unity TMP only supports `kern`, `liga`, `mark`, and `mkmk`, not GSUB `ccmp` decomposition of `U+0E33` (`ำ`) into Nikhahit + Sara Aa. With `mark` + `mkmk` enabled, `U+0E49` attaches cleanly to `น` via `mark`, and stacked upper-vowel + tone-mark pairs (`ที่นี่`, `ที่`, `ปี่`, `กี่`) lift via `mkmk`. `tasks.md` includes a dedicated visual and vertex-Y inspection of all six words (`ที่นี่`, `น้ำ`, `สวัสดี`, `ที่`, `ปี่`, `กี่`) in both `NotoSansThaiLooped-Regular SDF` and `Prompt-Regular SDF` so any `น้ำ` visual nuance is verified directly on screen.
- **[Dynamic font asset cleanliness on Editor quit]** → Enabling `mark` and `mkmk` causes TMP to populate `m_MarkToMarkAdjustmentRecords` in addition to `m_MarkToBaseAdjustmentRecords` in memory during Play mode. `DynamicFontAssetCleaner` (#155) already checks `IsEmpty(features.MarkToMarkAdjustmentRecords)` and calls `ClearFontAssetData(true)` on quit and before builds; `tasks.md` verifies `git status` remains clean and `DynamicFontAssetTests` stays green after Play mode and WebGL build.
- **[Prefab override pollution on Penpot re-import]** → Unconditionally setting `tmp.fontFeatures = new List<...>()` on prefab instances/variants would mark `m_ActiveFontFeatures` as overridden on every screen and variant. Mitigation: `EnsureFontFeatures` compares sequence equality before assigning, and `TmpFontFeaturesTests` explicitly fails if any prefab contains an `m_ActiveFontFeatures` entry in `m_Modifications`.
- **[Legacy prefabs missing `m_ActiveFontFeatures`]** → The 13 legacy TMP components use TMP 3.x YAML without `m_ActiveFontFeatures`. Inserting the line right after `m_enableKerning: 1` matches Unity 6's exact serialized layout; the EditMode test loads all prefabs through Unity's deserializer to confirm every one resolves to `[kern, mark, mkmk]`.

## Migration Plan

1. With Unity Editor closed, apply the deterministic YAML update to `TMP Settings.asset` and the 90 prefab/scene files, update `PenpotUiBuilder.cs`, `DesignViewsBuilder.Popup.cs`, `Chang.Tests.EditMode.asmdef`, `TmpFontFeaturesTests.cs`, and `Docs/ui-design-system.md`.
2. Open the windowed Unity Editor `6000.3.12f1`, run all EditMode tests (confirming `TmpFontFeaturesTests`, `DynamicFontAssetTests`, `LoginViewPrefabTests`, `AppEnvironmentTests` all pass), run **Chang → Design System → Build Views** to verify view regeneration preserves `[kern, mark, mkmk]` with clean diff, and run Play mode visual + glyph-Y verification of `ที่นี่`, `น้ำ`, `สวัสดี`, `ที่`, `ปี่`, `กี่`.
3. Build WebGL Release and verify on `dev.kruchaang.win` (gated on Roman's CCD dev content release and Cloudflare Pages `dev` deploy, same flow as #155).
4. Rollback: reverting the single PR cleanly restores `TMP Settings.asset`, prefabs/scenes, and builder scripts; no data migrations or persistent player-save changes are involved.

## Open Questions

- None that block the design; two confirmation points for Roman before `/opsx:apply` are highlighted in the summary: (1) confirm keeping `liga` OFF, and (2) confirm updating all 26 legacy prefabs in `Assets/Project/Prefabs/` + `UITest.unity` alongside the active `Assets/Project/UI/` prefabs and `BuildVersionData.prefab`.
