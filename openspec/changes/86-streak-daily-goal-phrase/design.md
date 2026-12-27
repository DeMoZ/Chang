# Design

## Context

See `proposal.md` for motivation and scope (GitHub issue #86).

Currently:
- `DesignViewsBuilder.Screens.cs` hides `Content|Header|StreakChip` in `BuildBook`, hides `Content|Preview` for `BookSentencesView`, and hides `Content|Cards` (`StreakCard` + `DailyGoal`) in `BuildProfile`.
- `ProfileData` stores `Name`, `Gender`, `Mascot`, `LearnLanguage`, `NativeLanguage`, `UnityCloudSavePlayerId`, and `UtcTime`, persisted under the single `ProfileData` key via `PrefsDataProvider` and `UnityCloudDataProvider`.
- `PagesState.OnContinueAsync` transitions to `ChangTypes.Result` at a single exit point when `lesson.QuestionQueue.Count == 0` for both Learn and Repetition lessons.
- `GameInstaller` binds game-scene services (`RepetitionService`, `RepetitionLessonBuilder`, `SectionSortService`, etc.) as `AsSingle`.
- `Assets/Project/Scripts/Editor/Tests/` compiles in `Assembly-CSharp-Editor` (can unit-test runtime C# services directly), while `Assets/Project/Tests/EditMode/` (`Chang.Tests.EditMode.asmdef`) tests generated prefabs via `SerializedObject`.

## Goals / Non-Goals

**Goals:**
- Reuse the existing `ProfileData` persistence, sync, guest-upgrade merge, and account-deletion pipeline without adding new Cloud Save keys.
- Keep date-dependent streak, daily goal, and phrase-of-the-day logic pure and injectable (`DateTime localDate` overloads) so EditMode unit tests cover all date-boundary edge cases deterministically.
- Wire Penpot-generated view prefabs cleanly through `DesignViewsBuilder` so future Penpot re-imports preserve all logic and references.
- Follow `Docs/architecture.md` (Controller + View screens, `AsSingle` services in `GameInstaller`) and `Docs/localization.md` (Google Sheets source of truth with English runtime fallbacks).

**Non-Goals:**
- Adding a separate Cloud Save key for daily activity.
- Introducing Penpot component edits or new UI layouts.
- Supporting editable daily goals, audio playback on the Phrase of the day card, or streak freezes.

## Decisions

### 1. Persist streak and daily goal fields directly on `ProfileData`

Add three serialized `[JsonProperty]` properties to `Assets/Project/Scripts/Profile/ProfileData.cs`:
- `int StreakDays { get; set; }` (default `0`)
- `int DailyGoalLessons { get; set; }` (default `0`)
- `string LastLessonLocalDate { get; set; }` (local ISO date `"yyyy-MM-dd"`, default `null`)

**Rationale:**
- Every completed lesson updates both streak and daily goal on the same local calendar date, so one `LastLessonLocalDate` field is the single source of truth for both counters and prevents them from drifting apart.
- Reuses `ProfileService.SaveProfileDataAsync` (which stamps `UtcTime = DateTime.UtcNow` and writes to both `PrefsDataProvider` and `UnityCloudDataProvider`), `ProfileService.LoadStoredData` (syncs newer copy by `UtcTime`), `ProfileService.ResetPlayerData` / `UnityCloudDataProvider.EraseAllAsync` (creates `new ProfileData()`, automatically zeroing all fields), and `EditorCheckSaveLoad.asset`.
- Storing `"yyyy-MM-dd"` rather than a `DateTime` avoids UTC/local kind conversion issues across Newtonsoft JSON serialization and timezone changes.

**Alternative considered:** Storing activity in a new Cloud Save key or deriving it from `VocabularyQuestLog`/`SentenceQuestLog` timestamps. Rejected because quest logs are truncated to `LOG_LIMIT = 10` per key and do not record lesson completion boundaries (an abandoned lesson still saves per-answer logs), and a new Cloud Save key adds extra network/erase/merge plumbing for three scalar fields.

### 2. `DailyActivityService` in `GameInstaller` + lesson-completion hook in `PagesState`

Create `Assets/Project/Scripts/Services/DailyActivityService.cs`, bound in `GameInstaller` via `Container.BindInterfacesAndSelfTo<DailyActivityService>().AsSingle()`. Add `public const int DAILY_GOAL_LESSONS = 3;` to `ProjectConstants.cs`.

Core API (with internal/public `DateTime localDate` overloads defaulting to `DateTime.Now.Date` for testability):
- `int DailyGoalTarget => ProjectConstants.DAILY_GOAL_LESSONS;`
- `int GetCurrentStreak()` / `int GetCurrentStreak(DateTime localDate)`:
  - Parse `LastLessonLocalDate` with `DateTime.TryParseExact(..., "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var lastDate)`.
  - If invalid or `StreakDays <= 0`: return `0`.
  - If `lastDate >= localDate.AddDays(-1)`: return `StreakDays` (covers today, yesterday, and westward clock/timezone rollback where `lastDate > localDate`).
  - Otherwise (`lastDate < localDate.AddDays(-1)`): return `0`.
- `int GetTodayCompletedLessons()` / `int GetTodayCompletedLessons(DateTime localDate)`:
  - If valid `lastDate` and `lastDate == localDate`: return `Math.Max(0, DailyGoalLessons)`.
  - Otherwise: return `0`.
- `UniTask RecordLessonCompletedAsync(CancellationToken ct)` (delegating state mutation to a pure `RecordLessonCompleted(ProfileData profile, DateTime localDate)` helper, then awaiting `_profileService.SaveProfileDataAsync(ct)`):
  - No valid `lastDate` or `lastDate < localDate.AddDays(-1)`: `StreakDays = 1`, `DailyGoalLessons = 1`, `LastLessonLocalDate = todayStr`.
  - `lastDate == localDate`: `StreakDays = Math.Max(1, StreakDays)`, `DailyGoalLessons = Math.Max(0, DailyGoalLessons) + 1`.
  - `lastDate == localDate.AddDays(-1)`: `StreakDays = Math.Max(1, StreakDays) + 1`, `DailyGoalLessons = 1`, `LastLessonLocalDate = todayStr`.
  - `lastDate > localDate` (device clock rolled back / westward travel): `StreakDays = Math.Max(1, StreakDays)`, `DailyGoalLessons = Math.Max(0, DailyGoalLessons) + 1`, keep `LastLessonLocalDate` unchanged so clock rollback cannot farm streak increments.

**Hook point in `PagesState`:**
- Track `private bool _isLessonCompletionRecorded;` reset in `Enter()`.
- In `PagesState.OnContinueAsync`, inside `if (lesson.QuestionQueue.Count == 0)` right before `SwitchState(ChangTypes.Result)`, if `!_isLessonCompletionRecorded`: set `_isLessonCompletionRecorded = true` and `await _dailyActivityService.RecordLessonCompletedAsync(ct)`.
- Both `GameType.Learn` (Vocabulary and Sentences) and `GameType.Repetition` (Words, Sentences, Mixed) funnel through this single point; early exits via `ExitToLobby()` never reach it.
- Awaiting save before switching to `PlayResultState` ensures progress is saved even if the player closes the browser tab/app on the Result screen.

**Alternative considered:** Putting recording inside `PlayResultState.Enter()`. Rejected because `PlayResultState.Enter()` is synchronous (`void`), whereas `PagesState.OnContinueAsync` already owns the async `CancellationToken` lifecycle and is where lesson progress is finalized.

### 3. Guest upgrade merge in `PlayerDataMerge.MergeProfile`

Extend `PlayerDataMerge.MergeProfile(ProfileData account, ProfileData guest)` to merge `(StreakDays, DailyGoalLessons, LastLessonLocalDate)` without losing progress:
- Parse both dates (`yyyy-MM-dd`).
- Only one side has a valid date → adopt that side's three fields.
- Same valid date → keep date, `StreakDays = Math.Max(account.StreakDays, guest.StreakDays)`, `DailyGoalLessons = Math.Max(0, account.DailyGoalLessons) + Math.Max(0, guest.DailyGoalLessons)`.
- Different valid dates (let `newer` and `older` be the two profiles):
  - `LastLessonLocalDate = newer.LastLessonLocalDate`, `DailyGoalLessons = newer.DailyGoalLessons`.
  - If `newerDate == olderDate.AddDays(1)`: `StreakDays = Math.Max(newer.StreakDays, Math.Max(0, older.StreakDays) + 1)` (preserves a continuous streak across guest/account).
  - Else: `StreakDays = newer.StreakDays`.

### 4. `PhraseOfTheDayService` in `GameInstaller` + shared gender word resolution

Create `Assets/Project/Scripts/Services/PhraseOfTheDayService.cs`, bound in `GameInstaller` as `AsSingle`, returning a `PhraseOfTheDayData` struct/class (`LearnText`, `Phonetics`, `Translation`, `SentenceKey`), or `null` if no sentences are loaded.

**Selection algorithm (pure, deterministic, no back-to-back repeats):**
1. Collect all sentences from `GameBus.Sentences.Values` that have valid `SentenceWords` (all referenced `WordKey`s exist in `GameBus.Words`). If empty, return `null`.
2. Sort candidates by a stable 32-bit FNV-1a hash of `SentenceKey` (UTF-8 / char sequence), breaking ties by `StringComparer.Ordinal` on `SentenceKey`.
   - *Why hash-sorted instead of alphabetical?* Alphabetical order (`Cloths Market/...`, `Food Market/...`) would show 19 Food Market phrases consecutively. Stable FNV-1a ordering mixes sections naturally while remaining 100% deterministic across platforms/WebGL/Android and independent of `Dictionary` iteration order.
3. Compute `dayIndex = (localDate.Date - Epoch).Days` (where `Epoch = new DateTime(2026, 1, 1)`), and pick `candidates[((dayIndex % count) + count) % count]`.
   - Guarantees the same phrase all day and guarantees consecutive days never repeat the same phrase for a full cycle of `count` days.

**Word resolution & formatting:**
- Clone `new Sentence(selected)` so `GameBus.Sentences` is never mutated.
- For `Modifier.Gender` words when `LearnLanguage == Languages.Thai`: resolve the `WordKey` using a shared static helper (extracted from `PagesState.InitSentence`'s gender switch into e.g. `SentenceGenderHelper.ResolveWordKey(string wordKey, GenderType gender)` so `PagesState` and `PhraseOfTheDayService` share the exact same mapping and never drift).
- For `Modifier.Replaceable` words: leave the configured base `WordKey` untouched (no random substitution).
- `LearnText`: `string.Join("", resolved.SentenceWords.Select(sw => words[sw.WordKey].LearnWord))` (matches `RepetitionController.CreateSentenceItem` and `SentenceSelectWordState.GetResult`).
- `Phonetics`: `string.Join(" ", resolved.SentenceWords.Select(sw => words[sw.WordKey].Phonetics).Where(p => !string.IsNullOrWhiteSpace(p)))`.
- `Translation`: `resolved.GetTranslation(words)` (uses `LocalizationService.Localize(SentenceKey, DefaultTranslation)` and substitutes `{0}` with base replaceable word's translation).

### 5. Lobby views, controllers, and `DesignViewsBuilder` wiring

- **`BookView` (`Assets/Project/Scripts/Game/MainTabs/BookScreen/BookView.cs`)**:
  - Add optional serialized field `[SerializeField] private TMP_Text streakText;`.
  - Add `public void SetStreak(int streakDays)` → updates `streakText.text = streakDays.ToString()` when non-null.
  - In `DesignViewsBuilder.BuildBook`: replace `Hide(root, "Content|Header|StreakChip")` with `Show(Q(root, "Content|Header|StreakChip"))` and wire `streakText` to `Q(root, "Content|Header|StreakChip").GetComponentInChildren<TMP_Text>(true)`. Do not attach a `Button` (non-interactive).
  - `VocabularyController` and `SentencesController` inject `DailyActivityService` and call `_view.SetStreak(_dailyActivityService.GetCurrentStreak())` inside `SetAsync`.

- **`BookSentencesView` (`Assets/Project/Scripts/Game/MainTabs/BookScreen/SentencesBookScreen/BookSentencesView.cs`)**:
  - Add optional serialized fields: `GameObject phraseCardRoot`, `TMP_Text phraseLearnText`, `TMP_Text phrasePhoneticsText`, `TMP_Text phraseTranslationText`.
  - Add `public void SetPhraseOfTheDay(PhraseOfTheDayData? phrase)`: sets `phraseCardRoot.SetActive(phrase.HasValue)` and populates the three texts when present.
  - In `DesignViewsBuilder.BuildMainUi` / `BuildBook`: stop hiding `"Content|Preview"` for `BookSentencesView`; show it and wire:
    - Caption (`Q(preview, "Phrase of the day")`): `Localize(..., "Lobby.Sentences.PhraseOfTheDay", "Phrase of the day")`.
    - Identify the 4 `TMP_Text` direct children of `Content|Preview` in sibling order (`[0]` caption, `[1]` Thai learn text, `[2]` phonetics, `[3]` translation) so sample text edits in Penpot do not break builder paths.
    - Enable `TextWrappingModes.Normal` and disable `LayoutNoShrink` on the three dynamic texts (`learn`, `phonetics`, `translation`) so longer sentences wrap inside the card cleanly.
  - `SentencesController` injects `PhraseOfTheDayService` and calls `_view.SetPhraseOfTheDay(_phraseOfTheDayService.GetPhraseOfTheDay())` inside `SetAsync`.

- **`ProfileView` & `ProfileController` (`Assets/Project/Scripts/Game/MainTabs/ProfileScreen/`)**:
  - Add optional serialized fields to `ProfileView`: `TMP_Text streakValueText`, `TMP_Text dailyGoalValueText`, `LoadingFillBar dailyGoalBar`.
  - Add `public void SetStreak(int streakDays)` and `public void SetDailyGoal(int completedLessons, int targetLessons)`:
    - `dailyGoalValueText.text = string.Format(LocalizationService.Localize("Lobby.Profile.DailyGoalLessons", "{0} / {1} lessons"), completedLessons, targetLessons);`
    - `dailyGoalBar.SetProgress(targetLessons > 0 ? (float)completedLessons / targetLessons : 0f);` (`LoadingFillBar.SetProgress` already clamps to `[0, 1]` and hides the fill when `0`).
  - In `DesignViewsBuilder.BuildProfile`:
    - Replace `Hide(root, "Content|Cards")` with `Show(Q(root, "Content|Cards"))`.
    - Locate `Chang DS / StreakCard` and `Chang DS / DailyGoal` under `Content|Cards`.
    - Localize `StreakCard|Label` with `"Lobby.Profile.DayStreak"` (`"day streak · วันติดต่อกัน"`), `DailyGoal|Label` with `"Lobby.Profile.DailyGoal"` (`"Daily goal"`).
    - Apply auto-size / width fitting (matching `FitWidth` pattern, inner card width ~196 px, `fontSizeMin = 14`–`16`, keeping `TextAlignmentOptions.Left` as designed) on `StreakCard|Label` and `DailyGoal|Value` so longer translations (Russian, German, French, etc.) do not clip outside the 232-wide cards.
    - Wire `FillBar(Q(dailyGoal, "Bar"))` to `dailyGoalBar`, `Q<TMP_Text>(streakCard, "Row|Value")` to `streakValueText`, and `Q<TMP_Text>(dailyGoal, "Value")` to `dailyGoalValueText`.
  - `ProfileController` injects `DailyActivityService` and updates streak and daily goal inside `UpdateScreen()` (which runs on tab open and after language change).

### 6. Localization rows for Google Sheets (`Lobby` sheet)

Never edit `Assets/Resources/Localization/Lobby.csv` directly. Provide these 4 rows for Roman to append to the `Lobby` Google Sheet and re-sync via **Download Sheets** (followed by `python3 Tools/Fonts/subset_fallbacks.py` if any new CJK/Hangul/Lao glyphs are added):

| Key | English | Russian | German | French | ChineseSimplified | ChineseTraditional | Malay | Indonesian | Korean | Japanese | Lao | Vietnamese |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| `Lobby.Sentences.PhraseOfTheDay` | Phrase of the day | Фраза дня | Satz des Tages | Phrase du jour | 每日一句 | 每日一句 | Frasa hari ini | Frasa hari ini | 오늘의 문장 | 今日のフレーズ | ປະໂຫຍກປະຈຳວັນ | Câu nói hôm nay |
| `Lobby.Profile.DayStreak` | day streak · วันติดต่อกัน | дней подряд · วันติดต่อกัน | Tage in Folge · วันติดต่อกัน | jours d’affilée · วันติดต่อกัน | 天连续 · วันติดต่อกัน | 天連續 · วันติดต่อกัน | hari berturut-turut · วันติดต่อกัน | hari berturut-turut · วันติดต่อกัน | 일 연속 · วันติดต่อกัน | 日連続 · วันติดต่อกัน | ມື້ຕິດຕໍ່ກັນ · วันติดต่อกัน | ngày liên tiếp · วันติดต่อกัน |
| `Lobby.Profile.DailyGoal` | Daily goal | Цель на день | Tagesziel | Objectif du jour | 每日目标 | 每日目標 | Matlamat harian | Target harian | 일일 목표 | 今日の目標 | ເປົ້າໝາຍປະຈຳວັນ | Mục tiêu hôm nay |
| `Lobby.Profile.DailyGoalLessons` | {0} / {1} lessons | уроков: {0} / {1} | {0} / {1} Lektionen | {0} / {1} leçons | {0} / {1} 课 | {0} / {1} 課 | {0} / {1} pelajaran | {0} / {1} pelajaran | 레슨 {0} / {1} | {0} / {1} レッスン | {0} / {1} ບົດຮຽນ | {0} / {1} bài học |

### 7. Documentation updates

The following `Docs/` pages MUST be updated in the same change:
- `Docs/ui-design-system.md`: remove streak chip, daily goal, and "phrase of the day" (#86) from *Not connected yet*; add them to *Screen data*; document `LobbyActivityViewsPrefabTests` under *Tests*.
- `Docs/save-and-auth.md`: document `StreakDays`, `DailyGoalLessons`, and `LastLessonLocalDate` in `ProfileData` and their guest-upgrade merge rules in `PlayerDataMerge`.
- `Docs/architecture.md`: add `DailyActivityService` and `PhraseOfTheDayService` to the `GameInstaller` bindings row.

## Risks / Trade-offs

- **Local date across devices/timezones** → Storing `"yyyy-MM-dd"` and checking `lastDate > localDate` prevents a streak break or rollback-farming when traveling across timezones; switching devices in different timezones on the exact boundary hour can briefly differ by 1 day, which is acceptable and expected for local-midnight semantics.
- **Midnight rollover while staying in Lobby** → Streak/daily goal/phrase refresh whenever a tab is opened (`SetAsync` / `UpdateScreen`), so switching tabs or returning from a lesson after midnight immediately picks up the new local date.
- **Long localized strings inside 232-wide Profile cards or Preview card** → Enabling wrapping on `Preview` dynamic texts and auto-sizing (`FitWidth`-style) on `DailyGoal|Value` and `StreakCard|Label` prevents clipping across all 12 languages; verified visually in WebGL and in EditMode prefab tests.
- **Dynamic TMP font assets & active font features** → Rebuilding views in Unity must preserve `kern`/`mark`/`mkmk` (`TmpFontFeaturesTests`) and leave dynamic font assets cleared (`DynamicFontAssetTests`); Editor must be quit cleanly before committing.
- **Google Sheet sync timing** → Until Roman pastes the 4 rows into Google Sheets and downloads sheets, English fallbacks display cleanly in all views without missing-key strings.
