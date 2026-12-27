# Design

## Context

See `proposal.md` (Why) for motivation. Static inspection of the repository (`Assets/Project/Resources/LanguagesConfig.asset`, all 10 existing TTFs under `Assets/`, `Assets/TextMesh Pro/Resources/TMP Settings.asset`, all 22 CSVs under `Assets/Resources/Localization/`, and the UI prefabs) establishes the exact baseline:

### Current font coverage and UI font usage

- **Language selector UI**:
  - `ProfileController.OnChangeLanguageClicked` passes `LanguagesConfig.EnabledLanguages` and their `DisplayName` strings to `PopupManager.ShowChangeLanguagePopup` → `PopupView.CreateSelector` → `Assets/Project/UI/Views/Popup/Button.prefab` (variant of `Assets/Project/UI/Components/Button/Primary.prefab`, which uses `Prompt-SemiBold SDF.asset`).
  - `ProfileController.UpdateScreen` passes the active language's `DisplayName` to `ProfileView.SetLanguage` (`Assets/Project/UI/Components/ProfileRow/Language.prefab`, variant of `ProfileRow/Name.prefab`, which uses `Prompt-Regular SDF.asset` and `Prompt-SemiBold SDF.asset`).
- **Existing TTF cmap coverage**:
  - `Prompt-{Regular,Medium,SemiBold,Bold}.ttf`: 725 code points — Latin (including Latin Extended Additional covering all French, German, Malay, Indonesian, Spanish, and Vietnamese diacritics) and all 87 Thai characters; no Cyrillic, CJK, Hangul, Lao, or Devanagari.
  - `NotoSansThaiLooped-{Regular,Medium,SemiBold,Bold}.ttf`: 146 code points (Thai + minimal Latin; falls back to `Prompt-*` of the same weight).
  - `Charmonman-Bold.ttf`: 723 code points (Thai + Latin).
  - `Assets/TextMesh Pro/Fonts/LiberationSans.ttf` (`LiberationSans SDF - Fallback.asset`): 2,294 code points (Latin + 256 Cyrillic; no Thai, CJK, Hangul, Lao, or Devanagari).
  - `Assets/TextMesh Pro/Resources/LiberationSans SDF.asset` (static default font, 250 Latin chars, no Cyrillic) → falls back to `LiberationSans SDF - Fallback`.
  - `Assets/TextMesh Pro/Resources/TMP Settings.asset`: `m_fallbackFontAssets: []`, `m_GetFontFeaturesAtRuntime: 1`, `m_ClearDynamicDataOnBuild: 1`.
- **TMP fallback resolution order**:
  1. Primary font asset (e.g. `Prompt-SemiBold SDF`)
  2. Primary font asset's `m_FallbackFontAssetTable` (empty on `Prompt-*`, same-weight `Prompt-*` on `NotoSansThaiLooped-*`)
  3. **Global `TMP_Settings.m_fallbackFontAssets`** (currently empty)
  4. `TMP_Settings.m_defaultFontAsset` (`LiberationSans SDF`)
  5. `m_defaultFontAsset.m_FallbackFontAssetTable` (`LiberationSans SDF - Fallback`, where Russian Cyrillic lives)

### Exact uncovered code points

#### 1. `LanguagesConfig.asset` (15 entries: 12 enabled, 3 disabled)

