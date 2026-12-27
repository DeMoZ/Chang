# Proposal

## Why

Issue [#157](https://github.com/DeMoZ/Chang/issues/157): Thai tone marks stacked over upper vowels are not lifted — `ที่นี่` renders like `ทีนี` because `่` (U+0E48) overlaps `ี` (U+0E35) instead of sitting above it (first observed and measured during [#155](https://github.com/DeMoZ/Chang/issues/155): U+0E48 rendered at y `12.62–27.14` directly on top of U+0E35 at y `12.63–25.27`).

The project's dynamic TextMesh Pro font assets (`NotoSansThaiLooped-*`, `Prompt-*`, `Charmonman-Bold`) already have `m_GetFontFeatures: 1`, `TMP Settings.asset` already has `m_GetFontFeaturesAtRuntime: 1`, and the source TTFs contain full OpenType GPOS `mark` (mark-to-base) and `mkmk` (mark-to-mark) tables. However, every `TextMeshProUGUI` component in the repository enables only `kern` (`m_ActiveFontFeatures: 6e72656b`, or the legacy sentinel `00000000` / missing field that Unity migrates to `kern` or empty at load time), and `TMP Settings.asset` itself stores `m_ActiveFontFeatures: 00000000` with `m_enableKerning: 1` (which Unity resolves to `kern` only). Because neither `OTL_FeatureTag.mark` nor `OTL_FeatureTag.mkmk` is in `m_ActiveFontFeatures`, TMP's text layout skips mark-to-base and mark-to-mark lookups entirely.

## What Changes

- **Update `Assets/TextMesh Pro/Resources/TMP Settings.asset`** so the project-wide default active font features for newly created TMP text components are `kern`, `mark`, and `mkmk` (`m_ActiveFontFeatures: 6e72656b6b72616d6b6d6b6d`).
- **Enable `kern`, `mark`, and `mkmk` on all serialized TMP text components** across prefabs and scenes in `Assets/` (90 files, 325 non-stripped `TextMeshProUGUI` components across `Assets/Project/UI/Components/`, `Assets/Project/UI/Screens/`, `Assets/Project/UI/Mascot/`, `Assets/Project/UI/Views/`, `Assets/Project/Prefabs/`, and `Assets/Project/Scenes/UITest.unity`), normalizing all `6e72656b`, `00000000`, and legacy missing-field components to `6e72656b6b72616d6b6d6b6d`.
- **Update design-system builders** so regenerated UI always keeps `kern`, `mark`, and `mkmk`:
  - `Assets/Project/Scripts/Editor/DesignSystem/PenpotUiBuilder.cs` (`ApplyText`) explicitly sets `fontFeatures` to `[kern, mark, mkmk]` when different, without creating spurious prefab overrides on variants/instances and covering texts under inactive parents (such as the disabled `StatusBar` children that previously skipped `Awake`/`LoadDefaultSettings` and stayed at `00000000`).
  - `Assets/Project/Scripts/Editor/DesignSystem/DesignViewsBuilder.Popup.cs` ensures the `TMP_InputField` text component in `LabelAndInput.prefab` (and `CopyText` outputs in `Header.prefab`, `Label.prefab`, and `LoginView.prefab` hints) also carries `[kern, mark, mkmk]` when rebuilt in place.
- **Keep `liga` off by default** (documented with font-specific trade-off analysis in `design.md`, left as an explicit confirmation point for Roman).
- **Add EditMode automated tests** (`Assets/Project/Tests/EditMode/TmpFontFeaturesTests.cs`) checking `TMP Settings.asset`, every TMP text component in prefabs and scenes under `Assets/` (both serialized and via `TMP_Text.fontFeatures`, with zero unintended `m_ActiveFontFeatures` prefab overrides), and `PenpotUiBuilder` text generation on fresh, existing, and inactive-parent objects.
- **Verify rendering in Editor and WebGL (`dev.kruchaang.win`)**: confirm `ที่นี่`, `น้ำ`, `สวัสดี`, `ที่`, `ปี่`, `กี่` render with stacked tone marks lifted above upper vowels and base marks properly positioned, and that a regenerated Penpot view keeps the features.
- **Update documentation**: add a subsection in `Docs/ui-design-system.md` (Fonts and Tests) covering required TMP active font features (`kern`, `mark`, `mkmk`) and the new EditMode test.

### Out of Scope

- **OpenType GSUB `ccmp` / HarfBuzz shaping**: Unity 6 TMP only exposes four `OTL_FeatureTag` values (`kern`, `liga`, `mark`, `mkmk`). Full `ccmp` decomposition (such as decomposing Thai Sara Am `U+0E33` into Nikhahit + Sara Aa for complex shaping) is not supported by TMP and is not implemented here; `น้ำ` (`U+0E19 U+0E49 U+0E33`) is still checked visually with `mark` + `mkmk` enabled.
- **Enabling `liga` (standard ligatures)**: kept off by default because `NotoSansThaiLooped` has no `liga` table and `Prompt`/`Charmonman` Latin ligatures (`fi`, `fl`, `ff`, `th`, `ll`) can affect tracking, input-field caret indexing, and dynamic atlas usage; can be revisited if Roman decides otherwise.
- **Submodules** (`Assets/DMZ.Legacy.LoginScreen`, `Assets/Project/Scripts/Utilities/ChangExternal`): separate repositories; runtime login UI already uses `Assets/Project/UI/Views/LoginView.prefab` in this repo.
- **Dynamic font asset clearing or TTF replacement**: dynamic font assets already keep `m_GetFontFeatures: 1` and are cleared cleanly by `DynamicFontAssetCleaner` (#155); no font assets or TTFs change.
- **Deleting legacy prefabs** in `Assets/Project/Prefabs/` or `Assets/Project/Scenes/UITest.unity`: they remain in the repo (and `BuildVersionData.prefab` is actively used in `Bootstrap.unity` and `Reboot.unity`); their TMP texts are updated uniformly unless Roman prefers limiting scope to active UI only.
- **Content and localization (`Localization/*.csv`)**: unchanged.
- **Production deploys**: pre-merge WebGL verification targets `dev.kruchaang.win` (the CCD content release and Cloudflare Pages `dev` deploy are Roman's steps).

## Capabilities

### New Capabilities
- `tmp-font-features`: TextMesh Pro text components across the project, `TMP Settings.asset`, and the Penpot/Views builders consistently enable OpenType `kern`, `mark`, and `mkmk` font features so Thai tone marks stack cleanly above upper vowels in the Editor and WebGL builds, enforced by EditMode tests.

### Modified Capabilities
<!-- No existing capability's requirements change; dynamic-font-assets already covers dynamic font asset clearing and glyph loading. -->

## Impact

- **Settings**: `Assets/TextMesh Pro/Resources/TMP Settings.asset` (1 line changed: `m_ActiveFontFeatures`).
- **Prefabs & scenes** (90 files, 325 non-stripped `TextMeshProUGUI` components):
  - `Assets/Project/UI/Components/` (30 prefabs, 82 components)
  - `Assets/Project/UI/Screens/` (22 prefabs, 164 components — 124 `6e72656b`, 40 `00000000`)
  - `Assets/Project/UI/Mascot/` (7 prefabs, 7 components)
  - `Assets/Project/UI/Views/` (4 prefabs, 9 own components; 47 stripped components inherit from base prefabs with 0 overrides)
  - `Assets/Project/Prefabs/` (26 prefabs, 62 components — 49 `6e72656b`, 13 legacy missing `m_ActiveFontFeatures`, including `Ui/BuildVersionData.prefab` used in `Bootstrap.unity` and `Reboot.unity`)
  - `Assets/Project/Scenes/UITest.unity` (1 component; `Bootstrap.unity`, `Game.unity`, `Reboot.unity`, and `DesignPreview.unity` hold 0 own TMP components and inherit from prefabs)
- **Editor code**: `Assets/Project/Scripts/Editor/DesignSystem/PenpotUiBuilder.cs`, `Assets/Project/Scripts/Editor/DesignSystem/DesignViewsBuilder.Popup.cs`.
- **Tests**: `Assets/Project/Tests/EditMode/Chang.Tests.EditMode.asmdef` (add `Unity.TextMeshPro` reference), new `Assets/Project/Tests/EditMode/TmpFontFeaturesTests.cs` (+ `.meta`).
- **Docs**: `Docs/ui-design-system.md` (Tests and Fonts sections).
- **Runtime code, font assets, TTFs, Addressables settings**: unchanged.
