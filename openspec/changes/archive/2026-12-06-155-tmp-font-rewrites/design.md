# Design

## Context

See proposal.md (Why) for the symptom. Facts this design relies on, measured on 2026-12-06 in a windowed Editor 6000.3.12f1 (WebGL target) or read from `Library/PackageCache/com.unity.ugui@8ccc29d23a79` (TextMesh Pro is part of `com.unity.ugui` in Unity 6):

### What TMP does with dynamic font assets

| Hook | Filter | What it clears | Saved |
|---|---|---|---|
| `EditorApplication.quitting` callback (`Editor/TMP/TMP_EditorResourceManager.cs`, registered by `[InitializeOnLoadMethod]`) | every `t:TMP_FontAsset`, population mode Dynamic or DynamicOS, `clearDynamicDataOnBuild`, `atlasTexture.width > 1`; logs `Clearing [<name>] dynamic font asset data.` | `ClearCharacterAndGlyphTablesInternal()`: glyph and character tables, used/free glyph rects, extra atlas textures destroyed, main atlas resized to 1x1 | by the Editor's save on quit |
| `TMP_PreBuildProcessor` (`IPreprocessBuildWithReport`, `callbackOrder` 0) | same, but `atlasTexture.width != 0`, so a 1x1 atlas is cleared and re-saved on every player build | same as above | during the build |

