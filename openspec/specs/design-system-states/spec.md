# design-system-states Specification

## Purpose

Ensures runtime UI state and selection switching preserves TextMesh Pro fallback glyphs across repaints and language changes while continuing to toggle design-owned visual layers.

## Requirements

### Requirement: Profile politeness cards keep their middle dot across language and selection changes
On the Profile screen, the "Speaking as" cards (`ครับ · ผม` and `ค่ะ · ฉัน`) SHALL continue to draw the middle dot `·` (U+00B7) between the Thai words after any number of interface language switches, profile updates, or politeness selection changes, in both the Editor and WebGL builds, without logging missing-character warnings.

#### Scenario: Switching interface language repeatedly on the Profile screen
- **WHEN** the player opens the Profile screen, switches the interface language from English to Russian, and switches back to English (or performs any further switches)
- **THEN** both "Speaking as" cards still draw `ครับ · ผม` and `ค่ะ · ฉัน` with the middle dot `·` visible, the romanised lines (`Kráp · Pǒm` and `Kâ · Chǎn`) still draw their middle dots, and no TextMesh Pro missing-character warning is logged for U+00B7

#### Scenario: Switching politeness option updates text colors without hiding the middle dot
- **WHEN** the player switches the "Speaking as" selection between Male (`ครับ · ผม`) and Female (`ค่ะ · ฉัน`)
- **THEN** the selected and unselected card borders and text colors update to match the design looks, and the middle dot `·` remains visible on both cards

### Requirement: Selection and state painters preserve TextMesh Pro fallback sub-meshes
Runtime selection and state painters SHALL NOT deactivate, capture, or overwrite the graphic color of TextMesh Pro fallback sub-mesh children (`TMP_SubMeshUI`) when switching visual states, regardless of whether those sub-meshes were created before or after the painter's initial snapshot.

#### Scenario: Fallback sub-mesh created after initial selection snapshot
- **WHEN** a selection painter captures its selected and normal looks before text mesh generation, a child text later spawns a fallback sub-mesh (such as `·` from `Prompt-SemiBold SDF` under `NotoSansThaiLooped-SemiBold SDF` or Cyrillic from `LiberationSans SDF - Fallback` under `Prompt`), and the selection is subsequently repainted
- **THEN** the fallback sub-mesh GameObject remains active in the hierarchy and its fallback glyphs remain rendered

#### Scenario: Fallback sub-mesh already present before initial selection snapshot
- **WHEN** a child text already has an active fallback sub-mesh (for example on startup in Russian) before a selection painter captures its looks, and the player switches selection between items
- **THEN** the fallback sub-mesh GameObject remains active with its own graphic color untouched while its parent text receives the painted state color

#### Scenario: Segmented controls keep Cyrillic labels when switched in Russian
- **WHEN** the interface language is Russian and the player switches between Repeat mode segments (`Слова`, `Предложения`, `Вперемешку`) or Login/Sign up tabs (`Вход`, `Регистрация`)
- **THEN** all Cyrillic labels remain visible and change color according to the active segment

#### Scenario: Variant state painter first applied after fallback sub-mesh creation
- **WHEN** a variant state painter applies a state for the first time on a hierarchy whose text child already has a fallback sub-mesh
- **THEN** the fallback sub-mesh GameObject remains active even though the source variant prefab does not contain it

### Requirement: Selection and state painters still toggle design-owned layers
Skipping TextMesh Pro fallback sub-meshes SHALL NOT change how selection and state painters show, hide, or recolor design-owned layers.

#### Scenario: Design-only layer present in one look is hidden in the other
- **WHEN** a selection or state painter switches to a look or variant that omits a design-owned layer (such as a `#stroke` outline or a `Check` badge)
- **THEN** that design-owned layer is deactivated as before, and reactivated when switching back to a look that includes it
