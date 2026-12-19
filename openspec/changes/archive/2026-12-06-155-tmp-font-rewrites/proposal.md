# Proposal

## Why

Issue [#155](https://github.com/DeMoZ/Chang/issues/155): every Unity Editor session rewrites the dynamic TextMesh Pro font assets, so `git status` is never clean after the Editor is closed, and every agent worktree has to `git restore` about 9,900 font lines. Measured on 2026-12-06 (Unity 6000.3.12f1, windowed Editor):

- The rewrite happens when the Editor **quits** (TMP's `EditorApplication.quitting` callback) and when a **player build** starts (TMP's build preprocessor), not on open. Both clear the glyph and character tables and shrink the atlas to 1x1, but keep the OpenType font feature table (`m_FontFeatureTable`: pair adjustment, mark-to-base, mark-to-mark, ligature records).
- `main` has the 9 project fonts committed with 1024x1024 atlases left over from some session, so the first quit always rewrites them.
- Committing the state TMP settles on is not enough: the kept feature table grows with whatever glyphs a session or a build renders (Prompt-Regular +2,532 and Prompt-SemiBold +1,080 pair records after one WebGL build), so the files keep changing.
- `LiberationSans SDF - Fallback.asset` is already cleared, but every build re-saves it, which upgrades its atlas `Texture2D` from `serializedVersion: 3` to `4` once.

## What Changes

- **Commit the dynamic font assets fully cleared**: no glyphs, no characters, no font feature records, one 1x1 atlas. This applies to the 9 assets in `Assets/Project/Fonts/Resources/Fonts & Materials/` (Charmonman-Bold, NotoSansThaiLooped-Bold/-Medium/-Regular/-SemiBold, Prompt-Bold/-Medium/-Regular/-SemiBold `SDF.asset`) and to `Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF - Fallback.asset`, including its one-time `Texture2D` `serializedVersion: 4` upgrade. Each file shrinks from 2.1–4.7 MB to about 6.5 KB (fallback about 9.7 KB).
- **Add a small Editor script** that does the same full clear (TMP's public `ClearFontAssetData(true)`, feature tables included) for every dynamic font asset under `Assets/` with **Clear Dynamic Data On Build** on. It runs when the Editor quits and before every player build, and saves a font asset only when it is not already fully cleared. This is the state Unity then settles on, whatever a session renders.
- **Add an EditMode test** that fails when a dynamic font asset with Clear Dynamic Data On Build is committed with any glyph, character, font feature record or a larger atlas.
- **Docs:** `Docs/ui-design-system.md` → Fonts explains how the dynamic fonts are stored and cleared, where Cyrillic comes from, and the rules for adding a new font.
- **Remove the old `PromptLightThai` font** (Roman's decision, 2026-12-06): delete `Assets/Project/Fonts/Prompt/Thai/` (`PromptLightThai SDF.asset`, its source `PromptLightThai.ttf`, their `.meta` files and the folder's `.meta`). It was a dynamic font with Clear Dynamic Data On Build **off** (3 MB with a filled atlas), not in the player build, and referenced only by 41 TextMesh Pro texts in 13 older prefabs under `Assets/Project/Prefabs/` that are reachable only from the `UITest.unity` sandbox (or from nothing). Those texts are switched to `Prompt-Regular SDF` (same Prompt family and script coverage, the closest weight the design system has: 400 instead of 300) together with its own material, by exact YAML reference replacement with the Editor closed (design.md Decision 6). No prefab is deleted. The EditMode test also fails if anything references the removed font again.
- **Pre-merge check on `dev.kruchaang.win`** (design.md Decision 7): after the local acceptance, a WebGL Release build of this branch is deployed to the Cloudflare Pages branch `dev` and checked in Orca's browser (login screen Thai + English, Russian UI, a lesson with Thai marks, no TMP missing-character warnings). The two steps that touch shared services are Roman's own, given to him as one-line command blocks: **Chang/Content/Build & Release to dev** (CCD; needed because a client build only runs against the content release built in the same checkout) and the `npx wrangler pages deploy … --branch dev` deploy. The agent builds the client and verifies the page.
- Text rendering does not change: builds already start with empty glyph tables and 1x1 atlases (TMP's build preprocessor clears them), and TMP reads the font features from the font file for each glyph it adds at runtime (`Get Font Features at Runtime` is on in TMP Settings). The WebGL build gets smaller, because the leftover feature tables (about 1 MB uncompressed in the 2026-12-06 build) are no longer shipped.

Options compared in design.md (Decision 1): (A) commit the state TMP settles on, (A+) commit the fully cleared state plus the clearing script (**chosen**), (B) turn Clear Dynamic Data On Build off, (C) static atlases.

Out of scope:
- The static `LiberationSans SDF.asset` (TMP's default font, 1 MB in the build) and TMP Settings (`Assets/TextMesh Pro/Resources/TMP Settings.asset`) are unchanged.
- Fonts or fallbacks for scripts no project font covers (Chinese, Japanese, Korean language names in the profile language list): reported to Roman as an open question, not fixed here.
- Addressables content and its settings: no font asset is in an Addressables group, so content builds do not carry these fonts; no group, profile or content change. Agents run no CCD action, Addressables content build, profile change or Cloudflare deploy; the one dev content release and the dev deploy for the pre-merge check are Roman's steps.
- Deleting the older prefabs that used `PromptLightThai` (they stay, pointed at `Prompt-Regular SDF`), and the `UITest.unity` sandbox.
- The `staging` environment (`staging.kruchaang.win`): not used in the release flow (Docs/build-and-deploy.md), so the pre-merge check uses `dev`.
- Other files the Editor may rewrite (`ProjectSettings/Packages/com.unity.connect.share/Settings.json` after a build): restored after each build, not changed by this change.
- Content and localization (`Localization/*.csv`): unchanged.

## Capabilities

### New Capabilities
- `dynamic-font-assets`: the dynamic TextMesh Pro font assets are stored fully cleared, Editor sessions and player builds leave them unchanged on disk, the unused `PromptLightThai` font is removed with no reference left, and Thai, English and Russian text still render in the Editor and in a WebGL build on `dev.kruchaang.win`.

### Modified Capabilities
- `editor-settings-assets`: the requirement "Opening a fresh checkout leaves the working tree clean" loses its exception for the known TextMesh Pro font rewrites; opening and quitting the Editor must leave `git status` empty with no font exception.

## Impact

- New: `Assets/Project/Scripts/Editor/Build/DynamicFontAssetCleaner.cs` (+ `.meta`), `Assets/Project/Tests/EditMode/DynamicFontAssetTests.cs` (+ `.meta`).
- Rewritten (fully cleared): the 9 `SDF.asset` files in `Assets/Project/Fonts/Resources/Fonts & Materials/` and `Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF - Fallback.asset`. Their `.meta` files, materials and the source TTFs do not change.
- Docs: `Docs/ui-design-system.md` (Fonts section). `Docs/known-issues.md` does not change: no manual step remains, because the next Editor quit also repairs a font that a crashed session left saved with data.
- Deleted: `Assets/Project/Fonts/Prompt/Thai.meta`, `Assets/Project/Fonts/Prompt/Thai/PromptLightThai SDF.asset` (+ `.meta`), `Assets/Project/Fonts/Prompt/Thai/PromptLightThai.ttf` (+ `.meta`).
- Changed references only (font asset and material of 41 TMP texts, no other line): 13 prefabs under `Assets/Project/Prefabs/` (`SentenceWordToggle`, `SelectToggle`, `GameOverlay/VocabularyContinueView`, `Elements/QuestionWord`, `Elements/BtnPlayStop`, `Pages/PlayResultScreen`, `Pages/MatchWordsScreen`, `RepetitionScreen/RepetitionView`, `RepetitionScreen/OverviewItem`, `RepetitionScreen/OverviewLogItem`, `LoadingScreen/LoadingScreen`, `ProfileScreen/ProfileView`, `BookScreen/MainUI`). None is in the build scenes, an Addressables group or `Resources/`.
- Runtime code, build scenes, the redesigned prefabs in `Assets/Project/UI/` and Addressables settings: no change. The WebGL `.data` file gets smaller by the size of the leftover feature tables (measured in tasks).
- Shared services, Roman's steps only: one CCD content release to `dev` (moves dev `live`; the dev client deployed before it stops loading until the new client is deployed) and one Cloudflare Pages deploy to the `dev` branch.
- Other checkouts: after merging `main`, their next Editor quit leaves the fonts clean; a checkout with font rewrites still in its working tree should `git restore` them before merging.