| Enum | Enabled | DisplayName | Covered by | Uncovered code points |
|---|---|---|---|---|
| `English` (0) | 1 | `English` | Prompt | — |
| `Russian` (2) | 1 | `Русский` | LiberationSans Fallback | — |
| `German` (7) | 1 | `Deutsch` | Prompt | — |
| `French` (5) | 1 | `Français` | Prompt | — |
| `ChineseSimplified` (3) | 1 | `简体中文` | none | `U+7B80` 简, `U+4F53` 体, `U+4E2D` 中, `U+6587` 文 (4) |
| `ChineseTraditional` (8) | 1 | `繁體中文` | none | `U+7E41` 繁, `U+9AD4` 體, (`U+4E2D` 中, `U+6587` 文 shared) (2 new) |
| `Malay` (9) | 1 | `Bahasa Melayu` | Prompt | — |
| `Indonesian` (10) | 1 | `Bahasa Indonesia` | Prompt | — |
| `Korean` (11) | 1 | `한국어` | none | `U+D55C` 한, `U+AD6D` 국, `U+C5B4` 어 (3) |
| `Japanese` (12) | 1 | `日本語` | none | `U+65E5` 日, `U+672C` 本, `U+8A9E` 語 (3) |
| `Lao` (13) | 1 | `ລາວ` | none | `U+0EA5` ລ, `U+0EB2` າ, `U+0EA7` ວ (3) |
| `Vietnamese` (14) | 1 | `Tiếng Việt` | Prompt | — |
| `Spanish` (1) | 0 | `Español` | Prompt | — |
| `Hindi` (4) | 0 | `हिन्दी` | none | `U+0939` ह, `U+093F` ि, `U+0928` न, `U+094D` ्, `U+0926` द, `U+0940` ी (6 — disabled) |
| `Thai` (6) | 0 | `ไทย` | Prompt | — |

Enabled uncovered total in `LanguagesConfig.asset`: **15 unique code points** (`简体中文繁體한국어日本語ລາວ`), matching the exact 15 missing-character warnings logged on `dev.kruchaang.win` during #155 verification.

#### 2. `Assets/Resources/Localization/*.csv` (all 22 sheets: `Lobby.csv` + 21 `*.V.csv` / `*.S.csv`)

Every enabled language already has **509 non-empty translation rows** across all 22 CSVs (`English` has 528 including 19 Thai `.Learn` headers). The 7 Latin/Cyrillic enabled languages have **0 uncovered characters** across all 22 CSVs (`Russian` uses 59 Cyrillic characters, all in `LiberationSans.ttf`; `Vietnamese` uses 152 unique characters, all in `Prompt`). The 5 uncovered enabled languages add:

| Language column | Non-empty rows | Uncovered CSV chars | Disjoint bucket (incl. `LanguagesConfig.asset`) |
|---|---|---|---|
| `ChineseSimplified` | 509 | 546 | **548** (`SC`, incl. `简体中文` & shared CJK) |
| `ChineseTraditional` | 509 | 557 | **209** (`TC-only` not in SC, incl. `繁體`) |
| `Japanese` | 509 | 449 | **256** (`JP-only`: 60 Hiragana, 66 Katakana, JP-only Kanji/punct) |
| `Korean` | 509 | 380 | **380** (`KR`: Hangul syllables, incl. `한국어`) |
| `Lao` | 509 | 53 | **53** (`Lao`, incl. 15 combining vowel/tone marks & `ໜ`/`ໝ`) |
| **Total unique uncovered** | — | **1,444** | **1,446** (+ `简` U+7B80, `繁` U+7E41 only in `LanguagesConfig.asset`) |

`Hindi` has no column in any CSV.

### Baseline WebGL sizes and #155 interaction

- WebGL Release build after #155 (2026-12-06): `.data.br` = **4,503,252 B (~4.3 MB)** (uncompressed Development `.data` = **13,774,009 B**, total build download ~50 MB including `.wasm.br`). WebGL uses Brotli compression (`WebGLCompressionFormat.Brotli`, `decompressionFallback = false`).
- `DynamicFontAssetCleaner` (`Assets/Project/Scripts/Editor/Build/DynamicFontAssetCleaner.cs`) automatically discovers every dynamic `TMP_FontAsset` under `Assets/` with `m_ClearDynamicDataOnBuild: 1` and clears it fully (including feature tables) on Editor quit and before every player build.
- `DynamicFontAssetTests` (`Assets/Project/Tests/EditMode/DynamicFontAssetTests.cs`) automatically checks every dynamic `TMP_FontAsset` under `Assets/` with `m_ClearDynamicDataOnBuild: 1` on disk; its `KnownFonts` array lists the expected assets explicitly.

## Goals / Non-Goals

