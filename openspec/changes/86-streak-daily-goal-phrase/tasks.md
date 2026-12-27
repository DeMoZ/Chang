# Tasks

## 1. Profile Activity Model and Daily Activity Service

- [x] 1.1 Add `DAILY_GOAL_LESSONS = 3` to `Assets/Project/Scripts/ProjectConstants.cs`, add `StreakDays`, `DailyGoalLessons`, and `LastLessonLocalDate` (`yyyy-MM-dd`) JSON-serialized properties to `Assets/Project/Scripts/Profile/ProfileData.cs`, and extend `Assets/Project/Scripts/Profile/PlayerDataMerge.cs` (`MergeProfile`) to merge same-day, consecutive-day, and gap activity; verify JSON round-trip and merge cases via EditMode unit tests in `DailyActivityServiceTests`.
- [x] 1.2 Implement `Assets/Project/Scripts/Services/DailyActivityService.cs` with `DailyGoalTarget`, `GetCurrentStreak(DateTime)`, `GetTodayCompletedLessons(DateTime)`, and `RecordLessonCompletedAsync(CancellationToken)` (using local `DateTime.Now.Date`, guarding against westward clock rollback), bind it as `AsSingle` in `Assets/Project/Scripts/Game/Installers/GameInstaller.cs`, and hook `PagesState.OnContinueAsync` right before transitioning to `ChangTypes.Result` with a per-lesson `_isLessonCompletionRecorded` guard; verify all streak/daily-goal state transitions with `Assets/Project/Scripts/Editor/Tests/DailyActivityServiceTests.cs` passing in Unity EditMode Test Runner.
- [x] 1.3 Update `Docs/save-and-auth.md` (document new `ProfileData` fields and `PlayerDataMerge` rules) and `Docs/architecture.md` (add `DailyActivityService` to `GameInstaller` bindings); verify documented class names and paths match the implementation.

## 2. Phrase of the Day Service

- [x] 2.1 Extract Thai gender-word key resolution from `PagesState.InitSentence` into a shared helper (e.g. `Assets/Project/Scripts/Game/Core/SentenceGenderHelper.cs` or similar in `Chang.Core`) and implement `Assets/Project/Scripts/Services/PhraseOfTheDayService.cs` (bound as `AsSingle` in `GameInstaller`) with FNV-1a-sorted deterministic daily cycling, gender substitution, stable base words for `Modifier.Replaceable`, and formatted `LearnText`, `Phonetics`, and `Translation`; verify with `Assets/Project/Scripts/Editor/Tests/PhraseOfTheDayServiceTests.cs` passing in Unity EditMode Test Runner.
- [x] 2.2 Update `Docs/architecture.md` to list `PhraseOfTheDayService` in `GameInstaller` bindings; verify binding name and path match the code.

## 3. Lobby Views, Controllers, and DesignViewsBuilder

- [x] 3.1 Update `BookView.cs`, `BookSentencesView.cs`, `ProfileView.cs`, `VocabularyController.cs`, `SentencesController.cs`, and `ProfileController.cs` to bind and render the streak chip (`BookView.SetStreak`), the Phrase of the day card (`BookSentencesView.SetPhraseOfTheDay`), and the Profile streak and daily goal cards (`ProfileView.SetStreak`, `ProfileView.SetDailyGoal` using `Lobby.Profile.DailyGoalLessons` with fallback `"{0} / {1} lessons"` and `LoadingFillBar`); verify compilation cleanly with zero Unity Editor warnings/errors.
- [x] 3.2 Update `Assets/Project/Scripts/Editor/DesignSystem/DesignViewsBuilder.Screens.cs` to show and wire `Content|Header|StreakChip` (non-interactive) in `BuildBook`, `Content|Preview` (localized caption `Lobby.Sentences.PhraseOfTheDay` + wrapping dynamic texts) for `BookSentencesView`, and `Content|Cards` (`StreakCard` + `DailyGoal` with localized labels `Lobby.Profile.DayStreak` / `Lobby.Profile.DailyGoal`, width-fitted text, and `FillBar`) in `BuildProfile`, then run **Chang → Design System → Build Views** to rebuild `BookVocabularyView.prefab`, `BookSentencesView.prefab`, `ProfileView.prefab`, and `MainUI.prefab`; verify with new `Assets/Project/Tests/EditMode/LobbyActivityViewsPrefabTests.cs` passing in Unity EditMode Test Runner.
- [x] 3.3 Update `Docs/ui-design-system.md` to move streak chip, daily goal, and phrase of the day (#86) from *Not connected yet* into *Screen data* and list `LobbyActivityViewsPrefabTests` under *Tests*; verify no stale #86 references remain in *Not connected yet*.

## 4. Integration, Regression, and WebGL Verification

- [x] 4.1 Run the full Unity EditMode test suite (including `DailyActivityServiceTests`, `PhraseOfTheDayServiceTests`, `LobbyActivityViewsPrefabTests`, `TmpFontFeaturesTests`, `DynamicFontAssetTests`, `DesignSystemSubMeshTests`, and `LanguageFontCoverageTests`) and confirm Unity Editor quits cleanly with no dirty dynamic font assets.
- [ ] 4.2 Build and inspect a local WebGL build: verify `StreakChip` (`0` before playing, `1` after finishing a Learn or Repetition lesson, unchanged after exiting early) on Words and Sentences tabs, `Preview` ("Phrase of the day" with Thai, phonetics, translation, updating when switching gender/language) on Sentences tab, and `StreakCard` + `DailyGoal` (`0 / 3 lessons` → `1 / 3 lessons` with progress bar) on Profile tab at desktop and mobile (~375 px) widths.
- [ ] 4.3 Verify the same streak, daily goal, and Phrase of the day flows on the staging WebGL deploy (`staging.kruchaang.win`) after deploying the change, and confirm the 4 new `Lobby` localization rows from `design.md` (Section 6) are handed off to Roman for Google Sheets (never editing `Assets/Resources/Localization/Lobby.csv` directly).

## Workflow follow-up

- After Roman adds the 4 `Lobby` rows in Google Sheets and runs **Download Sheets**, re-run `python3 Tools/Fonts/subset_fallbacks.py --check` (and regenerate fallback subsets if any new CJK/Hangul/Lao code points were introduced) and run `LanguageFontCoverageTests`.
- Archive the change via `/opsx:archive` in a separate session once implementation, tests, and review are green.
