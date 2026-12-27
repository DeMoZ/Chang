# Proposal

## Why

GitHub issue `DeMoZ/Chang#81` asks for sentences to invert their question direction based on mastery mark, mirroring how vocabulary exercises work in `WordHelper`. Currently `SentenceSelectWordState` hard-codes `isQuestInTranslation = false` (`// todo chang`) and ignores the flag in `SentenceSelectWordView`, so every sentence always plays as a native-to-Thai word-chip building exercise regardless of sentence mark. Reversing word-chip assembly into the player's native language is not feasible across Chang's 12 UI languages because word order, inflections, particles, and script segmentation differ sharply (including non-space-delimited scripts such as Chinese, Japanese, and Lao).

## What Changes

- Mirror `WordHelper.GetQuestInTranslation(mark)` for sentences so sentence direction follows the exact same mark progression as words:
  - Mark `0–2`: Thai-to-native translation mode (recognition first).
  - Mark `3–4`: native-to-Thai word-building mode (active Thai production, existing mechanic).
  - Mark `5–10`: random choice between Thai-to-native translation mode and native-to-Thai word-building mode.
- Implement Thai-to-native sentence translation mode as multiple-choice selection of full localized sentence translations (up to 4 distinct options), requiring zero Google Sheets or localization CSV changes and working uniformly across all 12 UI languages.
- Generate plausible translation distractors with priority for same-template `Replaceable` word variants (when the sentence contains replaceable words), followed by other sentences from the current lesson, the same sentence section, and the remaining sentence catalog, deduplicating by resolved localized text and avoiding unresolved `{0}` placeholders.
- Display the Thai sentence prompt with mark-gated Thai phonetics (`WordHelper.GetShowPhonetics`, hidden at mark `7+`) and play the Thai sentence audio word-by-word in Thai-to-native mode, while keeping existing Thai audio playback intact in native-to-Thai mode.
- Support the Hint button in Thai-to-native mode to reveal hidden Thai prompt phonetics (blocking mark increment via `OnHintUsed`, matching `SelectWord`), and disable the Hint button in native-to-Thai mode with a safe no-op in `ShowHint()` so it can no longer throw `NotImplementedException`.
- Update `SentenceSelectWordView` and `DesignViewsBuilder` so the sentence screen switches cleanly between the word-building layout and a vertical list of full-width translation option cards built from the Penpot `OptionCard` component (`SentenceOptionToggle.prefab`).
- Keep sentence mark progression (`+1` on correct without hint, `0` on correct with hint, `-3` and re-enqueue on wrong, no individual vocabulary word penalties in translation mode), feedback sheet display, and lesson result logging consistent across both modes.
- Update `Docs/learning-logic.md`, `Docs/ui-design-system.md`, and `Docs/known-issues.md` to document sentence direction progression, translation mode UI, and the resolved hard-coded direction/hint crash items.

### Out of Scope

- Changing the existing native-to-Thai build-Thai word-slot mechanics, `DisplayIndex` hiding rules, or `MixFiller` padding rules.
- Implementing a word-chip hint mechanic for native-to-Thai build-Thai mode beyond disabling the Hint button and removing the `NotImplementedException` crash.
- Adding chunk/token markup to Google Sheets or editing `Assets/Resources/Localization/*.csv` or imported `BookConfigs` assets.
- Recording or playing native-language sentence audio.
- Registering `SentenceSelectWordController` in `ScreenManager` or fixing unrelated tech debt listed in `Docs/known-issues.md`.

## Capabilities

### New Capabilities
- `sentence-translation-mode`: Mark-gated Thai-to-native sentence translation mode with full-sentence multiple-choice options, replaceable-word and book/lesson distractors, Thai sentence prompt with mark-gated phonetics and audio, hint support, and consistent scoring across lessons and repetition.

### Modified Capabilities
<!-- None: no existing capability specs cover sentence exercise gameplay. -->

## Impact

- **Runtime logic**: `Assets/Project/Scripts/ProjectConstants.cs`, `Assets/Project/Scripts/Game/WordHelper.cs` (reused directly), new pure helper for sentence translation option/prompt building under `Assets/Project/Scripts/Game/`, `Assets/Project/Scripts/Game/Core/Questions.cs`, `Assets/Project/Scripts/Game/FSM/GameFSMStates/PagesState.cs`, `Assets/Project/Scripts/Game/FSM/PagesFSMStates/SentenceSelectWordState.cs`, `Assets/Project/Scripts/Game/Pages/SentenceSelectWordScreen/SentenceSelectWordController.cs`, `Assets/Project/Scripts/Game/Pages/SentenceSelectWordScreen/SentenceSelectWordView.cs`.
- **UI & Design System**: `Assets/Project/Scripts/Editor/DesignSystem/DesignViewsBuilder.cs`, `Assets/Project/Scripts/Editor/DesignSystem/DesignViewsBuilder.Screens.cs`, regenerated `Assets/Project/UI/Views/SentenceSelectWordView.prefab`, and new full-width `Assets/Project/UI/Views/Items/SentenceOptionToggle.prefab`.
- **Tests**: New EditMode unit tests in `Assets/Project/Scripts/Editor/Tests/` for mark-based mode selection, option/distractor generation, placeholder resolution, deduplication, and phonetics/hint rules, plus prefab wiring verification in `Assets/Project/Tests/EditMode/`.
- **Documentation**: `Docs/learning-logic.md`, `Docs/ui-design-system.md`, and `Docs/known-issues.md`.