**Goals:**
- Cover all 15 uncovered enabled language-name characters AND all 1,444 uncovered characters in existing `Assets/Resources/Localization/*.csv` translations with the smallest possible WebGL Brotli footprint (~170–260 KB).
- Zero runtime C# changes, zero prefab/scene/design-system changes, and zero git churn after Editor sessions or builds (full compatibility with #155 `DynamicFontAssetCleaner`).
- Keep `Prompt-* SDF` owning Latin/Thai/Vietnamese and `LiberationSans SDF - Fallback` owning Cyrillic.
- Provide a repeatable subsetting script and EditMode tests so future localization sheet imports immediately flag any newly uncovered character.

**Non-Goals:**
- No runtime services, controllers, views, or installer bindings (`Docs/architecture.md` screen architecture is untouched).
- No Hindi / Devanagari support (`Enabled: 0`, no CSV column, requires Indic complex shaping via Unity 6 Advanced Text Generator / HarfBuzz).
- No changes to `m_ActiveFontFeatures` for stacked vowel + tone marks (`#157`).
- No per-language runtime reordering of `TMP_Settings.fallbackFontAssets` and no Addressables font bundles in this change.

## Decisions

### Decision 1: Subsetted Noto Sans CJK TTFs + full Noto Sans Lao TTF with dynamic TMP fallbacks (Option 1)