Neither clears `m_FontFeatureTable`. Only the public `TMP_FontAsset.ClearFontAssetData(bool setAtlasSizeToZero)` (also TMP's own **Reset** context menu on a font asset) clears it too: it calls `ClearCharacterAndGlyphTables()`, `ClearFontFeaturesTables()` (ligature, pair adjustment, mark-to-base, mark-to-mark records), `ClearAtlasTextures(setAtlasSizeToZero)` and `ReadFontAssetDefinition()`, then calls `ClearFallbackCharacterTable()` on every other loaded font asset (drops cached fallback characters from their in-memory lookup only, rebuilt on demand) and raises `TMPro_EventManager.ON_FONT_PROPERTY_CHANGED` (marks texts using the font for regeneration on their next update). `clearDynamicDataOnBuild` is an `internal` property; its serialized field is `m_ClearDynamicDataOnBuild`.

At runtime and in the Editor, adding a glyph to a dynamic font asset also fetches the OpenType features for it (`UpdateGSUBFontFeaturesForNewGlyphIndex`, then `UpdateGPOSFontFeaturesForNewlyAddedGlyphs`, which adds pair adjustment and, with the `TEXTCORE_FONT_ENGINE_1_5_OR_NEWER` define the Editor sets, mark-to-base and mark-to-mark records) when the font's `m_GetFontFeatures` and TMP Settings `m_GetFontFeaturesAtRuntime` are on. Both are on for all ten fonts and in `Assets/TextMesh Pro/Resources/TMP Settings.asset`. The features are fetched synchronously in the same text generation (`TextMeshPro`/`TextMeshProUGUI` call `TMP_FontAsset.UpdateFontAssetsInUpdateQueue()` right after parsing). So the feature table on disk is a cache of what some session rendered; that is why it drifts.

### The project's font assets

| Asset | Mode, Clear Dynamic Data On Build | Fallbacks | In the player build | Committed on `main` |
|---|---|---|---|---|
| `Assets/Project/Fonts/Resources/Fonts & Materials/Prompt-{Bold,Medium,Regular,SemiBold} SDF.asset` | Dynamic, on | none | yes (`Resources/`, 35–50 references each for Medium, Regular and SemiBold) | 1024x1024 atlas, 3–95 glyphs, up to 6,147 pair records |
| `…/NotoSansThaiLooped-{Bold,Medium,Regular,SemiBold} SDF.asset` | Dynamic, on | the Prompt asset of the same weight (for Latin) | yes | 1024x1024 atlas, 9–49 glyphs |
| `…/Charmonman-Bold SDF.asset` | Dynamic, on | none | yes | 1024x1024 atlas, 6 glyphs |
| `Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF - Fallback.asset` | Dynamic, on | none | yes | cleared (1x1), 62 pair records, `Texture2D` `serializedVersion: 3` |
| `Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset` (TMP default font) | Static, 250 characters, no Cyrillic | `LiberationSans SDF - Fallback` | yes (1.0 MB) | unchanged by this change |
| `Assets/Project/Fonts/Prompt/Thai/PromptLightThai SDF.asset` | Dynamic, **off** (`m_ClearDynamicDataOnBuild: 0`) | — | **no** (absent from the 2026-12-06 build report; referenced only by 13 older prefabs, see [PromptLightThai references](#promptlightthai-references)) | 1024x1024 atlas with 142 glyphs; **deleted by this change** (Decision 6) |

No font asset is in an Addressables group (the groups hold book configs, word images and word sounds), so Addressables content builds never carry these fonts, and they do not run `IPreprocessBuildWithReport` callbacks anyway. No package under `Library/PackageCache` has a dynamic TMP font asset.

Character coverage of the source TTFs (cmap read from the files): Prompt (all weights) 725 code points with all 87 Thai and Latin including Latin Extended/Vietnamese, **no Cyrillic**; Noto Sans Thai Looped 146 (Thai + a few Latin); Charmonman 723, no Cyrillic; `Assets/TextMesh Pro/Fonts/LiberationSans.ttf` 2,294 with 256 Cyrillic and no Thai. TMP looks for a missing character in the font, its fallbacks, TMP Settings' fallback list (empty) and then the default font asset with its fallbacks. So **Russian text renders from `LiberationSans SDF - Fallback`** (via the static `LiberationSans SDF`), which is why that dynamic asset is in scope.

### PromptLightThai references

Searched on 2026-12-06 (`grep -rl` over `Assets/`, `ProjectSettings/`, `Packages/`, both submodules included; C# code searched for the names `PromptLight`, `Prompt/Thai` and the prefab names):

- `PromptLightThai SDF.asset` (guid `7c6d68dc90ecf4048be9801052a5b9e7`; sub-assets: font `11400000`, material `PromptLightThai Atlas Material` `6477690967105048084`, atlas `Texture2D` `1099561218943936358`): referenced only by 13 prefabs, always as the pair `m_fontAsset: {fileID: 11400000, guid: 7c6d…, type: 2}` + `m_sharedMaterial: {fileID: 6477690967105048084, guid: 7c6d…, type: 2}` on a `TextMeshProUGUI` (41 pairs; `m_fontSharedMaterials` and `m_fontMaterials` are empty everywhere, no prefab override (`propertyPath`) or `.mat` preset references it, the atlas `fileID` is not referenced outside the asset). No code, no `Resources.Load`, no Addressables key, no string path, no `DesignTheme.asset` token and nothing in `Assets/Project/Scripts/Editor/DesignSystem/` names it (the Penpot importer builds only `Prompt-{Regular,Medium,SemiBold,Bold}` from `Prompt/Static/` into `Fonts/Resources/Fonts & Materials/`).
- `PromptLightThai.ttf` (guid `59ed943ef9c83c548bb1b22b808483d3`): referenced only by `PromptLightThai SDF.asset` (`m_SourceFontFile`, `m_SourceFontFileGUID`). Its `.meta` lists a fallback font guid `34f7b15d762d4034ca2372da9d7175bd` that no file in the project has (dangling). After the SDF asset is deleted, the TTF is unused.
- Build reachability: the build scenes are Bootstrap, Reboot and Game (`ProjectSettings/EditorBuildSettings.asset`); none of them, no Addressables group (`Assets/AddressableAssetsData/AssetGroups/`), no `Resources/` folder and no prefab under `Assets/Project/UI/` references any of the 13 prefabs or their parents. The only scene that does is `Assets/Project/Scenes/UITest.unity`, the UI sandbox outside the build (Docs/architecture.md, Docs/getting-started.md).

| Asset | Texts (pairs) | Referenced by | Used? | Action |
|---|---|---|---|---|
| `Assets/Project/Prefabs/LoadingScreen/LoadingScreen.prefab` | 2 (`15%`, `0 / 0 MB`) | nothing | dead | repoint to `Prompt-Regular SDF` |
| `Assets/Project/Prefabs/BookScreen/MainUI.prefab` | 4 (tab labels) | `UITest.unity` | sandbox only | repoint |
| `Assets/Project/Prefabs/ProfileScreen/ProfileView.prefab` | 12 (profile labels) | `MainUI.prefab` | sandbox only | repoint |
| `Assets/Project/Prefabs/RepetitionScreen/RepetitionView.prefab` | 3 | `MainUI.prefab` | sandbox only | repoint |
| `Assets/Project/Prefabs/RepetitionScreen/OverviewItem.prefab` | 2 | `RepetitionView.prefab` | sandbox only | repoint |
| `Assets/Project/Prefabs/RepetitionScreen/OverviewLogItem.prefab` | 5 | `RepetitionView.prefab` | sandbox only | repoint |
| `Assets/Project/Prefabs/Pages/PlayResultScreen.prefab` | 2 | `UITest.unity` | sandbox only | repoint |
| `Assets/Project/Prefabs/Pages/MatchWordsScreen.prefab` | 1 | `UITest.unity` | sandbox only | repoint |
| `Assets/Project/Prefabs/GameOverlay/VocabularyContinueView.prefab` | 1 | `GameOverlay/GameOverlayScreen.prefab` → `UITest.unity` | sandbox only | repoint |
| `Assets/Project/Prefabs/SelectToggle.prefab` | 2 | `Pages/DemonstrationWordScreen`, `Pages/MatchWordsScreen`, `Pages/SelectWordScreen` → `UITest.unity` | sandbox only | repoint |
| `Assets/Project/Prefabs/SentenceWordToggle.prefab` | 2 | `Pages/SentenceSelectWordScreen` → `UITest.unity` | sandbox only | repoint |
| `Assets/Project/Prefabs/Elements/QuestionWord.prefab` | 2 | `Pages/{DemonstrationWord,SelectWord,SentenceSelectWord}Screen` → `UITest.unity` | sandbox only | repoint |
| `Assets/Project/Prefabs/Elements/BtnPlayStop.prefab` | 3 | `Pages/{DemonstrationWord,SelectWord,SentenceSelectWord}Screen` → `UITest.unity` | sandbox only | repoint |
| `Assets/Project/Fonts/Prompt/Thai/PromptLightThai SDF.asset` (+ `.meta`) | — | the 13 prefabs above | no (not in the build) | **delete** |
| `Assets/Project/Fonts/Prompt/Thai/PromptLightThai.ttf` (+ `.meta`) | — | only `PromptLightThai SDF.asset` | unused after the deletion | **delete** |
| `Assets/Project/Fonts/Prompt/Thai.meta` (folder) | — | — | empty after the deletion | **delete** |

The texts are English placeholders, labels and digits (for example `Profile`, `Log out`, `15%`, `Tai word`, `'>'`); 9 of the 41 have `m_fontStyle: 1` (bold), all have `m_fontWeight: 400`.

### Measured WebGL build (Development, 2026-12-06, project state "cleared by TMP" plus one session's drift)

From the build report in the Editor log: the nine project SDF assets take 1,019.2 KB (Prompt-Medium 268.3, Prompt-Regular 250.9, Prompt-SemiBold 227.1, NotoSansThaiLooped-SemiBold 204.2, -Regular 38.6, -Medium 21.2, -Bold 4.9, Charmonman-Bold 2.1, Prompt-Bold 1.9 KB), `LiberationSans SDF - Fallback` 5.9 KB, i.e. almost entirely the kept feature tables (no 1024x1024 atlas is shipped). Source TTFs: 1,016 KB for the nine project fonts plus 344.5 KB `LiberationSans.ttf`; `LiberationSans SDF.asset` 1.0 MB. `.data` 13,921,858 bytes, `.wasm` 92,036,367 bytes.

The fully cleared files (made with `ClearFontAssetData(true)` + `EditorUtility.SetDirty` + `AssetDatabase.SaveAssetIfDirty` through `unity command eval`) are 6,464–6,599 bytes each (fallback 9,748 bytes), contain `m_GlyphTable: []`, `m_CharacterTable: []`, `m_UsedGlyphRects: []`, empty feature record lists and one 1x1 `Texture2D` (`serializedVersion: 4`), and survived a following quit byte for byte (TMP's quit hook skipped them because the atlas width is 1).

## Goals / Non-Goals

**Goals:**
- The state committed for the ten dynamic font assets is exactly the state Unity writes back on quit and before a player build, whatever a session rendered, so `git status` stays clean (specs: `dynamic-font-assets`, and the modified `editor-settings-assets` requirement).
- Use only TMP's public API and Unity's public Editor API; one small Editor file; no runtime code.
- Make the committed state checkable by an EditMode test.

**Non-Goals:**
- Changing which fonts the game uses, TMP Settings, fallback chains, atlas sizes or render modes.
- Pre-warming glyphs or measuring frame times; no change in rendering cost is expected (Decision 1).
- Deleting or redesigning the older prefabs that used `PromptLightThai SDF` or the `UITest.unity` sandbox (Decision 6 only repoints their font references).
- Screens, controllers, views or installers (`Docs/architecture.md`): this is Editor tooling with no runtime service, so nothing is bound in `ProjectInstaller`/`GameInstaller`.

## Decisions

### Decision 1: Commit the fully cleared state and enforce it on quit and before builds (option A+)

| Option | Font data in the WebGL build (uncompressed) | `.data` (Development, uncompressed) | First render of a new glyph | `git status` after a session |
|---|---|---|---|---|
| Today (`main`), and **A** (commit what TMP settles on) | 1,025 KB measured: kept feature tables, size depends on the session that last saved | 13,921,858 B measured | rasterized from the TTF on first use (atlases are empty in every build); its features fetched at the same time | A: changes whenever a session renders new glyph pairs (measured: +2,532 and +1,080 pair records after one build); today: 9,900 lines every quit |
| **A+** (chosen) | about 20 KB expected (empty tables, about 2 KB per asset) | about 12.9 MB expected (−1.0 MB), measured in tasks 2 and 7 | same as today | clean: quit and build write the same bytes that are committed |
| **B** (Clear Dynamic Data On Build off) | each 1024x1024 Alpha8 atlas with whatever glyphs the last saving session left: +9.25 MB raw (nine 1 MB atlases, one 0.25 MB), plus feature tables; mostly empty atlases compress well under Brotli, the rest does not | about 23 MB raw | the leftover glyphs are pre-rasterized, every other glyph as today | still changes whenever a session adds glyphs and saves (builds save assets) |
| **C** (static atlases for some fonts) | Thai + ASCII per weight needs roughly 1–2 MB raw (about 180 glyphs at the default sampling size); all 725 Prompt code points (Latin Extended for French, German, Vietnamese, Malay translations) need 2048x2048 = 4 MB per weight; nine fonts: 9–36 MB raw, minus about 1 MB of TTFs no longer needed | about 22–49 MB raw | no rasterization for covered characters; anything else (Cyrillic, new content characters) still goes through a dynamic fallback | clean for static assets; the dynamic fallbacks keep the same problem unless A+ also applies |

Why A+:
- It is the only option where the committed bytes are a fixed point of both TMP hooks, independent of what was rendered: it removes the one thing TMP leaves behind (the feature table) and the evidence shows the result survives a quit unchanged.
- It changes nothing in what the player renders: every build already starts with empty glyph tables and 1x1 atlases, and TMP fetches the features (including Thai mark-to-base and mark-to-mark positioning) per added glyph at runtime, as it already does for any glyph missing from the leftover table.
- It shrinks the WebGL download by the leftover feature tables (about 1 MB uncompressed in the measured build) instead of growing it like B and C, which matters for WebGL, the main platform.
- C would add megabytes to the download, needs atlas regeneration when fonts or content change, and still needs dynamic fallbacks for Cyrillic and translations; B keeps the churn and ships stale atlases.
- A alone is rejected by measurement (the feature table drifts).

Alternatives also rejected: hiding the files from git (`git update-index --assume-unchanged`, `.gitattributes` filters) is per checkout and hides real changes; disabling `Get Font Features` loses Thai mark positioning.

### Decision 2: One Editor class, `Assets/Project/Scripts/Editor/Build/DynamicFontAssetCleaner.cs`

Namespace `Chang.Editor.Build`, next to the other build preprocessors (`PlayerBuildEnvironment`, `WebGLBuildVersion`); the project's game code has no asmdef, so it compiles into `Assembly-CSharp-Editor`, which references `Unity.TextMeshPro`. No comments or XML docs (Roman's code-style rule).

- **Which assets:** `AssetDatabase.FindAssets("t:TMP_FontAsset", new[] { "Assets" })`, loaded as `TMP_FontAsset`; only population mode `Dynamic` or `DynamicOS` and `m_ClearDynamicDataOnBuild` true, read through `new SerializedObject(font).FindProperty("m_ClearDynamicDataOnBuild").boolValue` (the C# property is `internal`). Same rule as TMP's hooks, restricted to `Assets/` so package fonts are never touched. Today this matches exactly the ten assets in the proposal; the static `LiberationSans SDF` is skipped (the only dynamic asset with the flag off, `PromptLightThai SDF`, is deleted by Decision 6).
- **Fully cleared:** `glyphTable`, `characterTable`, `fontFeatureTable.glyphPairAdjustmentRecords`, `.MarkToBaseAdjustmentRecords`, `.MarkToMarkAdjustmentRecords` and `.ligatureRecords` are empty (null counts as empty), `atlasTextures` has one texture and `atlasTexture` is at most 1x1.
- **Clear:** for a font that is not fully cleared: `font.ClearFontAssetData(true)`, `EditorUtility.SetDirty(font)`, `AssetDatabase.SaveAssetIfDirty(font)`, and one log line `DynamicFontAssetCleaner: cleared <path>` (`UnityEngine.Debug.Log`, as in `PlayerBuildEnvironment`). A font that is already fully cleared is neither cleared nor saved, so an unused font's file is not touched.
- **On quit:** a static `[InitializeOnLoadMethod]` method subscribes the clear to `EditorApplication.quitting`. The order relative to TMP's own quitting callback does not matter: if TMP runs first, its partial clear leaves the feature table, so ours still clears and saves; if ours runs first, the atlas is 1x1 and TMP skips the asset.
- **Before a player build:** the class implements `IPreprocessBuildWithReport` with `callbackOrder` 1, so it runs after `TMP_PreBuildProcessor` (0) and has the last word: TMP's partial clear first, then ours finishes the feature tables and saves explicitly. This covers every player build (Chang/Build/WebGL, Chang/Build/Android APK, Build Profiles window).
- **Why `ClearFontAssetData(true)`:** it is public and is what TMP's own **Reset** menu uses; its side effects (in-memory fallback lookups dropped, `ON_FONT_PROPERTY_CHANGED`) only make loaded texts regenerate on their next Editor update, which does not happen before the Editor exits or inside `BuildPipeline.BuildPlayer` before the scenes are written. Task 7.2 (and 9.4) checks this with the build report (each font asset 4 kb or less). If the build report shows a font with data, the fallback is to clear only the four feature record lists in the build preprocessor through `SerializedObject` (`ClearArray`, `ApplyModifiedPropertiesWithoutUndo`) and leave the rest to TMP's own preprocessor; that is a design change for Roman, not for the executor.
- No menu item: a font saved with data (Editor crash, **Save Project** in a session) is repaired by the next quit.

### Decision 3: (superseded) `PromptLightThai SDF.asset`

The first version of this plan left it alone. Roman decided on 2026-12-06 to delete it in this change: see Decision 6.

### Decision 4: EditMode test reads the committed files, not the loaded assets

`Assets/Project/Tests/EditMode/DynamicFontAssetTests.cs` (assembly `Chang.Tests.EditMode`, which references only the test runner and `UnityEngine.UI`): the test cases are the paths from `AssetDatabase.FindAssets("t:TMP_FontAsset", new[] { "Assets" })` whose file text has `m_AtlasPopulationMode: 1` or `2` and `m_ClearDynamicDataOnBuild: 1`. For each it reads the file with `File.ReadAllText` and asserts the fully cleared markers of the spec (`m_GlyphTable: []`, `m_CharacterTable: []`, `m_UsedGlyphRects: []`, the four empty feature record lists, exactly one `--- !u!28 ` Texture2D object whose `m_Width` and `m_Height` are 1). A second test asserts that the ten known paths are among the checked ones. A third test, `PromptLightThai_IsRemovedAndUnreferenced`, asserts that `Assets/Project/Fonts/Prompt/Thai` does not exist and that no `.prefab`, `.unity`, `.asset` or `.mat` file under `Assets/` contains the guid of the removed font asset (`7c6d68dc90ecf4048be9801052a5b9e7`) or of its TTF (`59ed943ef9c83c548bb1b22b808483d3`); it reads about 260 files (about 14 MB once the fonts are cleared), well under a second. Reading the files (not the loaded `TMP_FontAsset`) keeps the test independent of what the current session rendered and needs no `Unity.TextMeshPro` reference. It fails on `main` (filled atlases, kept feature records) and passes after the change.

### Decision 5: Docs

- `Docs/ui-design-system.md` → **Fonts**: the dynamic fonts are committed fully cleared; `DynamicFontAssetCleaner` clears them on quit and before player builds (TMP's own clearing keeps the feature tables, the cause of #155); font files may show as modified while the Editor runs and are restored by the next quit, so never commit them from a running Editor (`DynamicFontAssetTests` catches it); Thai mark positioning relies on **Get Font Features at Runtime** (TMP Settings) and **Get Font Features** (font asset), keep both on; no project font has Cyrillic, Russian comes from TMP's default font fallback `LiberationSans SDF - Fallback`; a new dynamic font needs Clear Dynamic Data On Build on and is committed after one Editor quit; the old `PromptLightThai SDF` was removed and the older prefabs use `Prompt-Regular SDF`.
- `Docs/known-issues.md`: no change (no manual step remains).
- `Docs/build-and-deploy.md`, `Docs/architecture.md`: no change.

### Decision 6: Delete `PromptLightThai`, repoint its 41 texts to `Prompt-Regular SDF` by exact YAML replacement

**Alternative font.** `PromptLightThai.ttf` is Prompt **Light** (OS/2 `usWeightClass` 300, name `Prompt-Light`), 725 code points, the same set as every `Prompt/Static/Prompt-*.ttf` (87 Thai, Latin with Latin Extended, no Cyrillic). The design system has no Light: `PenpotImporter.Weights` is `Regular, Medium, SemiBold, Bold`, `DesignTheme.asset` has the tokens `Prompt/Regular|Medium|SemiBold|Bold` (a Penpot weight 300 would map to a `Prompt/Light` token that does not exist), and the redesigned prefabs in `Assets/Project/UI/` use Prompt Regular for 54 texts (Medium 80, SemiBold 86, Bold 4). The closest available weight is **`Prompt-Regular SDF`** (400), `Assets/Project/Fonts/Resources/Fonts & Materials/Prompt-Regular SDF.asset`, guid `85bb11c01949c453580d9e8e4ade57bc`, font object `11400000`, default material `Prompt-Regular SDF Material` `fileID: -5542999319264034988` (the font's `m_Material`). That material `fileID` is the same on `main` and in the fully cleared file made in session 3 (`ClearFontAssetData(true)` keeps the material sub-asset), so it survives the conversion in tasks section 5. Its Cyrillic falls back to `LiberationSans SDF - Fallback` like every project font. The texts get slightly heavier strokes and slightly wider advances; they are sandbox screens outside the build, so this is accepted without a layout pass.

**Both references per text.** A `TextMeshProUGUI` stores the font (`m_fontAsset`) and the material it renders with (`m_sharedMaterial`). Changing only the font would leave the old material whose `_MainTex` is the deleted atlas (missing material, wrong or invisible glyphs). Each pair becomes:

| Field | Before | After |
|---|---|---|
| `m_fontAsset` | `{fileID: 11400000, guid: 7c6d68dc90ecf4048be9801052a5b9e7, type: 2}` | `{fileID: 11400000, guid: 85bb11c01949c453580d9e8e4ade57bc, type: 2}` |
| `m_sharedMaterial` | `{fileID: 6477690967105048084, guid: 7c6d68dc90ecf4048be9801052a5b9e7, type: 2}` | `{fileID: -5542999319264034988, guid: 85bb11c01949c453580d9e8e4ade57bc, type: 2}` |

**Method: exact text replacement with the Editor closed**, not an Editor eval. All 41 references are these two literal strings, in plain (non-override) component blocks of text-serialized prefabs; a replacement of exactly these strings changes only those lines, leaves every other byte as it was (no prefab re-serialization noise), and needs no running Editor. An eval with `PrefabUtility.LoadPrefabContents` + `SerializedObject` + `SaveAsPrefabAsset` would re-serialize 13 prefabs and could add unrelated diff lines. The script asserts the per-file counts (table above) before writing, checks the target ids in `Prompt-Regular SDF.asset` first, and writes with the original line endings. Then the five files are deleted (`git rm` is not needed; the deletions are staged by path later). The next Editor open imports the changed prefabs and the deletions.

**Verification:** with the Editor closed, `grep -rl` for both old guids over `Assets ProjectSettings Packages` prints nothing and the new pair appears 41 times; in the next Editor session an eval opens each of the 13 prefabs with `PrefabUtility.LoadPrefabContents` (nothing is saved) and, for every `TMP_Text` in it, checks through `SerializedObject` that `m_fontAsset` and `m_sharedMaterial` are neither null nor missing, that every text on `Prompt-Regular SDF` (at least the 41 former PromptLightThai texts) has that font's `material`, and that `ForceMeshUpdate(true, true)` produces no missing-glyph character; the EditMode test `PromptLightThai_IsRemovedAndUnreferenced` passes; `UITest.unity` in Play mode shows its old screens with real glyphs (screenshot, informational, because the sandbox shows only some screens at start).

### Decision 7: Pre-merge check on `dev.kruchaang.win`

Facts (Docs/build-and-deploy.md, `WebGLBuild.cs`, `ContentRelease.cs`, the Addressables package source):

- Cloudflare Pages project `kruchaang`, one label per environment; `--branch dev` serves `dev.kruchaang.win` (Cloudflare Access, Testers policy). `staging.kruchaang.win` exists but is not deployed and its CCD buckets are promotion-only with no promote path in `ContentRelease`, so it cannot be used without new CCD work; the pre-merge check uses `dev`. The deploy command printed by `WebGLBuild` and documented is `npx wrangler pages deploy Builds/WebGL/Chang --project-name kruchaang --branch dev` (run from the worktree).
- `m_BuildAddressablesWithPlayerBuild: 0`: a player build copies the last local Addressables build of the checkout (`Library/com.unity.addressables/aa/WebGL`: `settings.json`, local catalog, the local `monoscripts` bundle) into `StreamingAssets/aa`. This worktree has none (the 404 on `StreamingAssets/aa/settings.json`).
- At runtime the client reads the remote catalog of the environment (`catalog_<bundleVersion>.json` from the CCD `live` release) whenever its hash differs from the local one, and that catalog names the local `monoscripts` bundle it was built with. Addressables names that bundle `<Hash128(project folder name)>_monoscripts_<hash>.bundle` (`BuildScriptPackedMode.GetProjectName()` = the checkout folder name, `m_MonoScriptBundleNaming: 0` = ProjectName). On 2026-12-06 the dev `live` catalog names `843b2512dc32c17274af7bb7adb6c1eb_monoscripts_8018745d8a1ee7a577b3d47290090750.bundle` (read with a plain GET of the public client API); the main checkout's Oct 20 build has `c020b235…_monoscripts_….bundle`. A content build in the folder `tmp-font-rewrites` gets another prefix, so a local-only content build (Addressables Groups → Build → New Build → Default Build Script, which uploads nothing and changes no profile) still gives a client that fails with "Failed to load the game" on dev: the dev catalog asks for a bundle the client does not have (Docs, Release troubleshooting).
- So a dev-checkable client needs the release flow steps 2 and 3 from this worktree: **Chang/Content/Build & Release to dev** (CCD upload, moves dev `live`), then **Chang/Build/WebGL Release**, then the Pages deploy. The content itself is unchanged by this branch.

Split of the steps (Roman's constraint for this change: agents run no CCD action, content build, profile change or deploy):

| Step | Who | How |
|---|---|---|
| Open the Editor of this worktree, check it is signed in (`CloudProjectSettings.userName`, `projectId`) | agent | windowed Editor, eval |
| Build & Release to dev | **Roman** | one-line block: `unity command menu --project-path /Users/roman/orca/workspaces/Chang/tmp-font-rewrites "Chang/Content/Build & Release to dev"` (or the menu in the open Editor) |
| Check the release line in the Editor log, the local `settings.json`, the `monoscripts` name against the dev `live` catalog (GET only), `git status` | agent | log grep, curl GET |
| Chang/Build/WebGL Release | agent | `unity command menu` |
| Pages deploy to `dev` | **Roman** | one-line block: `npx wrangler pages deploy /Users/roman/orca/workspaces/Chang/tmp-font-rewrites/Builds/WebGL/Chang --project-name kruchaang --branch dev` (the documented command with the absolute path, so it works from any directory) |
| Verify `https://dev.kruchaang.win/` | agent | Orca's browser |

Each Roman step ends the executor's run: its report ends with the command block, the caller relays it, Roman runs it and reports back, and the next run continues with the following task. The Build & Release and the deploy should follow each other closely: between them the dev client deployed before (built in another checkout) cannot load the new dev catalog.

Verification on the page: the deployed build is this one (the `Build/*.data*` file name in the page equals the local one, file names are content hashes); after **Play** the login screen shows `ช้าง`, `สวัสดี!…` and the English texts with marks above their letters; signing in as guest, Profile → Language lists `Русский` in Cyrillic, and after choosing it the tab bar shows `Слова`, `Предложения`, `Повторы`, `Профиль` (keys `Lobby.Tab.*` in `Assets/Resources/Localization/Lobby.csv`); one lesson shows Thai words with tone marks and upper/lower vowels placed; the console (captured by a hook installed before **Play**) has no `font asset or any potential fallbacks` warning and no TextMesh Pro error.

## Risks / Trade-offs

- [`ON_FONT_PROPERTY_CHANGED` from `ClearFontAssetData` makes texts re-add glyphs before the build serializes the fonts] → the build report check in tasks 7.2 and 9.4 (each of the ten assets 4 kb or less); if it fails, stop and report (Decision 2 fallback).
- [A Unity or TMP upgrade re-serializes the cleared assets once, as `Texture2D` 3 → 4 did] → the diff is inspected, the test must still pass, and the re-serialized files are committed once.
- [**Save Project** or an Addressables build during a session writes fonts with data] → visible in `git status` only while the Editor runs; the next quit restores the committed bytes; Docs say not to commit fonts from a running Editor; the EditMode test fails if it happens.
- [Editor crash or kill leaves fonts saved with data] → the next open and quit repairs them; `git restore` of the two font folders with the Editor closed also works.
- [Someone turns off Get Font Features (font) or Get Font Features at Runtime (TMP Settings)] → Thai marks lose their positioning in builds, because no features are shipped any more; Docs name both settings.
- [Runtime cost] → none added: features are fetched per added glyph today too (for every glyph not in the leftover table); loading has about 1 MB less to deserialize.
- [Other checkouts still have the old rewrites in their working tree] → `git restore` the two font folders before merging `main`; afterwards their quits are clean.
- [Quit time] → one `FindAssets` over `Assets/` and loading ten small assets; milliseconds.
- [A reference to `PromptLightThai` that the text search cannot see (for example an asset bundle built outside the project, or an Editor preference)] → none found in code, settings or packages; the EditMode test and the Editor's missing-reference check in task 5.3 catch any asset reference; anything else shows as a missing font in the sandbox only.
- [The old prefabs look slightly different (Regular instead of Light)] → they are sandbox screens outside the build; accepted.
- [Dev `live` moves during the pre-merge check] → the dev client deployed before stops loading until the new client is deployed; other sessions that release to dev in between break this check. Roman runs the two steps close together and decides the timing.
- [Build & Release needs the Editor signed in to Unity] → a `401` on `genesis-token-exchange` needs `unity auth login` and an Editor restart (Docs, Release troubleshooting); that is Roman's step.
- [Cloudflare Access on `dev.kruchaang.win`] → if Orca's browser shows the Access sign-in page, the agent stops and asks Roman to sign in there; it never types an email or code.

## Migration Plan

1. Before the merge: the dev check of Decision 7 (one dev content release and one dev deploy, Roman's steps). Merging needs nothing on the server, CCD or Cloudflare; production gets the change with the next normal release.
2. In every other checkout: close Unity, `git restore` the two font folders if they show changes, then merge or pull `main`. The next Editor quit leaves them clean.
3. Rollback: revert the merge commit; the fonts return to `main`'s filled state and TMP's rewrites come back. No data migration.

## Open Questions

- The profile language list shows display names in Chinese, Japanese, Korean, Lao (`ລາວ`) and Hindi (`हिन्दी`) (`Assets/Project/Resources/LanguagesConfig.asset`; `Lobby.csv` also has a Lao column), and none of the project fonts nor `LiberationSans` cover those scripts, with TMP Settings' fallback list empty. They most likely render as missing-glyph boxes today. Not verified and not in scope; Roman decides whether this becomes an issue. The dev check may show them; they are reported, not counted as a failure.
- Whether the older prefabs in `Assets/Project/Prefabs/` and the `UITest.unity` sandbox are still wanted at all (they now use `Prompt-Regular SDF`); a separate cleanup if not.
