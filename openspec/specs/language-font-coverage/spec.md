# language-font-coverage Specification

## Purpose

Ensures that every enabled language in Chang — including Simplified Chinese, Traditional Chinese, Korean, Japanese, and Lao — renders its native display name and existing localized UI and lesson translations with real TextMesh Pro glyphs in the Editor and in WebGL, without breaking Latin, Thai, or Cyrillic font ownership or bloating the WebGL download.

## Requirements

### Requirement: Enabled language display names have font coverage
Every character in the `DisplayName` of every enabled language in `Assets/Project/Resources/LanguagesConfig.asset` SHALL be covered by the configured TextMesh Pro font and global fallback chain so each language name renders with real glyphs and no missing-glyph box.

#### Scenario: All twelve enabled language names render in the Editor
- **WHEN** a TextMesh Pro text using `Prompt-Regular SDF` or `Prompt-SemiBold SDF` renders every enabled `DisplayName` from `Assets/Project/Resources/LanguagesConfig.asset` (`English`, `Русский`, `Deutsch`, `Français`, `简体中文`, `繁體中文`, `Bahasa Melayu`, `Bahasa Indonesia`, `한국어`, `日本語`, `ລາວ`, `Tiếng Việt`) in Play mode
- **THEN** no character resolves to the missing-glyph character (`U+25A1` or `U+0000`), every character resolves to a non-null font asset, the Editor log contains no TMP missing-character warning (`font asset or any potential fallbacks`), and a Game view screenshot shows all twelve language names legibly

#### Scenario: All twelve enabled language names render in WebGL on dev
- **WHEN** the branch build is deployed to `dev.kruchaang.win` and the Profile language selector popup is opened in Orca's browser
- **THEN** all twelve enabled language names render with real glyphs (no missing-glyph boxes) and the browser console emits no TMP missing-character warning (`font asset or any potential fallbacks`)

#### Scenario: Disabled Hindi entry stays outside standard-TMP coverage
- **WHEN** `LanguagesConfig.asset` keeps `Hindi` (`हिन्दी`) with `Enabled: 0`
- **THEN** `Hindi` is not shown in the Profile language selector and is excluded from the enabled-language coverage requirement until Indic complex shaping is supported

### Requirement: Enabled localization translations have font coverage
Every character appearing in any enabled language column across `Assets/Resources/Localization/*.csv` SHALL be covered by the configured TextMesh Pro font and global fallback chain so selecting any enabled language renders its UI and lesson translations without missing-glyph boxes.

#### Scenario: Automated EditMode check covers enabled language names and CSV translations
- **WHEN** the EditMode tests run
- **THEN** a test inspects every enabled `DisplayName` in `Assets/Project/Resources/LanguagesConfig.asset` and every non-empty cell of every enabled language column in `Assets/Resources/Localization/*.csv` against the configured TMP font and fallback chain (reading static character tables and dynamic source TTF cmaps without mutating font assets on disk), and passes only if zero characters are uncovered

#### Scenario: Switching to CJK or Lao renders UI and lesson translations
- **WHEN** a player selects `简体中文`, `繁體中文`, `한국어`, `日本語`, or `ລາວ` in Profile → Language in the Editor or on `dev.kruchaang.win`
- **THEN** the Profile language row, tab bar labels (`Lobby.Tab.*`), and a lesson's translated word/prompt render with real glyphs and zero TMP missing-character warnings

### Requirement: Global fallback fonts preserve existing script ownership
Global fallback font assets listed in `Assets/TextMesh Pro/Resources/TMP Settings.asset` SHALL NOT contain Cyrillic code points or shadow the existing Latin, Vietnamese, and Thai project fonts, so established script-to-font assignments remain unchanged.

#### Scenario: Russian Cyrillic still resolves to LiberationSans SDF - Fallback
- **WHEN** Russian text (`Русский`, `Привет мир`) is rendered with `Prompt-Regular SDF` or `Prompt-SemiBold SDF`
- **THEN** every Cyrillic character resolves to `LiberationSans SDF - Fallback` rather than any newly added global fallback font, and an EditMode test asserts that no global fallback TTF contains Cyrillic code points (`U+0400`–`U+04FF`)

#### Scenario: Latin, Vietnamese, and Thai still resolve to project fonts
- **WHEN** English, French, German, Malay, Indonesian, Vietnamese (`Tiếng Việt`), and Thai text are rendered with `Prompt-Regular SDF` or `Prompt-SemiBold SDF`
- **THEN** every character resolves to the primary `Prompt-* SDF` font asset with no fallback triggered

### Requirement: Fallback fonts are reproducible and documented with WebGL size impact
The fallback font assets SHALL be shipped with their open-source license, reproducible from `LanguagesConfig.asset` and `Assets/Resources/Localization/*.csv` via a script in `Tools/Fonts/`, and documented in `Docs/` together with the measured WebGL download size impact and regeneration steps.

#### Scenario: WebGL size cost and maintenance workflow are documented
- **WHEN** the change is complete
- **THEN** `Docs/ui-design-system.md` and `Docs/localization.md` record the fallback font chain, its measured uncompressed `.data` and Brotli `.data.br` size impact, how to re-run the subset script after localization sheet updates, and why disabled Hindi (`हिन्दी`) requires Indic complex shaping
