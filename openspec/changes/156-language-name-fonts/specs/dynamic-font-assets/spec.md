# Spec Delta

## MODIFIED Requirements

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

### Requirement: Player builds leave dynamic font assets unchanged and ship them empty
A player build SHALL fully clear every dynamic font asset with Clear Dynamic Data On Build on before the build serializes it, save only the assets that changed, and leave no changes under the two font folders. The built player SHALL contain these font assets without glyphs, characters or font feature records.

#### Scenario: WebGL Development build
- **WHEN** a WebGL Development build is made with **Chang/Build/WebGL Development** in an Editor session where Play mode rendered text first
- **THEN** the build succeeds, `git status --porcelain` lists nothing under the two font folders (after the build and after quitting the Editor), and the build report in the Editor log lists each of the fifteen dynamic font assets at 4 kb or less

#### Scenario: Smaller WebGL data file
- **WHEN** the `.data` file of the WebGL Development build is compared with a build of the same project before this change
- **THEN** its growth matches only the added fallback source TTF files (no filled SDF atlases or leftover font feature tables are shipped in the dynamic font assets)
