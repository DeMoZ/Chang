# dynamic-font-assets Specification

## Purpose
Keeps the dynamic TextMesh Pro font assets stable in the repository: they are stored without generated glyph data, using the Editor or building the player does not change them on disk, the unused `PromptLightThai` font is gone with no reference left, and the game still renders Thai, English and Russian text.

## Requirements

### Requirement: Dynamic font assets are stored fully cleared
Every dynamic TextMesh Pro font asset under `Assets/` that has Clear Dynamic Data On Build on SHALL be committed fully cleared: an empty glyph table, an empty character table, no font feature records (pair adjustment, mark-to-base, mark-to-mark, ligature), no used glyph rectangles, and exactly one atlas texture of 1x1 pixels.

#### Scenario: The ten known font assets are fully cleared
- **WHEN** the committed files `Assets/Project/Fonts/Resources/Fonts & Materials/{Charmonman-Bold,NotoSansThaiLooped-Bold,NotoSansThaiLooped-Medium,NotoSansThaiLooped-Regular,NotoSansThaiLooped-SemiBold,Prompt-Bold,Prompt-Medium,Prompt-Regular,Prompt-SemiBold} SDF.asset` and `Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF - Fallback.asset` are read
- **THEN** each one contains `m_GlyphTable: []`, `m_CharacterTable: []`, `m_UsedGlyphRects: []`, `m_LigatureSubstitutionRecords: []`, `m_GlyphPairAdjustmentRecords: []`, `m_MarkToBaseAdjustmentRecords: []` and `m_MarkToMarkAdjustmentRecords: []`, exactly one `Texture2D` object with `m_Width: 1` and `m_Height: 1`, and is at most 16 KB

#### Scenario: The five CJK and Lao fallback font assets are fully cleared
- **WHEN** the committed files `Assets/Project/Fonts/Resources/Fonts & Materials/{NotoSansSC-Fallback,NotoSansTC-Fallback,NotoSansJP-Fallback,NotoSansKR-Fallback,NotoSansLao-Fallback} SDF.asset` are read
- **THEN** each one contains `m_GlyphTable: []`, `m_CharacterTable: []`, `m_UsedGlyphRects: []`, `m_LigatureSubstitutionRecords: []`, `m_GlyphPairAdjustmentRecords: []`, `m_MarkToBaseAdjustmentRecords: []` and `m_MarkToMarkAdjustmentRecords: []`, exactly one `Texture2D` object with `m_Width: 1` and `m_Height: 1`, and is at most 16 KB

#### Scenario: Fallback atlas has the current texture serialization
- **WHEN** `Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF - Fallback.asset` is read
- **THEN** its `Texture2D` object has `serializedVersion: 4`

#### Scenario: Automated check of the committed state
- **WHEN** the EditMode tests run in an Editor opened on a checkout without local font changes
- **THEN** a test checks every dynamic font asset under `Assets/` with Clear Dynamic Data On Build on, including the fifteen known ones, and passes only if each is fully cleared

### Requirement: Editor sessions leave dynamic font assets unchanged
Opening the project in the windowed Unity Editor 6000.3.12f1, entering Play mode, rendering text that adds new glyphs (Thai, Latin, Cyrillic), and quitting the Editor SHALL leave no changes under `Assets/Project/Fonts/Resources/Fonts & Materials/` and `Assets/TextMesh Pro/Resources/Fonts & Materials/`. A font asset is written on quit only when it is not already fully cleared.

#### Scenario: Open, Play and quit twice
- **WHEN** the Editor is opened, Play mode runs `Bootstrap.unity` up to the login screen, text in Thai, English and Russian is rendered, Play mode is stopped and the Editor is quit, two times in a row
- **THEN** after each quit `git status --porcelain` lists nothing under the two font folders

#### Scenario: A font saved with data repairs itself on the next quit
- **WHEN** a dynamic font asset with Clear Dynamic Data On Build on is on disk with glyphs or font feature records (for example after an Editor crash or after Save Project during a session) and the Editor is opened and quit
- **THEN** the quit writes it back fully cleared, so `git status` shows no change for it

#### Scenario: Already cleared fonts are not rewritten
- **WHEN** the Editor quits and a dynamic font asset was not used during the session, so it is still fully cleared in memory
- **THEN** that asset file is not written (its modification time does not change) and the Editor log has no line saying it was cleared

### Requirement: Player builds leave dynamic font assets unchanged and ship them empty
A player build SHALL fully clear every dynamic font asset with Clear Dynamic Data On Build on before the build serializes it, save only the assets that changed, and leave no changes under the two font folders. The built player SHALL contain these font assets without glyphs, characters or font feature records.

#### Scenario: WebGL Development build
- **WHEN** a WebGL Development build is made with **Chang/Build/WebGL Development** in an Editor session where Play mode rendered text first
- **THEN** the build succeeds, `git status --porcelain` lists nothing under the two font folders (after the build and after quitting the Editor), and the build report in the Editor log lists each of the fifteen dynamic font assets at 4 kb or less

#### Scenario: Smaller WebGL data file
- **WHEN** the `.data` file of the WebGL Development build is compared with a build of the same project before this change
- **THEN** its growth matches only the added fallback source TTF files (no filled SDF atlases or leftover font feature tables are shipped in the dynamic font assets)

### Requirement: Thai, English and Russian text still render
Thai (with its vowel and tone marks positioned on their base letters), English and Russian text SHALL render with real glyphs, never the missing-glyph box, in the Editor and in WebGL builds. Latin and Thai come from the project fonts; Cyrillic, which no project font contains, comes from TMP's default font fallback `LiberationSans SDF - Fallback`.

