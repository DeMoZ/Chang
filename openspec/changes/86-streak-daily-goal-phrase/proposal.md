# Proposal

## Why

GitHub issue #86 (`[UI] Streak, daily goal and phrase of the day`, split from the Penpot redesign #82): the lobby UI screens already include a streak chip (`Words` and `Sentences` headers), a streak card and daily goal card (`Profile`), and a "Phrase of the day" preview card (`Sentences`), but they are currently hidden by `DesignViewsBuilder` because the app has no backing data or logic for them. Connecting these elements completes the lobby redesign and gives learners daily motivation and a quick daily Thai phrase preview.

## What Changes

- **Profile persistence & guest merge**: Add streak and daily-goal fields (`StreakDays`, `DailyGoalLessons`, `LastLessonLocalDate` in local `yyyy-MM-dd` format) to `ProfileData` (synced via the existing `PrefsDataProvider` and `UnityCloudDataProvider` under `ProfileData`, and merged cleanly in `PlayerDataMerge.MergeProfile` during guest upgrade).
- **Daily activity tracking service**: Introduce `DailyActivityService` (bound in `GameInstaller`) to compute the active streak and today's completed lessons against the device's local calendar date (`DateTime.Now.Date`), using a fixed daily goal target of **3 completed lessons per day**, and to record a completed lesson (both Learn and Repetition) when `PagesState` reaches `PlayResultState`.
- **Phrase of the day service**: Introduce `PhraseOfTheDayService` (bound in `GameInstaller`) to deterministically pick one sentence per local calendar date from the loaded sentences catalog for the current learn language, apply the player's `Gender` setting to `Modifier.Gender` words, keep the base config word for `Modifier.Replaceable` words, and return the formatted Thai text, phonetics, and localized translation.
- **Lobby views & `DesignViewsBuilder`**: Unhide and wire:
  - `Content|Header|StreakChip` on `BookVocabularyView` and `BookSentencesView` (always shown, including `0`, non-interactive).
  - `Content|Preview` ("Phrase of the day") on `BookSentencesView`.
  - `Content|Cards` (`StreakCard` and `DailyGoal` with fill bar) on `ProfileView`.
- **Localization**: Provide the 4 new `Lobby` sheet rows (`Lobby.Sentences.PhraseOfTheDay`, `Lobby.Profile.DayStreak`, `Lobby.Profile.DailyGoal`, `Lobby.Profile.DailyGoalLessons`) for Roman to add to Google Sheets; wire English fallbacks in code/builder so the UI works before the sheet sync.
- **Documentation & tests**: Add EditMode unit and prefab-wiring tests, and update `Docs/ui-design-system.md`, `Docs/save-and-auth.md`, and `Docs/architecture.md`.

### Out of Scope

- Editable / customizable daily goal target (target is fixed at 3 completed lessons per day).
- Interactive actions on `StreakChip` or `DailyGoal` (both are display-only).
- Audio playback or tapping into a lesson from the "Phrase of the day" card (the Penpot `Preview` card has no sound or action button).
- Push notifications, streak freeze/recovery items, or historical streak calendars.
- Direct manual edits to `Assets/Resources/Localization/*.csv` (keys are added in Google Sheets only).
- Changes to Penpot source files or other unconnected redesign items (#85 word detail sheet, #88 dialogues, #89 alphabet).

## Capabilities

### New Capabilities

- `daily-activity-tracking`: Tracks the player's consecutive-day lesson streak and daily completed-lessons goal in local calendar time, persists and merges them with `ProfileData`, and displays them in the lobby streak chips and profile cards.
- `phrase-of-the-day`: Deterministically selects and formats one sentence per local calendar date for the Sentences lobby preview card, respecting player gender and interface language.

### Modified Capabilities

<!-- None: no existing capability specs change requirements. -->

## Impact

- **Profile & Save/Load**: `Assets/Project/Scripts/Profile/ProfileData.cs`, `Assets/Project/Scripts/Profile/PlayerDataMerge.cs` (no new Cloud Save keys; uses existing `ProfileData` key; reset/erase creates fresh `ProfileData`).
- **Services & DI**: New `DailyActivityService` and `PhraseOfTheDayService` in `Assets/Project/Scripts/Services/`, bound in `Assets/Project/Scripts/Game/Installers/GameInstaller.cs`, plus `ProjectConstants.cs` for `DAILY_GOAL_LESSONS`.
- **Lesson completion**: `Assets/Project/Scripts/Game/FSM/GameFSMStates/PagesState.cs` records completed lessons when entering `ChangTypes.Result` and saves profile data.
- **Lobby controllers & views**: `BookView.cs`, `BookSentencesView.cs`, `VocabularyController.cs`, `SentencesController.cs`, `ProfileView.cs`, `ProfileController.cs`.
- **Design system & prefabs**: `Assets/Project/Scripts/Editor/DesignSystem/DesignViewsBuilder.Screens.cs` and rebuilt view prefabs (`BookVocabularyView.prefab`, `BookSentencesView.prefab`, `ProfileView.prefab`, `MainUI.prefab`).
- **Tests & Docs**: New EditMode tests under `Assets/Project/Scripts/Editor/Tests/` and `Assets/Project/Tests/EditMode/`; updates to `Docs/ui-design-system.md`, `Docs/save-and-auth.md`, and `Docs/architecture.md`.
