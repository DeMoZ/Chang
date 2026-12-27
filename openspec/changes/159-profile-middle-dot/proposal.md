# Proposal

## Why

Issue [#159](https://github.com/DeMoZ/Chang/issues/159): on the Profile screen, the "Speaking as" cards show `ครับ · ผม` and `ค่ะ · ฉัน` with their middle dot `·` (U+00B7) on first render, but after switching the interface language (for example English → Russian → English) the dot is no longer drawn and the cards show `ครับ  ผม` and `ค่ะ  ฉัน`, while the romanised line below (`Kráp · Pǒm`, `Kâ · Chǎn`) keeps its dot and no TextMesh Pro missing-character warning is logged.

Root cause (found statically in the codebase):
- The Thai lines in `PolitenessCard.prefab` use `NotoSansThaiLooped-SemiBold SDF`, whose source TTF does not contain U+00B7 (`·`). TMP resolves `·` from its fallback `Prompt-SemiBold SDF` and spawns a runtime child GameObject with `TMP_SubMeshUI` under each Thai `TextMeshProUGUI` on first mesh generation. The romanised lines use `Prompt-Regular SDF` directly, which contains every character including U+00B7, so they never spawn a `TMP_SubMeshUI`.
- `DesignSelection` on `PolitenessCard` captures its selected/normal snapshots in `Awake()` (before TMP has rendered the cards and spawned `TMP_SubMeshUI`). When `ProfileController.OnChangeLanguageSubmitAsync` finishes switching the language, it calls `UpdateScreen()` → `ProfileView.SetGender(...)` → `genderSelection.Select(...)`. `DesignSelection.Paint` walks all children including the runtime-generated `TMP_SubMeshUI`, does not find it in the snapshot, and calls `SetActive(false)` on it—hiding `·` permanently while leaving its advance width intact.
- The exact same mechanism affects any `DesignSelection` whose labels use fallback fonts (such as `RepetitionView`'s Repeat mode segments `Words | Sentences | Mixed` and `LoginView`'s `Log in | Sign up` tabs when switched to Russian, where Cyrillic is rendered through `LiberationSans SDF - Fallback` via `TMP_SubMeshUI`), and is a latent hazard in `DesignStates.Collect` whenever a `DesignStates` component first builds its path cache after a `TMP_SubMeshUI` already exists.

## What Changes

- **Ignore TextMesh Pro sub-mesh children in `DesignSelection` and `DesignStates`**: skip any child carrying `TMP_SubMeshUI` when walking/collecting child transforms in `DesignSelection.Walk` and `DesignStates.Collect`, so TMP-owned runtime sub-meshes are never snapshotted, matched, recolored directly, or deactivated when selection/state looks are painted.
- **Add EditMode regression tests**: cover `DesignSelection` (including the real `ProfileView.prefab` "Speaking as" cards with `ForceMeshUpdate` generating `TMP_SubMeshUI` for `·`, plus repeated `Select` calls both when `TMP_SubMeshUI` appears after capture and when it already exists before capture) and `DesignStates` (first `Apply` after a `TMP_SubMeshUI` exists), while verifying that non-TMP extra design layers are still hidden as before.
- **Update documentation**: note in `Docs/ui-design-system.md` that `DesignSelection` and `DesignStates` skip runtime-generated `TMP_SubMeshUI` children so fallback glyphs stay visible across state/selection repaints, and list the new test class under Tests.
- **Verify in Editor and WebGL**: confirm in Unity Play mode and in a WebGL build (local and `dev.kruchaang.win` when deployed by Roman) that `ครับ · ผม` and `ค่ะ · ฉัน` keep their middle dot across repeated language switches (`English → Russian → English`) and gender switches, and that Russian Repeat mode segments keep their Cyrillic labels when tapped.

Out of scope:
- Changing font assets, TTF files, fallback chains, or `TMP Settings.asset` (U+00B7 already resolves cleanly via `Prompt-SemiBold SDF` fallback without warnings).
- Editing Penpot files, re-importing UI prefabs, or modifying `PolitenessCard.prefab` / `ProfileView.prefab` / `ProfileController.cs` (the bug is in the runtime `DesignSelection` / `DesignStates` traversal, not in the prefabs or profile screen logic).
- Content or localization CSV changes (`Assets/Resources/Localization/*.csv`).
- Missing glyphs for CJK/Lao/Hindi language names (#156) or stacked Thai tone marks (#157).
- Deploying to `staging.kruchaang.win` (not used in the release flow per `Docs/build-and-deploy.md`; pre-merge hosted WebGL verification uses `dev.kruchaang.win` with Roman running the CCD/Pages steps).

## Capabilities

### New Capabilities
- `design-system-states`: runtime state and selection painters (`DesignSelection`, `DesignStates`) preserve TextMesh Pro `TMP_SubMeshUI` fallback children across repaints, keeping fallback glyphs (including `·` on the Profile "Speaking as" cards and Cyrillic labels on segmented controls) visible after language switches and selection changes while still toggling design-owned layers.

### Modified Capabilities
<!-- None. Existing specs remain unchanged. -->

## Impact

- Runtime scripts: `Assets/Project/Scripts/UI/DesignSystem/DesignSelection.cs`, `Assets/Project/Scripts/UI/DesignSystem/DesignStates.cs`.
- Tests: new `Assets/Project/Tests/EditMode/DesignSystemSubMeshTests.cs` (+ `.meta`), and adding `"Unity.TextMeshPro"` to `Assets/Project/Tests/EditMode/Chang.Tests.EditMode.asmdef`.
- Docs: `Docs/ui-design-system.md` (Element states come from the design, Tests).
- Prefabs, scenes, font assets, localization CSVs, Zenject installers, and Addressables content: unchanged.