#### Scenario: Characters resolve to the expected fonts in the Editor
- **WHEN** a TextMeshPro text with font `Prompt-Regular SDF` renders `Hello ช้าง สวัสดี ที่นี่ น้ำ Привет мир` in Play mode
- **THEN** no character is replaced by the missing-glyph character (U+25A1 or U+0000), every character has a font asset, the Latin and Thai characters use `Prompt-Regular SDF`, the Cyrillic characters use `LiberationSans SDF - Fallback`, and the Editor log has no TMP missing-character warning (`font asset or any potential fallbacks`) for that text object

#### Scenario: Thai marks are positioned in the Editor
- **WHEN** a TextMeshPro text with font `NotoSansThaiLooped-Regular SDF` renders `ที่นี่ น้ำ ปู่ สวัสดี` in Play mode, starting from the fully cleared font
- **THEN** the font asset holds mark-to-base adjustment records afterwards, and a Game view screenshot shows the tone marks and upper vowels above their base letters, not overlapping them or each other

#### Scenario: Login screen in the Editor
- **WHEN** Play mode runs `Bootstrap.unity` and the login screen appears
- **THEN** a Game view screenshot shows its Thai (`ช้าง`, `สวัสดี!…`) and English texts rendered correctly

#### Scenario: WebGL build on dev before the merge
- **WHEN** the content of this branch is released to CCD `dev` and a **Chang/Build/WebGL Release** build of this branch is deployed to the Cloudflare Pages branch `dev` (both deploy steps run by Roman), and `https://dev.kruchaang.win/` is opened in Orca's browser
- **THEN** the page serves this build (its `Build/*.data*` file name equals the local build's), after **Play** the login screen shows `ช้าง`, `สวัสดี!…` and the English texts with real glyphs and the Thai marks above their base letters, after a guest sign-in the profile language list shows `Русский` in Cyrillic, with Русский chosen the tab bar shows `Слова`, `Предложения`, `Повторы` and `Профиль`, a lesson shows Thai words with tone marks and upper and lower vowels placed correctly, and the browser console has no TextMesh Pro missing-character warning (`font asset or any potential fallbacks`) and no TextMesh Pro error

### Requirement: Fonts outside the clearing rule stay untouched
Dynamic font assets with Clear Dynamic Data On Build off, static font assets, and font assets outside `Assets/` SHALL NOT be modified by the clearing on quit or before a build.

#### Scenario: The static default font is left alone
- **WHEN** the Editor quits or a player build runs
- **THEN** the clearing does not modify `Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset` (static), the Editor log has no line saying it was cleared, and after the acceptance sessions the file is unchanged from `main`

### Requirement: The unused PromptLightThai font is removed without leaving references
The folder `Assets/Project/Fonts/Prompt/Thai/` with `PromptLightThai SDF` and its TTF SHALL be deleted, and no asset SHALL reference them. Every TextMesh Pro text that used `PromptLightThai SDF` SHALL use `Prompt-Regular SDF` as its font asset and that font asset's own material as its shared material. No other asset is deleted.

#### Scenario: No asset references the deleted font
- **WHEN** every file under `Assets/`, `ProjectSettings/` and `Packages/` is searched for the guids `7c6d68dc90ecf4048be9801052a5b9e7` (`PromptLightThai SDF.asset`) and `59ed943ef9c83c548bb1b22b808483d3` (`PromptLightThai.ttf`)
- **THEN** no file matches, and `Assets/Project/Fonts/Prompt/Thai` (with `PromptLightThai SDF.asset`, `PromptLightThai.ttf` and their `.meta` files) and `Assets/Project/Fonts/Prompt/Thai.meta` do not exist

#### Scenario: The former PromptLightThai texts use Prompt-Regular SDF with its material
- **WHEN** the 13 prefabs `Assets/Project/Prefabs/{SentenceWordToggle,SelectToggle,GameOverlay/VocabularyContinueView,Elements/QuestionWord,Elements/BtnPlayStop,Pages/PlayResultScreen,Pages/MatchWordsScreen,RepetitionScreen/RepetitionView,RepetitionScreen/OverviewItem,RepetitionScreen/OverviewLogItem,LoadingScreen/LoadingScreen,ProfileScreen/ProfileView,BookScreen/MainUI}.prefab` are read
- **THEN** they hold 41 `m_fontAsset: {fileID: 11400000, guid: 85bb11c01949c453580d9e8e4ade57bc, type: 2}` lines more than on `main`, each followed by `m_sharedMaterial: {fileID: -5542999319264034988, guid: 85bb11c01949c453580d9e8e4ade57bc, type: 2}` (the font asset `Assets/Project/Fonts/Resources/Fonts & Materials/Prompt-Regular SDF.asset` and its `Prompt-Regular SDF Material`), and their diff against `main` changes no other line

#### Scenario: The prefabs load without missing references and their text renders
- **WHEN** the 13 prefabs are loaded in the windowed Editor and every TextMesh Pro text in them generates its mesh
- **THEN** no text has a null or missing font asset or shared material, every text with font `Prompt-Regular SDF` has that font's material as its shared material, no character is replaced by the missing-glyph character, and the Editor log has no TMP missing-character warning (`font asset or any potential fallbacks`)

#### Scenario: Automated check of the removal
- **WHEN** the EditMode tests run
- **THEN** a test passes only if `Assets/Project/Fonts/Prompt/Thai` does not exist and no `.prefab`, `.unity`, `.asset` or `.mat` file under `Assets/` contains either guid
