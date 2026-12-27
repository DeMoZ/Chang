# Spec Delta

## Purpose

Defines the bottom detail sheet opened from the Repetition screen's "Recent answers" list, showing Thai text, phonetics (for words), translation, mastery progress, recent answer history, and on-demand audio playback with full resource cleanup on close.

## ADDED Requirements

### Requirement: Tapping a recent answer opens the detail sheet
Every row in the Repetition screen's "Recent answers" list SHALL be tappable and SHALL open the detail sheet for that played word or sentence over the Repetition screen and bottom tab bar.

#### Scenario: Open detail sheet for a played word
- **WHEN** the learner is on the Repeat tab and taps a word row in "Recent answers"
- **THEN** the dimmed scrim and bottom detail sheet appear over the Repeat screen and tab bar
- **AND** the sheet displays that word's Thai text, phonetics, localized translation, mastery progress, and recent answer history

#### Scenario: Open detail sheet for a played sentence
- **WHEN** the learner is on the Repeat tab and taps a sentence row in "Recent answers"
- **THEN** the dimmed scrim and bottom detail sheet appear over the Repeat screen and tab bar
- **AND** the sheet displays that sentence's Thai text, localized translation, mastery progress, and recent answer history
- **AND** the phonetics text is hidden

### Requirement: Sheet layout follows the design and hides unavailable metadata
The detail sheet SHALL render the Penpot `WordDetailSheet` layout without a word picture, SHALL hide the tone badges row until tone metadata exists, and SHALL wrap long Thai text, phonetics, and translations cleanly within the sheet width on both phone (~375 px) and wide desktop WebGL viewports.

#### Scenario: Tone badges row is hidden
- **WHEN** the detail sheet opens for any word or sentence
- **THEN** the tone badges row is hidden and leaves no unintended blank gap in the sheet layout

#### Scenario: Long sentence or translation wraps inside the sheet
- **WHEN** the detail sheet opens for a multi-word Thai sentence or a long translation
- **THEN** the Thai text and translation wrap inside the sheet bounds without horizontal clipping
- **AND** the sheet height adjusts to fit its visible content

### Requirement: Mastery progress and recent answer history reflect stored logs
The detail sheet SHALL display the item's current mastery value out of the maximum mark (`10`), light the matching number of mastery meter segments (`0` to `10`), and show up to the 7 most recent answer outcomes in chronological order with distinct colors for correct and wrong answers.

#### Scenario: Word with mark 6 and 5 recorded answers
- **WHEN** the detail sheet opens for an item with mark `6` and `5` answers in its log
- **THEN** the mastery label shows `6` out of `10` and the first `6` of `10` mastery meter segments are lit
- **AND** the history label reflects `5` answers and displays `5` colored dots matching the chronological outcomes, with the remaining `2` dots hidden

#### Scenario: Item with more than 7 recorded answers
- **WHEN** the detail sheet opens for an item whose log contains `10` answers
- **THEN** the sheet displays the `7` most recent answers in chronological order across all `7` dots
- **AND** the history label reflects `7` answers

#### Scenario: Item with zero recorded answers
- **WHEN** the detail sheet opens for an item whose answer history queue is empty
- **THEN** the recent answers block is hidden while the mastery block remains visible

### Requirement: On-demand audio playback supports words and sentences
The detail sheet SHALL load pronunciation audio on demand when opened and SHALL let the learner play and stop normal pronunciation for both words and sentences, plus slow pronunciation for words that have a slow recording.

#### Scenario: Play and stop normal word audio
- **WHEN** the detail sheet is open for a word and its normal audio clip is loaded
- **THEN** tapping the normal Sound button plays the word audio
- **AND** tapping the Sound button again while playing stops playback

#### Scenario: Slow audio button shown only when a slow recording exists
- **WHEN** the detail sheet opens for a word that has a slow audio asset
- **THEN** the Sound Slow button is visible and plays the slow recording when tapped
- **WHEN** the detail sheet opens for a word without a slow audio asset
- **THEN** the Sound Slow button is hidden

#### Scenario: Sentence audio plays word-by-word and hides slow button
- **WHEN** the detail sheet opens for a sentence
- **THEN** the Sound Slow button is hidden
- **AND** tapping the normal Sound button plays the sentence's words sequentially without gaps, and tapping again stops playback

#### Scenario: Audio buttons reflect missing or unavailable recordings gracefully
- **WHEN** an audio clip fails to load or does not exist for an item
- **THEN** the sheet remains usable without unhandled errors and hides or disables the unavailable sound action

### Requirement: Sheet closes cleanly and disposes handlers and loaded content
Closing the detail sheet—by tapping the scrim, tapping the grabber, switching lobby tabs, or leaving the lobby—SHALL hide the sheet, stop any active audio playback, cancel in-flight asset loads, unsubscribe audio and UI handlers, and release all loaded audio asset handles.

#### Scenario: Close sheet by tapping the scrim
- **WHEN** the detail sheet is open (with audio playing or idle) and the learner taps the dimmed scrim outside the sheet
- **THEN** audio playback stops immediately
- **AND** all loaded audio asset handles are released, audio listeners are unregistered, and the sheet is hidden

#### Scenario: Close sheet while audio is still loading
- **WHEN** the learner opens the detail sheet and closes it before the on-demand audio load completes
- **THEN** the in-flight load is cancelled
- **AND** no audio plays after close and no loaded asset handle is leaked

#### Scenario: Switch tabs or leave lobby while sheet is open
- **WHEN** the detail sheet is open and the learner leaves the Repeat tab or exits the lobby into a lesson
- **THEN** the sheet closes and performs the same cleanup of playback, handlers, and loaded asset handles

#### Scenario: Re-open sheet repeatedly without duplicate handlers
- **WHEN** the learner opens, closes, and re-opens the detail sheet for different words and sentences
- **THEN** each sound button triggers playback once per tap and previously loaded audio assets are no longer retained

### Requirement: Sheet labels are localized with English fallbacks
The dynamic mastery and recent-answers labels on the detail sheet SHALL use `LocalizationService` keys from the `Lobby` sheet with English fallbacks so the sheet renders cleanly before and after the new rows are added to Google Sheets.

#### Scenario: Labels render before new sheet rows are downloaded
- **WHEN** the new localization keys are not yet present in `Lobby.csv`
- **THEN** the sheet displays formatted English fallback labels (`Mastery {0} / {1}` and `Last {0} answers`)

#### Scenario: Labels render in the selected interface language
- **WHEN** the new localization keys are present in `Lobby.csv` and the learner selects a supported language
- **THEN** the mastery and recent-answers labels display in the selected language with the current counts formatted in place

### Requirement: Generated sheet view preserves TMP font features and wiring
Building views via `DesignViewsBuilder` SHALL produce `WordDetailSheetView` wired to its visible UI elements and nested inside `MainUI` without introducing `m_ActiveFontFeatures` prefab overrides on TMP texts.

#### Scenario: Rebuilt view prefab passes prefab and font-feature checks
- **WHEN** `DesignViewsBuilder.BuildAll` regenerates the view prefabs
- **THEN** `WordDetailSheetView` has all required serialized references wired to active objects inside the sheet, `Tones` hidden, `LogItem` wired with a clickable button, and all TMP text components keep the required `kern`, `mark`, and `mkmk` font features without prefab overrides