| Approach | Scope covered | Raw `.data` impact | Est. Brotli `.data.br` impact | #155 cleaner interaction | Maintainability & trade-offs |
|---|---|---|---|---|---|
| **Option 1 (Chosen): Subset TTFs (`SC`/`TC`/`JP`/`KR`) + full `NotoSansLao` + dynamic TMP fallbacks** | All 15 enabled language-name glyphs **+ all 1,444 existing CSV translation glyphs** (1,446 total; all Lao forever) | ~330–480 KB | **~170–260 KB** (~4–6% of `.data.br`, ~0.5% of total ~50 MB download) | Automatic (`Clear Dynamic Data On Build = 1`, committed empty, 0 KB atlas shipped) | Best balance: selecting any of the 5 enabled CJK/Lao languages renders both the picker and the entire translated game cleanly. Re-run `Tools/Fonts/subset_fallbacks.py` if future Google Sheets rows add new CJK/Hangul chars; EditMode test catches omissions immediately. |
| **Option 2a: Language-names-only subset TTF + dynamic TMP fallback** | Only the 15 enabled language-name glyphs | ~15–20 KB | **~8–12 KB** (~0.2% of `.data.br`) | Automatic | Ultra-light and trivially upgradable to Option 1, **but** tapping any of the 5 enabled CJK/Lao languages in Profile turns every UI label and lesson into `□□□` boxes unless those 5 languages are also disabled in `LanguagesConfig.asset`. |
| **Option 2b: Language-names-only static pre-baked TMP SDF atlas (`m_SourceFontFile` cleared)** | Only the 15 enabled language-name glyphs | 64 KB (256×256) or 256 KB (512×512) | **~15–25 KB** (256×256) or **~40–60 KB** (512×512) | Untouched (static fonts skipped by cleaner) | No TTF shipped (`m_SourceFontFile` MUST be cleared so Unity doesn't bundle the source TTF), zero runtime rasterization; larger than 2a, cannot expand to CSV translations without multi-MB atlases, and leaves all 5 enabled languages broken once selected. |
| **Option 3: Full Noto Sans SC / TC / KR / JP / Lao TTFs + dynamic TMP fallbacks** | Full CJK + Hangul + Lao scripts permanently | ~16–36 MB | **~11–20 MB** (+250–450% of `.data.br`, +25–40% of total download) | Automatic | Zero subset maintenance and handles arbitrary user-typed CJK names, but unacceptable base WebGL download and browser RAM bloat. If ever needed later, full TTFs belong in per-language Addressables loaded on demand by `LocalizationService`. |
| **Option 4: Sprites / images for language names only** | Only the language picker names (could pre-render Devanagari) | ~10–30 KB | ~10–30 KB | N/A | Breaks `string[]` API in `PopupSelector` / `ProfileView`, loses automatic text tinting/layout/wrapping, requires prefab/code changes, and leaves all translated screens broken. Rejected. |

**Why Option 1 over Option 2:** All 22 localization CSVs already ship complete 509-row translations for Chinese Simplified, Chinese Traditional, Korean, Japanese, and Lao, and all 5 are already `Enabled: 1` in `LanguagesConfig.asset`. Spending ~0.2 MB Brotli (out of ~50 MB) makes all 5 enabled languages genuinely usable end-to-end instead of only fixing their menu labels while leaving the rest of the app unreadable.

*(Note for Roman's review before `/opsx:apply`: if you prefer Option 2a — language names only for ~10 KB Brotli, and either disabling CJK/Lao in `LanguagesConfig.asset` or deferring translation coverage — the exact same script and asset layout work by passing `--names-only`, reducing the 4 CJK subsets to 12 glyphs.)*

### Decision 2: Font selection, license, disjoint subsetting, and weight

- **Font family**: Official **Noto Sans** (SIL Open Font License 1.1, no Reserved Font Names, subsetting and redistribution explicitly permitted with `OFL.txt` included next to the TTFs in `Assets/Project/Fonts/Fallback/OFL.txt`):
  - `NotoSansSC-Regular-Subset.ttf` (548 glyphs, static weight 400 from Google Fonts `ofl/notosanssc`)
  - `NotoSansTC-Regular-Subset.ttf` (209 glyphs, TC-only chars not in SC, static weight 400 from `ofl/notosanstc`)
  - `NotoSansJP-Regular-Subset.ttf` (256 glyphs, Hiragana + Katakana + JP-only Kanji/punct not in SC/TC, static weight 400 from `ofl/notosansjp`)
  - `NotoSansKR-Regular-Subset.ttf` (380 glyphs, Hangul syllables, static weight 400 from `ofl/notosanskr`)
  - `NotoSansLao-Regular.ttf` (full static weight 400 TTF from `ofl/notosanslao`, ~30 KB raw / ~15 KB Brotli — full Lao coverage is tiny enough that subsetting adds no value and keeping the full font preserves every OpenType `GPOS`/`GSUB` mark rule)
- **Single Regular weight**: Matches `LiberationSans SDF - Fallback` and avoids multiplying fallback TTF size by 4× across weights (`Prompt-Regular` and `Prompt-SemiBold` share the same global fallback chain cleanly; TMP applies synthetic bold automatically when `FontStyles.Bold` is set).
- **Static TrueType (`.ttf`) output, not variable fonts**: Google Fonts hosts variable TTFs (`NotoSansSC[wght].ttf`, etc.); `Tools/Fonts/subset_fallbacks.py` uses `hb-subset --variations=wght=400` to instance a static Regular TrueType outline and subset in one step (fallback: official static Regular TTF if already static). Static `.ttf` works reliably with Unity 6's FreeType SDF rasterizer.
- **Disjoint code points — zero overlap with Prompt or LiberationSans**:
  - `subset_fallbacks.py` reads the cmaps of `Prompt-Regular.ttf`, `NotoSansThaiLooped-Regular.ttf`, and `LiberationSans.ttf`, and removes every already-covered code point before subsetting SC/TC/JP/KR (and asserts that `NotoSansLao-Regular.ttf` contains zero Cyrillic code points `U+0400`–`U+04FF`).
  - Because TMP searches `TMP_Settings.m_fallbackFontAssets` (step 3) **before** `LiberationSans SDF - Fallback` (step 5), keeping the global fallback TTFs strictly free of Cyrillic guarantees Russian keeps resolving to `LiberationSans SDF - Fallback` (preserving the existing `dynamic-font-assets` requirement).
  - Keeping SC, TC-only, JP-only, and KR strictly disjoint avoids shipping ~300+ duplicate CJK outlines across SC/TC/JP. Shared Han ideographs (`中`, `文`, `日`, `本`, `語`) render cleanly in Noto Sans SC's neutral sans-serif style; subtle regional stroke variants are acceptable at mobile UI sizes and can be split later only if needed.

### Decision 3: Dynamic TMP fallback asset configuration and `TMP Settings.asset`

Five dynamic `TMP_FontAsset` files created in `Assets/Project/Fonts/Resources/Fonts & Materials/` (same folder as all other project SDF assets):
- `NotoSansSC-Fallback SDF.asset`
- `NotoSansTC-Fallback SDF.asset`
- `NotoSansJP-Fallback SDF.asset`
- `NotoSansKR-Fallback SDF.asset`
- `NotoSansLao-Fallback SDF.asset`

Creation parameters (aligned with `Prompt-* SDF` and `PenpotImporter.EnsureFonts`, tuned for runtime CJK atlas density):
- `AtlasPopulationMode`: `Dynamic` (`1`)
- `m_ClearDynamicDataOnBuild`: `1` (true) → automatically cleared on quit and before every player build by `DynamicFontAssetCleaner` (#155), committed at ~6.5 KB each and shipped at <= 4 KB each in the build report
- `m_IsMultiAtlasTexturesEnabled`: `1` (true)
- `m_GetFontFeatures`: `1` (true; preserves Lao GPOS `mark`/`mkmk` positioning)
- `AtlasRenderMode`: `SDFAA` (`4165`)
- `PointSize`: `64`, `Padding`: `6`, `AtlasWidth`: `512`, `AtlasHeight`: `512` for SC/TC/JP/KR (fits ~2× more CJK glyphs per runtime atlas page than 90/9 while staying sharp across the 18–58 design-unit type scale; unused scripts stay 1×1 = 1 byte in runtime RAM); `PointSize`: `90`, `Padding`: `9`, `AtlasWidth`: `512`, `AtlasHeight`: `512` for `NotoSansLao-Fallback SDF` (matching `NotoSansThaiLooped` / `Prompt` visual density).
- `Assets/TextMesh Pro/Resources/TMP Settings.asset` → `m_fallbackFontAssets`: ordered list `[NotoSansSC-Fallback SDF, NotoSansTC-Fallback SDF, NotoSansJP-Fallback SDF, NotoSansKR-Fallback SDF, NotoSansLao-Fallback SDF]`.
- `PenpotImporter.cs` does not touch `TMP Settings.asset` or these fallback files, so design re-imports will never overwrite them.

### Decision 4: Why Hindi / Devanagari (`हिन्दी`) is excluded from this change

- `Hindi` is `Enabled: 0` in `LanguagesConfig.asset` and has no column in any CSV.
- Standard Unity TextMesh Pro (`TextGeneratorType.Standard`) does **not** perform Indic complex text shaping: in `हिन्दी` (`ह` U+0939 + `ि` U+093F + `न` U+0928 + `्` U+094D + `द` U+0926 + `ी` U+0940), the short-i matra `ि` must visually reorder to the **left** of `ह`, and `न + ् + द` must ligate into the conjunct `न्द`. Adding a Devanagari TTF to standard TMP would draw broken, unshaped Devanagari rather than a valid Hindi word.
- Proper Devanagari rendering requires evaluating Unity 6's HarfBuzz-based Advanced Text Generator (and measuring its WebGL WASM size and Thai/Latin compatibility), which is a separate decision to take if/when Hindi translations are added.

### Decision 5: Reproducible subsetting script (`Tools/Fonts/subset_fallbacks.py`)

- Follows the precedent of `Tools/PageArt/fonts.sh` (which subsets `Charmonman-Bold.ttf` and `Prompt-SemiBold.ttf` for the WebGL start page).
- Uses `/opt/homebrew/bin/hb-subset` (already installed via Homebrew `harfbuzz`; no extra Python font packages required, pure Python 3 standard library + `hb-subset` CLI).
- Downloads pinned SIL OFL source Noto TTFs + `OFL.txt` into a gitignored cache directory (`/tmp/chang-noto-sources/` or `--cache-dir`), verifies non-empty downloads, parses `LanguagesConfig.asset`, `Assets/Resources/Localization/*.csv`, and existing TTF cmaps (`Prompt-Regular.ttf`, `NotoSansThaiLooped-Regular.ttf`, `LiberationSans.ttf`), computes the disjoint uncovered sets, runs `hb-subset` (`--variations=wght=400`, `--layout-features=*`, `--unicodes=...`), copies `NotoSansLao-Regular.ttf` and `OFL.txt`, and prints per-file glyph counts, raw byte sizes, and Brotli-compressed sizes (using `brotli` if installed).
- Supports `--check` mode (verifies existing subset TTFs cover all enabled language names and CSV cells without rewriting files) and `--names-only` (in case Roman selects Option 2a).

### Decision 6: EditMode automated tests (`LanguageFontCoverageTests.cs` + `DynamicFontAssetTests.cs`)

- Update `KnownFonts` in `Assets/Project/Tests/EditMode/DynamicFontAssetTests.cs` to include all 5 new `NotoSans{SC,TC,JP,KR,Lao}-Fallback SDF.asset` paths (15 total).
- Add `Assets/Project/Tests/EditMode/LanguageFontCoverageTests.cs` in `Chang.Tests.EditMode` (no new asmdef references required: reads YAML assets, CSV files, and TTF binary `cmap` tables — formats 4 and 12 — directly from disk in ~40 lines of C# `BinaryReader`, completely side-effect-free with zero mutation of dynamic TMP font assets!):
  1. `EnabledLanguageNames_AreCoveredByTmpFontChain`: parses `Assets/Project/Resources/LanguagesConfig.asset` enabled entries, resolves the TMP fallback chain from `Prompt-Regular SDF` and `Prompt-SemiBold SDF` → `TMP Settings.asset` `m_fallbackFontAssets` → `m_defaultFontAsset` → its `m_FallbackFontAssetTable`, reads every static `m_CharacterTable` and dynamic `m_SourceFontFile` TTF `cmap`, and asserts 0 uncovered characters (reporting exact missing character + `U+XXXX` + language name on failure).
  2. `EnabledLocalizationCsvs_AreCoveredByTmpFontChain`: reads every enabled language column across all `Assets/Resources/Localization/*.csv` files and asserts 0 uncovered characters against the same chain (reporting CSV filename, language, and missing code points on failure).
  3. `GlobalFallbackFonts_DoNotOverlapCyrillic`: asserts that no TTF referenced by `TMP Settings.asset` `m_fallbackFontAssets` contains any Cyrillic code point (`U+0400`–`U+04FF`), preventing accidental hijacking of `LiberationSans SDF - Fallback`.

### Decision 7: Documentation updates

- **`Docs/ui-design-system.md`**:
  - Under `## Tests`: mention `LanguageFontCoverageTests` alongside `DynamicFontAssetTests`.
  - Under `## Fonts`: add a `### Fallback fonts (CJK and Lao)` subsection documenting the 5 global fallback fonts in `TMP Settings.asset`, their SIL OFL license (`Assets/Project/Fonts/Fallback/OFL.txt`), their measured raw `.data` and Brotli `.data.br` size impact, that they exclude Cyrillic so Russian stays on `LiberationSans SDF - Fallback`, how they obey #155's fully-cleared dynamic font rules, how to re-run `Tools/Fonts/subset_fallbacks.py` after localization sheet updates, and why disabled Hindi (`हिन्दी`) needs Indic complex shaping (Unity 6 ATG / HarfBuzz).
- **`Docs/localization.md`**:
  - Add a short note under `## At runtime` (or a new `## Script coverage` subsection) pointing to `Docs/ui-design-system.md#fonts` and reminding contributors to re-run `Tools/Fonts/subset_fallbacks.py` and `LanguageFontCoverageTests` after downloading updated CJK/Korean/Japanese sheets from Google Sheets.

### Decision 8: Verification and pre-merge check on `dev.kruchaang.win`

Follows #155's exact verification workflow (`Docs/build-and-deploy.md`):
- Windowed Unity Editor `6000.3.12f1` (never `-batchmode` / `-nographics` / `unity test`).
- Measure baseline vs after WebGL `.data` (Development) and `.data.br` (Release) byte sizes and build report font lines (every dynamic font asset <= 4 KB; fallback TTFs listed with exact sizes).
- Editor Play mode visual + eval verification of all 12 enabled language names, Russian Cyrillic resolution to `LiberationSans SDF - Fallback`, and sampled CJK + Lao UI strings from `Lobby.csv`.
- Pre-merge check on `dev.kruchaang.win` (not `staging.kruchaang.win`, whose CCD buckets are promotion-only), with Roman running the two gated shared-service steps (**Chang/Content/Build & Release to dev** and `npx wrangler pages deploy ... --branch dev`) and the agent verifying the deployed build in Orca's browser (Profile language selector screenshot + switching to CJK/Lao + back to English + zero TMP missing-character warnings).

## Risks / Trade-offs

- [Google Sheets localization update adds a new Chinese/Japanese/Korean character not yet in the subset TTFs] → `LanguageFontCoverageTests` fails immediately in EditMode with the exact missing code points; re-running `Tools/Fonts/subset_fallbacks.py` refreshes the subset TTFs in seconds (no SDF asset recreation needed because the TTF GUIDs stay unchanged).
- [Player types a custom display name in CJK/Korean via "Change Name" using a character outside the 1,393-character subset] → That character renders as a missing-glyph box. Acceptable for a ~170–260 KB vs ~15 MB WebGL trade-off; documented in `Docs/ui-design-system.md`. Full CJK fonts can move to per-language Addressables if user-generated CJK input becomes a requirement.
- [Shared Han ideographs (`中`, `文`, `語`, `復`) render with Noto Sans SC stroke shapes when viewing Traditional Chinese or Japanese] → Minor visual difference at mobile UI sizes, avoids ~300+ duplicate outlines (~60–100 KB Brotli); can be split later by reordering `TMP_Settings.fallbackFontAssets` on language switch in `LocalizationService` if native speakers flag it.
- [Stacked Lao vowel + tone marks (e.g. `ປ່ຽນ`, `ຕ່ຳ`)] → `NotoSansLao-Regular.ttf` ships full GPOS `mark`/`mkmk` tables and `Get Font Features` is enabled, but `m_ActiveFontFeatures` on TMP texts currently enables only `kern` (the same pre-existing issue tracked for Thai in #157). Single marks and `ລາວ` render cleanly now; stacked marks improve automatically when #157 lands.
- [Google Fonts variable TTF instancing with `hb-subset` produces metrics or hinting quirks in Unity's FreeType rasterizer] → Verified visually in Editor Play mode and WebGL (`tasks.md` sections 5 and 8); if any glyph looks clipped or misaligned, fall back to static Noto Sans CJK Regular `.ttf` / `.otf` source files in `subset_fallbacks.py`.
- [Global fallback TTF accidentally includes a Cyrillic or Latin punctuation glyph that shadows `LiberationSans SDF - Fallback`] → Prevented structurally by subtracting `Prompt` + `NotoSansThaiLooped` + `LiberationSans` cmaps in `subset_fallbacks.py`, and enforced by `LanguageFontCoverageTests.GlobalFallbackFonts_DoNotOverlapCyrillic` + runtime font-resolution check in Editor Play mode.
- [Unity rewrites `TMP Settings.asset` or `Settings.json` during builds] → `git diff` checked after every Editor session and build; `ProjectSettings/Packages/com.unity.connect.share/Settings.json` restored as in #155.

## Migration Plan

1. No player save or server migration needed.
2. Before merge: verify on `dev.kruchaang.win` (Roman runs one dev CCD release and one dev Pages deploy). Production receives the fallback fonts on the next normal release.
3. Rollback: revert the merge commit (`TMP Settings.asset` returns to `m_fallbackFontAssets: []`, fallback TTFs/SDFs removed).

## Open Questions

- **Scope confirmation (Option 1 vs Option 2a) before `/opsx:apply`**: This plan recommends **Option 1** (~170–260 KB Brotli) covering all 1,446 characters used across `LanguagesConfig.asset` AND all 22 existing `Localization/*.csv` sheets so all 5 already-enabled CJK/Lao languages work end-to-end. If Roman instead prefers **Option 2a** (language names only, 15 glyphs, ~8–12 KB Brotli) and either disabling CJK/Lao in `LanguagesConfig.asset` or deferring full-UI font coverage, the plan should be updated before implementation via `/opsx:update` (the only changes are running `subset_fallbacks.py --names-only` and scoping `LanguageFontCoverageTests` to `LanguagesConfig.asset` only).
- **Hindi (`हिन्दी`, `Enabled: 0`)**: Confirmed out of scope here because it is disabled, has no CSV translations, and standard TMP cannot perform Indic complex shaping. If Roman wants to track future Hindi support (evaluating Unity 6 Advanced Text Generator / HarfBuzz), open a separate follow-up issue.
