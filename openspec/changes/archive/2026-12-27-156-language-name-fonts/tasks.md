# Tasks

Worktree `WT=/Users/roman/orca/workspaces/Chang/issue-156-cjk-font-coverage`, branch `DeMoZ/issue-156-cjk-font-coverage` (issue #156). All paths below are relative to `WT`. `SCR` is the executor's own session scratchpad directory (absolute path); logs, screenshots, and measurements go there, except the section 8 Editor log (`Logs/editor-dev1.log`, ignored by git), which must survive between executor runs.

Rules for the whole change:
- Unity is always the normal **windowed** Editor `6000.3.12f1`. Never `-batchmode`, never `-nographics`, never `-quit`/`-executeMethod`, never `unity test` (starts its own batch Editor), and never `unity run`/`unity build`.
- Git: check `git status -sb` before every git command that changes anything; one git command per call (no `&&`/`;` chains, no `git -C`); stage only the paths named in a task (never `git add -A` / `.` / `commit -a`); check `git diff --cached --stat` before every commit; commit messages in English with no AI attribution; never commit to `main`, never force push.
- Forbidden for the executor: CCD actions (`Chang/Content` menus, Build & Release, Promote), Addressables content builds or profile changes, Cloudflare/`wrangler` deploys, editing `Assets/Resources/Localization/*.csv`, editing `Assets/Project/Resources/LanguagesConfig.asset`, and editing prefabs or scenes. The CCD release and Cloudflare deploy in section 8 are Roman's: the executor ends its run with the one-line command block and never runs them.
- Never print full process command lines (`ps … command`, `pgrep -fl`, `pgrep -a`): Unity Hub passes an access token in argv. Only count processes (`pgrep -f "Unity.app/Contents/MacOS/Unity" | wc -l`).
- Code style: no comments and no XML docs in new C# files; no blank-line or whitespace noise in diffs.

## Editor driving notes (reference, not tracked)

- `FONTS1="Assets/Project/Fonts/Resources/Fonts & Materials"`, `FONTS2="Assets/TextMesh Pro/Resources/Fonts & Materials"`. Clean check: `git status --porcelain -- "$FONTS1" "$FONTS2"` must print nothing after Editor quit.
- Before every Editor launch: `pgrep -f "Unity.app/Contents/MacOS/Unity" | wc -l` must print `0`. If not, stop and report (never kill another Editor).
- Launch windowed Editor in background: `/Applications/Unity/Hub/Editor/6000.3.12f1/Unity.app/Contents/MacOS/Unity -projectPath /Users/roman/orca/workspaces/Chang/issue-156-cjk-font-coverage -buildTarget WebGL -logFile <SCR>/editor-<name>.log`. For section 8 (survives across runs): `open -n -a "/Applications/Unity/Hub/Editor/6000.3.12f1/Unity.app" --args -projectPath /Users/roman/orca/workspaces/Chang/issue-156-cjk-font-coverage -buildTarget WebGL -logFile /Users/roman/orca/workspaces/Chang/issue-156-cjk-font-coverage/Logs/editor-dev1.log`.
- Drive with `unity command eval --project-path /Users/roman/orca/workspaces/Chang/issue-156-cjk-font-coverage --caller plugin --skill unity-cli '<C#>'` and `unity command menu --project-path /Users/roman/orca/workspaces/Chang/issue-156-cjk-font-coverage "<Menu>"`.
- After every player build: `git restore -- ProjectSettings/Packages/com.unity.connect.share/Settings.json` if `git status --porcelain` lists it.
- Fully-cleared check for all 15 dynamic font assets (run from `WT`, must print `15 files, bad: none`):

  ```bash
  python3 -I -c 'import glob,os;fs=sorted(glob.glob("Assets/Project/Fonts/Resources/Fonts & Materials/*.asset"))+["Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF - Fallback.asset"];ks=["m_GlyphTable: []","m_CharacterTable: []","m_UsedGlyphRects: []","m_LigatureSubstitutionRecords: []","m_GlyphPairAdjustmentRecords: []","m_MarkToBaseAdjustmentRecords: []","m_MarkToMarkAdjustmentRecords: []","\n  m_Width: 1\n  m_Height: 1\n"];bad=[(os.path.basename(f),[k.strip() for k in ks if k not in t]+(["texture count"] if t.count("--- !u!28 ")!=1 else [])+(["size"] if len(t)>16384 else [])) for f in fs for t in [open(f,encoding="utf-8").read()]];bad=[b for b in bad if b[1]];print(len(fs),"files,","bad:",bad if bad else "none")'
  ```

- Build report font grep: `grep -E "SDF\.asset|\.ttf|Complete build size" <log>`.

## 1. Preconditions and baseline WebGL measurement

- [x] 1.1 Check workspace and tools: `git status -sb` shows `## DeMoZ/issue-156-cjk-font-coverage`, `git status --porcelain` lists nothing outside `openspec/changes/156-language-name-fonts/`, `git submodule status` shows no leading `-`, `which hb-subset brotli` finds both binaries, and `pgrep -f "Unity.app/Contents/MacOS/Unity" | wc -l` prints `0`. Verify: all checks pass; otherwise stop and report
- [x] 1.2 Baseline WebGL Development build (before font changes): launch windowed Editor (`<name>` = `baseline`), wait until ready (`grep -c "error CS"` is `0`), run **Chang/Build/WebGL Development**, wait for `WebGL build … done:`, record `stat -f "%z %N" Builds/WebGL/Chang/Build/*` and `grep -E "SDF\.asset|\.ttf|Complete build size" <SCR>/editor-baseline.log` into `<SCR>/baseline.txt`, quit Editor, and restore `ProjectSettings/Packages/com.unity.connect.share/Settings.json` if listed. Verify: baseline `.data` byte size and font lines are recorded in `<SCR>/baseline.txt` and `git status --porcelain` lists nothing outside `openspec/changes/156-language-name-fonts/`
  - Measured baseline Development `.data`: **13,761,210 B** (`b0e9ad374b62c488f89ebf99513f3830.data`, 0 fallback TTFs bundled)

## 2. Reproducible fallback font subsetting (design.md Decisions 1, 2, 5)

- [x] 2.1 Write `Tools/Fonts/subset_fallbacks.py` (Python 3 stdlib + `hb-subset`): downloads pinned official SIL OFL Noto Sans source TTFs (`NotoSansSC`, `NotoSansTC`, `NotoSansJP`, `NotoSansKR`, `NotoSansLao`) and `OFL.txt` into a cache directory outside the repo (`/tmp/chang-noto-sources/` or `--cache-dir`), reads `Assets/Project/Resources/LanguagesConfig.asset`, `Assets/Resources/Localization/*.csv`, and the existing project TTF cmaps (`Prompt-Regular.ttf`, `NotoSansThaiLooped-Regular.ttf`, `LiberationSans.ttf`), computes the disjoint uncovered code-point sets (`SC`, `TC-only`, `JP-only`, `KR`, `Lao`), instances and subsets the 4 CJK TTFs (`hb-subset --variations=wght=400 --layout-features=*`), copies full static `NotoSansLao-Regular.ttf` (instanced to `wght=400` if variable) and `OFL.txt` into `Assets/Project/Fonts/Fallback/`, asserts zero Cyrillic (`U+0400`–`U+04FF`) in all 5 output TTFs, prints raw and Brotli byte sizes, and supports `--check` and `--names-only`. Verify: `python3 Tools/Fonts/subset_fallbacks.py` runs cleanly, creates the 5 TTFs + `OFL.txt` under `Assets/Project/Fonts/Fallback/`, and `python3 Tools/Fonts/subset_fallbacks.py --check` exits 0 with 0 missing enabled language-name/CSV code points and 0 Cyrillic overlap; record per-file glyph counts, raw bytes, and Brotli bytes in this task's note
  - Measured (`google/fonts` commit `d50d12f162efc7bde4ce60f64b03949c56c9f317`, `hb-subset 15.2.0`, `brotli -q 11`):
    - `NotoSansSC-Regular-Subset.ttf`: 548 codepts / 567 glyphs / 147,264 B raw / 95,344 B Brotli
    - `NotoSansTC-Regular-Subset.ttf`: 209 codepts / 210 glyphs / 79,228 B raw / 50,479 B Brotli
    - `NotoSansJP-Regular-Subset.ttf`: 256 codepts / 537 glyphs / 161,512 B raw / 79,789 B Brotli
    - `NotoSansKR-Regular-Subset.ttf`: 380 codepts / 381 glyphs / 58,348 B raw / 29,188 B Brotli
    - `NotoSansLao-Regular.ttf` (instanced `wdth=100,wght=400` from `NotoSansLao[wdth,wght].ttf`): 421 codepts / 464 glyphs / 48,264 B raw / 24,128 B Brotli
    - Total: 494,616 B raw / 278,928 B Brotli; `--check` passed (0 missing chars, 0 Cyrillic overlap, CJK subsets disjoint)

## 3. EditMode tests (design.md Decision 6)

- [x] 3.1 Update `Assets/Project/Tests/EditMode/DynamicFontAssetTests.cs`: add the five new `Assets/Project/Fonts/Resources/Fonts & Materials/NotoSans{SC,TC,JP,KR,Lao}-Fallback SDF.asset` paths to `KnownFonts` (15 paths total). Verify: diff touches only `KnownFonts` in `DynamicFontAssetTests.cs` with no comments or whitespace noise
- [x] 3.2 Write `Assets/Project/Tests/EditMode/LanguageFontCoverageTests.cs` (namespace `Chang.Tests.EditMode`, no comments, no asmdef changes): reads `Assets/Project/Resources/LanguagesConfig.asset`, `Assets/Resources/Localization/*.csv`, `Assets/TextMesh Pro/Resources/TMP Settings.asset`, referenced `TMP_FontAsset` YAML files, and TTF binary `cmap` tables (formats 4 and 12) directly from disk without mutating font assets; implements `EnabledLanguageNames_AreCoveredByTmpFontChain`, `EnabledLocalizationCsvs_AreCoveredByTmpFontChain`, and `GlobalFallbackFonts_DoNotOverlapCyrillic`. Verify: file compiles cleanly in section 4 and fails on the unwired `TMP Settings.asset` before 4.2, then passes after 4.2

## 4. Create dynamic TMP fallback assets and wire `TMP Settings.asset` (design.md Decision 3)

- [x] 4.1 Launch windowed Editor (`<name>` = `setup`), wait until ready (`grep -c "error CS"` is `0`). Run EditMode tests through Unity Pipeline before wiring `TMP Settings.asset` to confirm `EnabledLanguageNames_AreCoveredByTmpFontChain` and `EnabledLocalizationCsvs_AreCoveredByTmpFontChain` fail as expected (red baseline). Verify: 0 compile errors and expected coverage test failures logged
  - Red baseline: 53 total, 50 passed, 3 failed (`KnownDynamicFonts_AreChecked`, `EnabledLanguageNames_AreCoveredByTmpFontChain`, `EnabledLocalizationCsvs_AreCoveredByTmpFontChain`); fixed `\s*` → `[ \t]*` regex bug in `LanguageFontCoverageTests.cs` so Russian Cyrillic resolved via `LiberationSans SDF - Fallback`, re-ran `LanguageFontCoverageTests`: 3 total, 1 passed (`GlobalFallbackFonts_DoNotOverlapCyrillic`), 2 failed on exactly SC/TC/JP/KR/Lao
- [x] 4.2 In the open Editor via eval, create the 5 dynamic `TMP_FontAsset` files under `Assets/Project/Fonts/Resources/Fonts & Materials/` from `Assets/Project/Fonts/Fallback/*.ttf` (`NotoSansSC-Fallback SDF.asset`, `NotoSansTC-Fallback SDF.asset`, `NotoSansJP-Fallback SDF.asset`, `NotoSansKR-Fallback SDF.asset` at point size 64, padding 6, `SDFAA`, 512×512; `NotoSansLao-Fallback SDF.asset` at point size 90, padding 9, `SDFAA`, 512×512; all with `isMultiAtlasTexturesEnabled = true`, `m_GetFontFeatures = true`, `m_ClearDynamicDataOnBuild = true`, material and atlas sub-assets added and cleared with `ClearFontAssetData(true)`), and populate `Assets/TextMesh Pro/Resources/TMP Settings.asset` `m_fallbackFontAssets` in order `[SC, TC, JP, KR, Lao]`, then save only those assets. Verify: `git diff Assets/TextMesh Pro/Resources/TMP Settings.asset` changes only `m_fallbackFontAssets`
- [x] 4.3 Quit the Editor so `DynamicFontAssetCleaner` runs on quit. Verify: the fully-cleared check prints `15 files, bad: none`; `git status --porcelain` lists only the intended new/modified files (`Tools/Fonts/subset_fallbacks.py`, `Assets/Project/Fonts/Fallback/*`, the 5 new `SDF.asset` + `.meta` files, `TMP Settings.asset`, `DynamicFontAssetTests.cs`, `LanguageFontCoverageTests.cs` + `.meta`, and the change folder); no existing font asset under `$FONTS1` or `$FONTS2` is modified

## 5. Editor acceptance: tests, Play mode rendering, and clean quit (Editor session 2)

- [x] 5.1 Launch windowed Editor (`<name>` = `verify`), wait until ready (`grep -c "error CS"` is `0`), and run all EditMode tests via Unity Pipeline. Verify: 100% of EditMode tests pass, including all 15 `DynamicFont_IsCommittedFullyCleared` cases, `KnownDynamicFonts_AreChecked`, `PromptLightThai_IsRemovedAndUnreferenced`, `EnabledLanguageNames_AreCoveredByTmpFontChain`, `EnabledLocalizationCsvs_AreCoveredByTmpFontChain`, and `GlobalFallbackFonts_DoNotOverlapCyrillic`; record test counts in this task's note
  - EditMode test results: **58 total, 58 passed, 0 failed, 0 skipped, 0 inconclusive** (9.18 s)
- [x] 5.2 Enter Play mode on `Bootstrap.unity`. Via eval, create a temporary overlay Canvas rendering: (a) all 12 enabled `DisplayName` strings from `LanguagesConfig.asset` with both `Prompt-Regular SDF` and `Prompt-SemiBold SDF`, (b) sampled UI strings from `Lobby.csv` in `ChineseSimplified`, `ChineseTraditional`, `Korean`, `Japanese`, and `Lao` (`单词 句子 复习 个人资料`, `單字 複習 個人檔案`, `단어 문장 복습 프로필`, `単語 文 復習 プロフィール`, `ຄຳສັບ ປະໂຫຍກ ທົບທວນ ໂປຣໄຟລ໌`), and (c) non-regression strings `Hello ช้าง สวัสดี Tiếng Việt Привет мир`. Call `ForceMeshUpdate(true, true)`, assert no `U+25A1` / `U+0000` characters, assert Latin/Thai/Vietnamese resolve to `Prompt-* SDF`, Cyrillic resolves to `LiberationSans SDF - Fallback`, and CJK/Hangul/Lao resolve to the new `NotoSans*-Fallback SDF` assets. Capture screenshot `<SCR>/editor-render.png` and inspect it visually; also navigate to Profile → Language selector in Play mode, capture `<SCR>/editor-lang-picker.png`, and inspect it. Stop Play mode. Verify: all 12 language names and sampled translations render cleanly with zero boxes, `grep -c "font asset or any potential fallbacks" <SCR>/editor-verify.log` prints `0`, and Cyrillic still resolves to `LiberationSans SDF - Fallback`
- [x] 5.3 Quit the Editor. Verify: `git status --porcelain -- "$FONTS1" "$FONTS2"` prints nothing (no font rewrite on quit), the fully-cleared check prints `15 files, bad: none`, and `grep -c "error CS"` is `0`

## 6. Local WebGL Development build and size measurement (Editor session 3)

- [x] 6.1 Launch windowed Editor (`<name>` = `webgl-dev`), wait until ready, enter and exit Play mode on `Bootstrap.unity` once, then run **Chang/Build/WebGL Development** and wait for `WebGL build … done:`. Record `stat -f "%z %N" Builds/WebGL/Chang/Build/*` and `grep -E "SDF\.asset|\.ttf|Complete build size" <SCR>/editor-webgl-dev.log` into `<SCR>/after-dev.txt`. Restore `ProjectSettings/Packages/com.unity.connect.share/Settings.json` if listed, then quit Editor. Verify: build succeeds; all 15 dynamic font assets are `<= 4 kb` in the build report; the 5 fallback TTFs appear with expected sizes; `.data` delta vs `<SCR>/baseline.txt` matches only the added fallback TTFs; `git status --porcelain -- "$FONTS1" "$FONTS2"` prints nothing; fully-cleared check prints `15 files, bad: none`. Record exact baseline vs after `.data` bytes and delta in this task's note
  - Baseline Development `.data`: **13,761,210 B** (`b0e9ad374b62c488f89ebf99513f3830.data`)
  - After Development `.data`: **14,118,938 B** (`0a825e8dd05a4fada643a0de85a75cb5.data`)
  - Delta: **+357,728 B (+349.3 KB uncompressed)**; build report lists all 5 fallback TTFs (`JP 158.1 kb`, `SC 144.2 kb`, `TC 77.8 kb`, `KR 57.4 kb`, `Lao 47.5 kb`) and all 14 project dynamic SDF assets at `1.8–1.9 kb` (all 5 new fallback SDFs `1.9 kb`); `15 files, bad: none`

## 7. Documentation and feature-branch commit (design.md Decision 7)

- [x] 7.1 Update `Docs/ui-design-system.md`: (a) in `## Tests`, mention `LanguageFontCoverageTests`; (b) in `## Fonts`, add `### Fallback fonts (CJK and Lao)` documenting the 5 global fallback fonts in `TMP Settings.asset`, SIL OFL license, measured uncompressed `.data` and Brotli size cost (updated again with exact Release `.data.br` delta after 8.4), Cyrillic non-overlap with `LiberationSans SDF - Fallback`, compatibility with #155 dynamic font clearing, how to re-run `Tools/Fonts/subset_fallbacks.py`, and why disabled Hindi (`हिन्दी`) needs Indic complex shaping (Unity 6 ATG / HarfBuzz). Verify: `git diff Docs/ui-design-system.md` is clean with no unrelated edits
- [x] 7.2 Update `Docs/localization.md`: add a short note referencing `Docs/ui-design-system.md#fonts` explaining that CJK/Hangul fallback TTFs are subsetted from `LanguagesConfig.asset` and `Assets/Resources/Localization/*.csv` and reminding contributors to re-run `Tools/Fonts/subset_fallbacks.py` and `LanguageFontCoverageTests` after downloading updated sheets from Google Sheets. Verify: `git diff Docs/localization.md` is clean with no unrelated edits
- [x] 7.3 Stage only the files added/modified by sections 2–7 (`Tools/Fonts/subset_fallbacks.py`, `Assets/Project/Fonts/Fallback/`, the 5 new `SDF.asset` + `.meta` files, `Assets/TextMesh Pro/Resources/TMP Settings.asset`, `Assets/Project/Tests/EditMode/DynamicFontAssetTests.cs`, `Assets/Project/Tests/EditMode/LanguageFontCoverageTests.cs` + `.meta`, `Docs/ui-design-system.md`, `Docs/localization.md`, and `openspec/changes/156-language-name-fonts/`), check `git diff --cached --stat`, and commit on `DeMoZ/issue-156-cjk-font-coverage` with an English commit message (no AI attribution). Verify: `git status --porcelain` prints nothing

## 8. Pre-merge WebGL Release check on `dev.kruchaang.win` (design.md Decision 8)

Gate protocol: at **8.2** and **8.6**, the executor stops and ends its report with the one-line command block for Roman (never running those commands itself).

- [ ] 8.1 Prepare: verify no Editor runs (`pgrep … | wc -l` is `0`) and `git status --porcelain` is empty. Launch windowed Editor with `open -n -a` logging to `Logs/editor-dev1.log`, wait until ready (`grep -c "error CS"` is `0`), and check `WebGL project-set user-set` via eval. Verify: Editor is open on WebGL target and signed in (if `no-user`, note it in the 8.2 gate report)
- [ ] 8.2 **Gate A (Roman): content release to `dev`.** Leave the Editor open and end the run with this one-line block (or Roman clicks **Chang/Content/Build & Release to dev**):

  ```bash
  unity command menu --project-path /Users/roman/orca/workspaces/Chang/issue-156-cjk-font-coverage "Chang/Content/Build & Release to dev"
  ```

  Verify: tick when Roman confirms it completed
- [ ] 8.3 After Gate A: confirm `ContentRelease: Build & Release WebGL done, release …` in `Logs/editor-dev1.log`, `Library/com.unity.addressables/aa/WebGL/settings.json` exists, and local `monoscripts` bundle matches the `dev` `live` CCD catalog. Verify: release succeeded and `git status --porcelain` prints nothing
- [ ] 8.4 Run **Chang/Build/WebGL Release** via `unity command menu` and wait for `WebGL build … done:` in `Logs/editor-dev1.log`. Record `stat -f "%z %N" Builds/WebGL/Chang/Build/*` (specifically `.data.br` bytes vs the #155 4,503,252 B baseline) and `grep -E "SDF\.asset|\.ttf" Logs/editor-dev1.log` into `<SCR>/after-release.txt`. Restore `ProjectSettings/Packages/com.unity.connect.share/Settings.json` if listed, then quit Editor. Verify: build succeeds, all 15 dynamic SDF assets are `<= 4 kb`, `git status --porcelain` prints nothing, and fully-cleared check prints `15 files, bad: none`
- [ ] 8.5 Update `Docs/ui-design-system.md` with the final measured WebGL Release `.data.br` delta from 8.4 if it differs materially from the estimate, commit if changed. Verify: `git status --porcelain` prints nothing
- [ ] 8.6 **Gate B (Roman): deploy WebGL Release build to `dev.kruchaang.win`.** End the run with this one-line block:

  ```bash
  npx wrangler pages deploy /Users/roman/orca/workspaces/Chang/issue-156-cjk-font-coverage/Builds/WebGL/Chang --project-name kruchaang --branch dev
  ```

  Verify: tick when Roman confirms Wrangler succeeded
- [ ] 8.7 Verify on `https://dev.kruchaang.win/` in Orca's browser (`orca-cli` skill): confirm page serves this build's `.data.br` hash, install console capture before clicking **Play**, sign in (or reuse guest session), open **Profile → Language** and capture `<SCR>/dev-languages.png`, switch to at least one CJK language (e.g. `简体中文` or `日本語`) and `ລາວ`, capture `<SCR>/dev-cjk.png` and `<SCR>/dev-lao.png` (showing tab bar and a lesson translation), verify Russian (`Русский`) still renders cleanly, then switch back to `English` and close the tab. Verify: all 12 enabled language names and sampled CJK/Lao/Russian/Thai screens render with real glyphs and zero missing-glyph boxes, and the console capture contains zero TMP missing-character warnings (`font asset or any potential fallbacks`) or TMP errors

## 9. Wrap-up

- [ ] 9.1 Record all measured results (subset glyph counts and sizes, EditMode test counts, Development `.data` and Release `.data.br` deltas, `dev.kruchaang.win` screenshots and console results) in the task notes above, stage only `openspec/changes/156-language-name-fonts/tasks.md`, commit, and push the branch. Verify: `git status --porcelain` prints nothing and branch is in sync with `origin`
- [ ] 9.2 Open PR to `main` with `gh pr create` referencing `Closes #156`, summarizing the chosen approach, measured WebGL size impact, EditMode tests, and Editor + `dev.kruchaang.win` verification results (no AI attribution; merging is Roman's step). Verify: `gh pr view --json url,state` shows an open PR

## Workflow follow-up

- Review the implementation diff against `specs/language-font-coverage/spec.md` and `specs/dynamic-font-assets/spec.md` (fresh reviewer per round, max 3 rounds).
- Archive `openspec/changes/156-language-name-fonts` in a fresh session after the PR is merged.
- Open a follow-up issue if Roman wants to track future Hindi / Devanagari support (Unity 6 Advanced Text Generator / HarfBuzz evaluation).
