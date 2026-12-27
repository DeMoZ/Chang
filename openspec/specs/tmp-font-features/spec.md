# tmp-font-features Specification

## Purpose

Ensures TextMesh Pro text components across Chang enable OpenType kerning, mark-to-base, and mark-to-mark positioning by default and across regenerated UI so Thai tone marks stack cleanly above upper vowels in the Editor and WebGL builds.

## Requirements

### Requirement: TMP Settings enables kern, mark, and mkmk by default
`Assets/TextMesh Pro/Resources/TMP Settings.asset` SHALL configure `kern`, `mark`, and `mkmk` as the default active font features for newly created TextMesh Pro text components, while keeping `Get Font Features at Runtime` enabled and `liga` disabled.

#### Scenario: Serialized TMP Settings default features
- **WHEN** `Assets/TextMesh Pro/Resources/TMP Settings.asset` is read from the repository
- **THEN** its `m_ActiveFontFeatures` value is `6e72656b6b72616d6b6d6b6d` (`kern`, `mark`, `mkmk`), `m_GetFontFeaturesAtRuntime` is `1`, and `liga` (`6167696c`) is not included

#### Scenario: Newly created TMP text inherits default features
- **WHEN** a new `TextMeshProUGUI` component is created on an active GameObject in the Editor or at runtime without overriding `fontFeatures`
- **THEN** its active font features contain `kern`, `mark`, and `mkmk` and do not contain `liga`

### Requirement: All serialized TMP text components enable kern, mark, and mkmk
Every non-stripped TextMesh Pro text component (`TextMeshProUGUI` and `TextMeshPro`) in prefabs and scenes under `Assets/` SHALL enable `kern`, `mark`, and `mkmk`, and no prefab variant or scene instance SHALL override `m_ActiveFontFeatures` to disable them.

#### Scenario: Prefabs and scenes under Assets are normalized
- **WHEN** every `.prefab` and `.unity` file under `Assets/` is inspected
- **THEN** every non-stripped `TextMeshProUGUI` and `TextMeshPro` component has `m_ActiveFontFeatures: 6e72656b6b72616d6b6d6b6d`, none has `00000000`, `6e72656b`, or a missing `m_ActiveFontFeatures` field, and no prefab modification overrides `m_ActiveFontFeatures`

#### Scenario: Automated EditMode test verifies settings, prefabs, and scenes
- **WHEN** the EditMode tests run in the Unity Editor
- **THEN** an automated test inspects `TMP Settings.asset` and every prefab and scene under `Assets/` and passes only if every `TMP_Text` component has `kern`, `mark`, and `mkmk` active and no unintended `m_ActiveFontFeatures` overrides exist

### Requirement: Design-system builders preserve kern, mark, and mkmk on regeneration
Regenerating UI components, screens, or views through the Penpot importer or the views builder SHALL leave every generated or updated TextMesh Pro text component with `kern`, `mark`, and `mkmk` active, including texts under inactive parents and input-field text components.

#### Scenario: Fresh text under an active or inactive parent
- **WHEN** the Penpot UI builder applies a text shape to a newly created GameObject, whether its parent hierarchy is active or inactive (such as `StatusBar`)
- **THEN** the resulting `TextMeshProUGUI` component has `kern`, `mark`, and `mkmk` active (not `00000000` or `kern`-only)

#### Scenario: Re-importing an existing component or prefab instance
- **WHEN** the Penpot UI builder updates an existing `TextMeshProUGUI` component whose features were previously `kern`-only, or re-applies to a prefab instance whose base already has `kern`, `mark`, and `mkmk`
- **THEN** the stale component is updated to `[kern, mark, mkmk]` and the matching prefab instance receives no spurious `m_ActiveFontFeatures` prefab override

#### Scenario: Rebuilding popup and login views
- **WHEN** **Chang → Design System → Build Views** runs
- **THEN** all text components in `Assets/Project/UI/Views/` — including `Popup/LabelAndInput.prefab`'s input text (`Field/Text Area/Text`), `Popup/Header.prefab`, `Popup/Label.prefab`, and `LoginView.prefab`'s hint texts — keep `kern`, `mark`, and `mkmk` active

### Requirement: Stacked Thai tone marks render lifted above upper vowels
Thai words with tone marks stacked over upper vowels and tone marks over base consonants SHALL render with each tone mark positioned above the upper vowel rather than overlapping it, in both the Unity Editor and WebGL builds.

#### Scenario: Stacked Thai test words in the Editor
- **WHEN** `ที่นี่`, `น้ำ`, `สวัสดี`, `ที่`, `ปี่`, and `กี่` are rendered in Play mode with `NotoSansThaiLooped-Regular SDF` and `Prompt-Regular SDF` using active features `kern`, `mark`, and `mkmk`
- **THEN** each font asset loads both mark-to-base and mark-to-mark adjustment records, every stacked tone mark (`่` U+0E48) has a higher vertical mesh position than its preceding upper vowel (`ี` U+0E35) with no overlap in `ที่นี่`, `ที่`, `ปี่`, and `กี่`, and a Game view screenshot confirms readable mark placement for all six words (including `น้ำ` and `สวัสดี`) with zero TMP missing-character warnings

#### Scenario: Stacked Thai tone marks in WebGL on dev
- **WHEN** a WebGL Release build of this branch is deployed to `dev.kruchaang.win` (with matching dev content release) and opened in Orca's browser
- **THEN** Thai UI and lesson words containing stacked upper vowels and tone marks render with tone marks lifted above upper vowels and without TMP errors or missing-character warnings for Thai, Latin, or Cyrillic
