# Design

## Context

See proposal.md for the why. What exists and shapes the approach (paths from `Assets/Project/Scripts/`):

- **Flow.** `Game/FSM/GameFSM.cs` has two states, `LobbyState` and `PagesState` (`StateType` in `Game/FSM/FSMEnums.cs`). States are created with `new` and injected with `DiContainer.Inject`. `LobbyState.Enter` reloads the stored data behind a loading popup every time it is entered. `LobbyController` remembers the current tab (`MainTabType`), so coming back to the lobby reopens the same tab.
- **Tabs.** `MainTabType` (`ProjectEnums.cs`: `None, Vocabulary, Sentences, Repetition, Profile`); `MainUiView` has one `TabToggle` per tab and a `DesignStates` look per tab (`TabBar` variants Words, Sentences, Repeat, Profile). The tab bar is built by `Editor/DesignSystem/DesignViewsBuilder.Screens.cs` from the Penpot component `TabBar/Words` (4 tab frames, label width = bar width / 4).
- **Question pages.** `PagesState` runs a `Lesson` through `PagesFSM` with full-screen pages (`SelectWordView`, `SentenceSelectWordView`, generated from Penpot) and the overlay (`GameOverlayController`: Check, Continue, Return, Hint). It inserts a Demonstration page for words with no log or mark < 1, writes logs (`ProfileService.AddVocabularyLog` / `AddSentenceLog`, `needIncrement = !hint`), re-queues wrong answers and saves with `SaveProgressAsync` after every answer.
- **Sentence preparation** is private in `PagesState`: `InitSentenceQuest` (hides every `SentenceWord` with `DisplayIndex <= mark`), `InitSentence` (Replaceable and Gender modifiers), `AddAlternativeMixWords` (mark ≥ 5), `GetSectionWordKeys`. The sentence answer check is in `SentenceSelectWordState.GetResult` (compare by spelling, a list of wrong `WordResult`s). Content today: 29 Thai sentences with 2 (1), 3 (10), 4 (14), 5 (3) and 6 (1) words, so 18 sentences have ≥ 4 words.
- **Presentation by mark.** `WordHelper.GetQuestInTranslation(mark)` (direction of a Select Word question) and `GetShowPhonetics(mark < 7)` (transliteration).
- **Content loading.** `PagesContentProvider.PreloadWordsContentAsync(words, nativeLanguage, progress, ct)` downloads and loads the images and sounds of words; `GetCachedAudioClip`, `Dispose` releases everything. `PagesSoundController` plays clips.
- **Picking played content.** `Services/RepetitionService.cs` (due first, weighted by priority) and `Services/RepetitionLessonBuilder.cs` (Select Word questions with 5 mix words from the lesson, the section and the played words).
- **Saves.** `Profile/ProfileData.cs` is saved by `ProfileService.SaveProfileDataAsync` to PlayerPrefs and Unity Cloud Save under one key; `Profile/PlayerDataMerge.MergeProfile` merges a guest profile into an account. Word/sentence progress is per learn language.
- **UI.** uGUI, Controller + View (`Docs/architecture.md`), views are prefab variants of Penpot screens built by `Editor/DesignSystem/DesignViewsBuilder*.cs` (`Docs/ui-design-system.md`). Built-in render pipeline. Configs are ScriptableObjects in `Assets/Project/Resources` bound with `FromScriptableObjectResource` (`RepetitionConfig`).
- **Tests.** None: everything is in `Assembly-CSharp`, no `.asmdef`; `com.unity.test-framework` 1.6.0 is installed. Assembly definitions cannot reference `Assembly-CSharp`.

## Goals / Non-Goals

**Goals:**
- One minigame, entered from a new Games tab, whose battle never pauses for a question.
- Questions follow the lesson exercises (same check, same logs and marks), in a compact panel over the bottom half.
- A battle core that is plain C#, deterministic and covered by EditMode tests.
- Smooth on WebGL on a mid phone: bounded body counts, pooled sprites, one cheap canvas for the field.

**Non-Goals:**
- A generic minigame framework. Names stay `ArmyQuiz*`; the Games tab is a plain list a second game can join.
- Balance perfection: the numbers live in a config asset and are tuned by playing.
- Rewriting `PagesState` or the full-screen pages. They only lose the sentence preparation and the sentence check to shared classes, with no behaviour change.
- Monetization (see the last section).

## Decisions

### 1. A new GameFSM state, the question stays inside it

`StateType.ArmyQuiz` (appended) → `Game/FSM/GameFSMStates/ArmyQuizState.cs`, created and injected in `GameFSM` like the other two.

```mermaid
stateDiagram-v2
    Lobby --> ArmyQuiz: Word Army card (Games tab)
    ArmyQuiz --> Lobby: Back
    state ArmyQuiz {
        Battle --> Question: Answer button
        Question --> Question: Continue after a wrong answer (new question, same tier)
        Question --> Battle: Continue after a correct answer / close
        Battle --> Result: level cleared / school fell
        Question --> Result: closed after the level ended
        Result --> Battle: panel button
    }
```

- `ArmyQuizState.Enter` → `ArmyQuizController.Enter()` (normalize progress, start the current level, show the view). Back → `ArmyQuizController.Exit()` (flush the pending save, dispose the question content, hide the view) → `StateType.Lobby`; the lobby reopens the Games tab.
- The battle ticks from the view's `Update` all the time the screen is shown; the question panel is part of the same screen, so the battle keeps running (spec "Battle keeps running").
- *Alternative (the previous plan):* a round trip through `PagesState` for each question. Rejected now: it pauses the battle and opens a full-screen page, both against the owner's decisions.

### 2. The Games tab

- `MainTabType.Games` is appended (after `Profile`; the tab order on screen is Words, Sentences, Repeat, Games, Profile).
- New `Game/MainTabs/GamesScreen/GamesController.cs : IViewController` and `GamesView.cs`, plus `GameCardItem.cs` (icon, title, description, Demo label, `DesignStates` Available / Locked, reason text, button). The view holds a `ScrollRect` list; the controller fills it with one card for now (Word Army: `ArmyQuizQuestionBuilder.HasContent(1)` → available, else locked with `ArmyQuiz.Card.Locked`; Demo label when `ArmyQuizConfig.DemoMaxLevel > 0`). No catalog class: a second game adds its own card in the controller.
- `LobbyController.Init(onExitState, onArmyQuiz)` gets `GamesController`, adds the tab to `OnToggleSelectedAsync`; `LobbyState` returns `StateType.ArmyQuiz` from `onArmyQuiz`. `MainUiView` gets `gamesToggle`, `EnableToggleType` / `ShowTab` / `ShowSelectedTab` cases (`"Games"`).
- Penpot: the `TabBar` component gets a fifth tab `Tab / Games` (icon `icon / games`) and a fifth variant `TabBar/Games`; the builder adds `Tab("Games", "Lobby.Tab.Games")`, the state name `"Games"`, and divides the label width by 5.

### 3. The question panel: compact exercises

A question opens in `ArmyQuestionPanelView` in place of the Army area (bottom half, below the base HP bar). It reuses the design system items of the lesson pages (`Items/OptionToggle` for options, `Items/ChipToggle` / `ChipFixedToggle` for sentence chips, `PlayStopButton`), in a smaller layout drawn in Penpot.

- **Layout.** Header row: question kind text ("Pick the translation"…), sound button, close ✕. Body: Select Word = prompt (Thai word with optional transliteration, or the translation, or nothing for audio-only) + options in a 2-column grid; Build Sentence = translation line (hidden on audio-only) + the display sequence (wrapping flow) + the choice chips. Footer: Check button; after Check the footer is the feedback bar (`ArmyFeedbackBar` Correct / Wrong: the right answer as Thai + translation) with Continue. No picture (no room in half a screen; one less download). No Hint button anywhere.
- **Flow** (`ArmyQuestionController`, plain class bound in `GameInstaller`):
  1. `Open(tier)`: show the panel with a small "loading" state; `ArmyQuizQuestionBuilder.TryBuild(tier, out ArmyQuestion)`; a new `PagesContentProvider` preloads the question's words (no popup; the battle runs); then the panel shows the question and plays its sound once, as the lesson pages do (on tiers 3 and 8 the sound is the whole prompt; the sound button replays it).
  2. Select Word: tapping an option selects it (one at a time, the `ToggleGroup` of the pages) and enables Check. Build Sentence: tapping a choice chip puts it into the first empty place; tapping a placed chip returns it; Check is enabled when no empty place is left (the same moves as `SentenceSelectWordState.OnToggleValueChanged`, without the highlighted-place feature).
  3. Check: the result is computed (Select Word: option key == correct key; Build Sentence: `SentenceAnswerChecker.Check`); logs are written exactly as `PagesState` does with `needIncrement = true` (§4); `ProfileService.SaveProgressAsync`; then `onAnswer(tier, isCorrect)` tells `ArmyQuizController`, which upgrades the unit and heals or damages the base at once (§8). The option / chip states show right and wrong (`CToggle` states).
  4. Continue: correct → close the panel; wrong → `Open(tier)` again, so a new question of the same tier is shown (the builder skips the key just asked when there is another candidate). Close ✕ before Check closes without any change; after Check it acts as Continue but closes in both cases.
  5. On close the question's `PagesContentProvider` is disposed (one provider per question: no leaks, small assets, Addressables keep the bundles cached).
- **Blur.** When the panel opens, one snapshot of the screen is taken at the end of the frame (`ScreenCapture.CaptureScreenshotIntoRenderTexture`), downsampled ×4 and blurred with two passes of a small UI blur shader (`Assets/Project/UI/Shaders/UIBlur.shader`, 5-tap Gaussian, referenced by a material in `Resources` so it is in the build), and shown in a `RawImage` under the panel, cropped to the Army rect with `uvRect` (flip `uvRect` when `SystemInfo.graphicsUVStartsAtTop`). A scrim with the design's overlay color lies on top. Cost: one capture and three small blits per opening, nothing per frame. If the capture fails, only the scrim is shown. The battle field above stays live and sharp. *Alternatives:* a live blur (grab pass every frame) — costly on WebGL phones; a plain dim — kept as the fallback.
- **Level end during a question.** The result panel is shown only after the question panel closes; an answer checked after the level ended still upgrades the unit and counts for learning, but no longer changes the base HP (the battle is over).

### 4. Shared lesson code (no behaviour change for lessons)

- **`Services/SentenceQuestionPreparer.cs`** (DI, bound in `GameInstaller`): the code of `PagesState.InitSentenceQuest`, `InitSentence`, `AddAlternativeMixWords`, `GetSectionWordKeys` moves here unchanged as `Prepare(SentenceSelectWords quest)`; `PagesState.PreloadContentAsync` calls it. New in `SentenceSelectWords` (`Game/Core/Questions.cs`): `int HiddenWordsCount` and `int ExtraMixWordsCount` (both 0 = the lesson rules). When `HiddenWordsCount > 0`, `Prepare` hides the words at `ArmyTierRules.SelectHiddenIndices(displayIndices, HiddenWordsCount)` (the N lowest `DisplayIndex`, ties by position: the authored difficulty order, the same order the mark rule uses), skips `AddAlternativeMixWords`, and adds `ExtraMixWordsCount` wrong words: played words of the sentence words' sections first, then other played words, never a key of the sentence and never a word whose `LearnWord` equals a sentence word's `LearnWord`, shuffled.
- **`Game/Core/SentenceAnswerChecker.cs`** (static): the comparison of `SentenceSelectWordState.GetResult` moves here: `Check(IReadOnlyList<Word> compare, IReadOnlyList<Word> display, out List<WordResult> wrongWords) → bool`. `SentenceSelectWordState` calls it.
- **Logging** in the minigame repeats the few `ProfileService` calls of `PagesState` (word: `AddVocabularyLog(key, isCorrect, true)`; sentence: `AddVocabularyLog(key, false, true)` for each wrong word, then `AddSentenceLog(key, isCorrect, true)`), then `SaveProgressAsync`. A shared helper for four lines is not worth it.
- `RepetitionService` gets `bool HasPlayedWords()` and `bool HasPlayedSentences(int minWords)`, and an optional `int minWords = 0` on `GetSentencesRepetition` and the private `GetSentencesCandidates` (filter `_gameBus.Sentences[key].SentenceWords.Count >= minWords`). Existing callers are unchanged.

### 5. Tiers, questions and difficulty levers

The content has few long sentences, and the owner does not want new long ones. So difficulty grows with other levers, from the easiest at the top of the list to the hardest at the bottom.

Levers considered:

| Lever | Effect | MVP |
|---|---|---|
| Number of options (Select Word) | 4 → 6 options: fewer lucky guesses | yes |
| Direction (Select Word) | Thai → translation is easier than translation → Thai | yes |
| Audio-only prompt | listening: no text to read | yes (tiers 3, 8) |
| Transliteration off | must read Thai script | yes (tiers 6–8) |
| Words to place (Build Sentence) | 2 → 3 → 4 places; never more than the sentence has | yes, max 4 (18 sentences have ≥ 4 words) |
| Extra wrong words among the chips | 0 → 2 → 3 → 4 distractors | yes |
| Translation hidden | sentence by ear only | yes (tier 8) |
| Picture shown / hidden | a picture helps | no picture in the compact panel at all |
| Time bonus for fast answers | rewards fluency | future |
| Words taken from older or weaker marks | harder content | future (needs a picker change) |
| Typing a word / tone marks | new question types | future |
| Thai script → transliteration match | new question type | future |

Presets (`ArmyTierRules.Preset(tier)` in the core, numbers in the config so they can be tuned):

| Tier | Unit | Kind | Prompt | Options / places | Extra words | Transliteration | Translation | Content needed |
|---|---|---|---|---|---|---|---|---|
| 1 | Guard | Select Word | Thai word + sound | 4 translations | — | on | — | a played word |
| 2 | Archer | Select Word | translation | 6 Thai words | — | on (options) | — | a played word |
| 3 | Twin Blades | Select Word | sound only | 6 translations | — | — | — | a played word |
| 4 | Spear Thrower | Build Sentence | translation + sound | 2 places | 0 | on | shown | a played sentence ≥ 2 words |
| 5 | Net Caster | Build Sentence | translation + sound | 3 places | 2 | on | shown | ≥ 3 words |
| 6 | Blowgun Hunter | Build Sentence | translation + sound | 3 places | 3 | off | shown | ≥ 3 words |
| 7 | War Drummer | Build Sentence | translation + sound | 4 places | 3 | off | shown | ≥ 4 words |
| 8 | Rocketeer | Build Sentence | sound only | 4 places | 4 | off | hidden | ≥ 4 words |

The tier preset replaces the mark-based presentation (`GetQuestInTranslation`, `GetShowPhonetics`) in the minigame, because the player picks the difficulty by the row; the marks themselves change as usual. Row texts: the kind line `ArmyQuiz.Task.T1…T8` under the unit name.

`ArmyQuizQuestionBuilder` (`Game/ArmyQuiz/`, bound in `GameInstaller`; deps `RepetitionService`, `RepetitionLessonBuilder`, `SentenceQuestionPreparer`, `GameBus`, `ArmyQuizConfig`):

- `bool HasContent(int tier)`: tiers 1–3 → `HasPlayedWords()`; tiers 4–8 → `HasPlayedSentences(preset.WordsToPlace)`.
- `bool TryBuild(int tier, string excludeKey, out ArmyQuestion question)`: candidates from `GetVocabularyRepetition()` / `GetSentencesRepetition(null, preset.WordsToPlace)`; the first candidate whose key is not `excludeKey` (or the first one when it is the only one); `RepetitionLessonBuilder.Build([candidate])`; Select Word: keep `preset.Options − 1` of the mix keys; Build Sentence: set `HiddenWordsCount`, `ExtraMixWordsCount`, then `SentenceQuestionPreparer.Prepare`. `ArmyQuestion` = the `IQuestion` + the preset.

### 6. Battle core: plain C#, 1D lane, fixed step

Folder `Game/ArmyQuiz/Core/` with its own assembly `Chang.ArmyQuiz.Core` (namespace `Chang.ArmyQuiz`, engine references allowed, references nothing of `Assembly-CSharp`; `Assembly-CSharp` sees it automatically). Files:

| File | What |
|---|---|
| `ArmyQuizConfig.cs` | `ScriptableObject`, `ResourcePath = "ArmyQuizConfig"`; `BattleSettings`, `UnitSettings[8]`, `EnemySettings[5]`, `LevelSettings`, `ArmyMapSettings[]`, `TierPreset[8]`, `UnlockLevel`, `DemoMaxLevel`; static `Default…()` used as field initializers and by tests |
| `ArmySettings.cs` | `[Serializable]` plain classes with public fields: `BattleSettings`, `UnitSettings`, `EnemySettings`, `LevelSettings`, `ArmyMapSettings`, `TierPreset` |
| `ArmyStats.cs` | static `UnitStats Unit(UnitSettings, BattleSettings, int level)`, `EnemyStats Enemy(EnemySettings, LevelSettings, int levelNumber)`; readonly structs |
| `ArmyHorde.cs` | static `List<HordeEntry> Build(EnemySettings[], LevelSettings, int levelNumber)`: the spawn sequence of a level |
| `ArmyBattle.cs` | the simulation; `ArmyBody` |
| `ArmyMap.cs` | polyline with cumulative lengths: `PointAt(t)`, `DirectionAt(t)`, t ∈ [0, 1] |
| `ArmyProgress.cs` | `[Serializable]` saved progress + rules |
| `ArmyTierRules.cs` | presets, tier state, `SelectHiddenIndices` |

**Why 1D.** The road is a polyline, so every body is a distance along it (0 = the gate, `LaneLength` = the school). Fighting, ranges, areas and reaching the base are comparisons of floats; the map only matters for drawing. *Alternative:* 2D steering/physics — far more code and CPU, no gameplay gain for a single road.

**Bodies.** `ArmyBody`: `Id`, `Kind` (unit tier 1–8 or enemy index), `IsUnit`, `Position`, `Hp`, `MaxHp`, `Damage`, `Speed`, `Range`, `AttackInterval`, `Cooldown`, `AttackCount` (the view draws a projectile when it grows), and the effect state: `SlowTimer`, `SlowFactor`, `PoisonTimer`, `PoisonDps`; enemy traits `Armor`, `Regen`, `BaseDamage`. Settings fields with 0 mean "no effect", so each mechanic is one optional field:

- `UnitSettings`: `Id`, `NameKey`, `ThaiName`, `BaseRate`, `MaxRate`, `Damage`, `Hp`, `Speed`, `Range`, `AttackInterval`, `Pierce` (targets in a row, 1 = single), `SplashRadius`, `MaxTargets`, `SlowFactor`, `SlowSeconds`, `PoisonDps`, `PoisonSeconds`, `AuraRange`, `AuraDamageBonus`.
- `EnemySettings`: `Id`, `FromLevel`, `Weight`, `IsBoss`, `GroupSize`, `Hp`, `Damage`, `Speed`, `Range`, `AttackInterval`, `BaseDamage`, `Armor`, `RegenPerSecond`.

**Step.** `Step(float frameDeltaTime)` adds the time to an accumulator capped at `MaxStepsPerFrame × FixedStep` (8 × 1/32 s = 0.25 s; spec "Battle stays smooth on the web") and runs fixed steps of `FixedStep = 1/32 s` (exact in binary, so tests count spawns exactly). One step, `h = FixedStep`, does nothing once `Result != None`:

1. **Spawn enemies.** `enemyProgress += rate·h`; while `≥ 1`, the horde has entries left and `enemies + entry.GroupSize ≤ MaxEnemies`: add the entry's bodies at positions `0, −0.8, −1.6…`, `enemyProgress −= 1`. If the cap blocks, clamp `enemyProgress` to 1.
2. **Spawn units.** The same per unlocked tier (level ≥ 1) at position `LaneLength`, tiers in order 1→8, while `units < MaxUnits` and the tier's living count `< MaxUnitsPerKind`.
3. **Fronts.** Front enemy = max position (and the second one, for pierce); front unit = min position.
4. **Unit hits.** A unit is engaged when a front enemy exists and `unit.Position − frontEnemy.Position ≤ unit.Range`. An engaged unit lowers its cooldown by `h`; at ≤ 0 it attacks and adds its interval to the cooldown; a not engaged unit's cooldown goes to `max(0, cooldown − h)` (so it hits on contact). An attack (skipped by units with `Damage = 0`, the drummer) hits: the front enemy; with `Pierce = 2` also the second enemy if within range; with `SplashRadius > 0` instead every enemy in `[front − SplashRadius, front]`, highest positions first, at most `MaxTargets`. Each target gets `max(1, damage × aura − Armor)` pending damage, `SlowTimer = SlowSeconds` and `SlowFactor` (when set), `PoisonTimer = PoisonSeconds` and `PoisonDps = max(PoisonDps, unit's)` (when set). `aura = 1 + AuraDamageBonus` when any other living unit with `AuraRange > 0` is within its `AuraRange` of the attacker, else 1 (no stacking).
5. **Enemy hits.** The same against the front unit (enemies have no effects).
6. **Over time.** Poisoned enemies lose `PoisonDps·h` (not reduced by armor), timers go down; an enemy that is not poisoned regenerates `RegenPerSecond·h` up to its max; slow timers go down.
7. **Deaths.** Pending damage is applied after all attacks, then bodies with HP ≤ 0 are removed (simultaneous hits, order-independent).
8. **Move.** Not engaged units: `pos = max(pos − speed·h, frontEnemy?.Position ?? −∞)`; a unit at `pos ≤ 0` is removed. Not engaged enemies: `pos = min(pos + speed·(1 − slow)·h, frontUnit?.Position ?? +∞)` (`slow` = `SlowFactor` while `SlowTimer > 0`); an enemy at `pos ≥ LaneLength` is removed and `BaseHp −= BaseDamage`. Ranged units stop at their range because they are engaged; every unit blocks enemies, melee units walk past ranged ones to the front.
9. **Result.** `BaseHp ≤ 0` → `BaseHp = 0`, `Fell`; else no horde entries left and no enemy alive → `Cleared`.

**Answers.** `ApplyAnswer(bool isCorrect)`: correct → `BaseHp = min(MaxBaseHp, BaseHp + CorrectAnswerHeal)`; wrong → `BaseHp −= WrongAnswerDamage`, and at ≤ 0 `Fell` at once. No effect once `Result != None`. `SetUnitLevel(tier, level)` changes the rate at once and the stats of the *next* spawns of that tier (bodies on the road keep theirs).

Public read side: `Units`, `Enemies`, `BaseHp`, `MaxBaseHp`, `EnemiesLeft` (bodies left in the horde + alive), `Result`, `LevelNumber`, `TotalUnitsPerSecond`. Ids increase from 1 and are never reused within a battle (the view maps id → pooled image). No randomness in the core.

**Horde.** `ArmyHorde.Build`: `count = BaseCount + CountPerLevel × (n − 1)` bodies of the kinds with `FromLevel ≤ n` and `!IsBoss`, interleaved deterministically by weight (each entry adds `Weight / ΣWeight` to every kind's credit and takes the kind with the highest credit, which then loses 1); a group takes `min(GroupSize, bodies left)`. On levels with `n % BossEvery == 0` the boss is appended last.

### 7. Stats formulas and default numbers

Unit of level ℓ (ℓ = 0: locked, rate 0), `stars = ℓ / StarEvery` (integer division), `progress = ℓ % StarEvery`:

- `rate = min(BaseRate × (1 + RateGrowth × (ℓ − 1)), MaxRate)` — only the level changes the rate
- `damage = Damage × (1 + StarDamageGrowth × stars)`, `hp = Hp × (1 + StarHpGrowth × stars)` — only stars change damage and HP

Stars grow **linearly**, not exponentially: in the balance script an exponential star step made "answer only the last row" win by a mile (one unit with 8 stars), a linear step keeps spreading answers worthwhile while the hardest row stays the strongest per answer.

Enemy of level number n ≥ 1: `hp = Hp × (1 + HpGrowth)^(n − 1)`, `damage = Damage × (1 + DamageGrowth)^(n − 1)`; `rate = min(BaseRate + RatePerLevel × (n − 1), MaxRate)` enemies (entries) per second.

Defaults (starting point for tuning, all in the config asset):

Battle: `LaneLength 100`, `BaseHp 20`, `WrongAnswerDamage 2`, `CorrectAnswerHeal 1`, `MaxUnits 60`, `MaxUnitsPerKind 15`, `MaxEnemies 60`, `MaxProjectiles 40`, `FixedStep 1/32`, `MaxStepsPerFrame 8`, `StarEvery 10`, `StarDamageGrowth 0.5`, `StarHpGrowth 0.5`, `RateGrowth 0.10`, `UnlockLevel 3`, `DemoMaxLevel 0` (off).

| Tier | Unit | Thai | Kind | Base rate | Max rate | Damage | HP | Speed | Interval s | Range | Special |
|---|---|---|---|---|---|---|---|---|---|---|---|
| 1 | Guard | ทหารดาบโล่ | melee | 0.4 | 2.0 | 5 | 40 | 8 | 1.0 | 2 | sword and shield: the tank |
| 2 | Archer | นักธนู | ranged | 0.4 | 2.0 | 7 | 16 | 8 | 1.0 | 18 | — |
| 3 | Twin Blades | ดาบสองมือ | melee | 0.4 | 2.0 | 6 | 40 | 10 | 0.5 | 2 | berserker: fast hits |
| 4 | Spear Thrower | ทหารพุ่งหอก | ranged | 0.4 | 1.5 | 18 | 24 | 8 | 1.2 | 14 | `Pierce 2` |
| 5 | Net Caster | คนทอดแห | ranged | 0.4 | 1.5 | 10 | 26 | 8 | 1.5 | 12 | `SplashRadius 3`, `MaxTargets 4`, `SlowFactor 0.5`, `SlowSeconds 2` |
| 6 | Blowgun Hunter | นักเป่าลูกดอก | ranged | 0.4 | 1.5 | 5 | 24 | 8 | 1.2 | 16 | `PoisonDps 12`, `PoisonSeconds 4` |
| 7 | War Drummer | มือกลองศึก | ranged support | 0.4 | 1.0 | 0 | 80 | 8 | 1.0 | 15 | `AuraRange 15`, `AuraDamageBonus 0.4` |
| 8 | Rocketeer | ช่างบั้งไฟ | ranged | 0.4 | 1.0 | 32 | 26 | 8 | 2.5 | 22 | bamboo rocket (bang fai): `SplashRadius 4`, `MaxTargets 4` |

| Enemy | Thai | From level | Weight | HP | Damage | Speed | Interval s | Range | Base damage | Trait |
|---|---|---|---|---|---|---|---|---|---|---|
| Will-o'-wisp | ผีโขมด | 1 | 1.0 | 12 | 2 | 6 | 1.0 | 2 | 1 | `GroupSize 3` |
| Krasue | กระสือ | 3 | 0.6 | 20 | 3 | 11 | 1.0 | 2 | 1 | fast |
| Phi Pop | ผีปอบ | 5 | 0.4 | 45 | 4 | 5 | 1.0 | 2 | 1 | `RegenPerSecond 4` |
| Pret | เปรต | 8 | 0.25 | 120 | 6 | 3.5 | 1.0 | 2 | 3 | slow, tough, hits the school hard |
| Yak | ยักษ์ | boss | — | 400 | 20 | 3 | 1.2 | 2 | 5 | `IsBoss`, `Armor 4` |

Level: `BaseCount 24`, `CountPerLevel 4`, `BaseRate 0.8`, `RatePerLevel 0.06`, `MaxRate 3`, `HpGrowth 0.11`, `DamageGrowth 0.07`, `BossEvery 5`.

Counters by design: wisp groups → net and rocket areas; Krasue → net slow; Phi Pop's regen → blowgun poison; Pret → spear and high hits; Yak's armor → big hits and poison.

**Balance check** (a JS port of these rules, outside the repo; a simulated player answers one question after another, 5–16 s per question by tier including the feedback, every 5th answer wrong):

- Level 1 is cleared by the Guard alone in ~34 s with no answer (onboarding).
- Answering the easiest free row first ("spread"), 80 % right: levels 1–10 take 20–30 s and 2–4 correct answers each; level 20 36 s / 4; level 30 57 s / 6; level 40 120 s / 10; level 40 after ~30 min and 168 correct answers. At 60 % right about the same, with a few retries from level 35.
- Only the hardest free row ("climb"): level 40 after ~23 min and 100 correct answers — the hardest questions give the most per answer, as intended.
- Only word rows 1–3 (no sentences played): level 40 after ~51 min and 438 correct answers — slower, but never stuck.
- A player who guesses everything wrong loses the school after 10 wrong answers (−2 each from 20), so guessing does not pay.

### 8. Progress, unlocks, stars, demo limit

- `ArmyTierRules.GetState(tier, progress, unlockLevel, hasContent)` → `Available`, `NeedsPreviousLevel`, `NeedsContent` (checked in this order; tier 1 only needs content).
- `ArmyProgress`: `CurrentLevel = 1`, `BestLevel = 0` (highest cleared), `UnitLevels = {1, 0, 0, 0, 0, 0, 0, 0}`; `Upgrade(tier)` (+1), `Stars(tier, starEvery)`, `StarProgress(tier, starEvery)`, `CompleteLevel(demoMaxLevel)` (`BestLevel = max(BestLevel, CurrentLevel)`; `CurrentLevel++` unless `demoMaxLevel > 0 && CurrentLevel >= demoMaxLevel`; returns whether the demo end was reached), `Normalize(unitCount, demoMaxLevel)` (array length = unit count, Guard ≥ 1, `CurrentLevel ≥ 1` and ≤ the demo limit when on; called after load), static `PickForMerge(account, guest)` (higher `BestLevel` wins, account on a tie or when guest is null).

### 9. Saves: a field in `ProfileData`

`ProfileData` gets `[JsonProperty] public ArmyProgress ArmyQuiz { get; set; } = new();`; `PlayerDataMerge.MergeProfile` sets `account.ArmyQuiz = ArmyProgress.PickForMerge(account.ArmyQuiz, guest.ArmyQuiz)`. One progress per player for all learn languages (owner's decision).

With the battle running, a player can answer every few seconds, so the controller does not save the profile after every upgrade: it marks the progress dirty and saves with `ProfileService.SaveProfileDataAsync` at most once per `SaveIntervalSeconds` (10 s), and always after a cleared level, on Back and on `OnApplicationPause(true)` / `OnApplicationFocus(false)` from the view. The learning logs are still saved after every answer by `SaveProgressAsync`, as in a lesson. Losing up to 10 s of unit levels on a crash is accepted.

*Alternative:* its own Cloud Save key — needs new methods in `IDataProvider`, both providers, `LoadAllAsync`/`SaveAllAsync` and the merge; the profile already carries the mascot the same way. No migration: no production users (missing field → defaults).

### 10. Screen: controllers, views, drawing

Assembly-CSharp, `Game/ArmyQuiz/`:

- `ArmyQuizController : IViewController` — deps `ArmyQuizView`, `ArmyQuizConfig`, `ProfileService`, `ArmyQuizQuestionBuilder`, `ArmyQuestionController`. `Enter()`, `Exit()`, `OnAnswer(int tier, bool isCorrect)`. Owns the `ArmyBattle`, builds `ArmyMap`s from the config. Per tick: `battle.Step(dt)`, `view.Render(battle, map)`, refresh the header (level, enemies left, base HP, total units/s) and a row only when its values or state changed; on `Result` (and no open question) shows the result panel once. Panel button: `Cleared` → `CompleteLevel`, save, new battle (or the demo-end panel); `Fell` / demo end → new battle of the same level.
- `ArmyQuizView : MonoBehaviour` — header texts, base HP bar, Back button, the Army list with eight `ArmyUnitRowView`, `ArmyQuestionPanelView`, result panel, `ArmyBattleFieldView`; `Init(...)` takes the callbacks (`onTick(float)`, `onAnswer(int)`, `onBack`, `onPanelButton`, `onPause`); `Update` calls `onTick(Time.unscaledDeltaTime)`.
- `ArmyUnitRowView : MonoBehaviour` — icon, level badge, name, Thai name, question kind line, star count (`★ N`), progress bar (`progress / StarEvery`), `units/s`, damage, Answer button, reason text; `DesignStates` Available / Locked; a short pulse on level up.
- `ArmyQuestionPanelView : MonoBehaviour` — the panel of §3 (`DesignStates` Word / Sentence, feedback bar states Correct / Wrong), blur backdrop `RawImage` + scrim.
- `ArmyBlurSnapshot` — the one-shot capture and blur of §3 (render textures released on close).
- `ArmyBattleFieldView : MonoBehaviour` — on its own nested `Canvas` (only it rebuilds every frame); `ArmyLaneGraphic` draws the road; pooled `Image`s (prewarmed to `MaxUnits` + `MaxEnemies`, `raycastTarget = false`) keyed by body id, sprite by kind, tint while slowed (blue) or poisoned (green); position = `map.PointAt(pos / LaneLength)` in the field rect plus a fixed sideways offset from the id (golden-ratio hash → ±35 % of the road width). Projectiles: pooled images (prewarmed to `MaxProjectiles`), one per attack of a ranged unit (`Range > 4`) when its `AttackCount` grows, flying 0.2 s from the shooter to the target point; if the pool is empty the shot is not drawn.
- `ArmyLaneGraphic : MaskableGraphic` — one quad per segment plus a square at each joint, width from the field size.

Maps (normalized, y up, first point = the gate at the top, last = the school at the bottom center); level n uses `Maps[(n − 1) % Maps.Length]`:

- A: (0.75,1.00) (0.75,0.72) (0.25,0.72) (0.25,0.42) (0.50,0.42) (0.50,0.08)
- B: (0.20,1.00) (0.20,0.62) (0.80,0.62) (0.80,0.30) (0.50,0.30) (0.50,0.08)
- C: (0.50,1.00) (0.50,0.82) (0.15,0.82) (0.15,0.55) (0.85,0.55) (0.85,0.28) (0.50,0.28) (0.50,0.08)

`GameInstaller` binds `ArmyQuizConfig` (`FromScriptableObjectResource`), `SentenceQuestionPreparer`, `ArmyQuizQuestionBuilder`, `ArmyQuestionController`, `ArmyQuizController`, `GamesController` and the `ArmyQuizView` / `GamesView` scene references.

### 11. Look

- **Penpot (source of truth), drawn by the executor** with the Penpot MCP, or through the REST `update-file` route when the MCP does not connect (named snapshot first; rules in the project memory: `shapes: []`, identity transforms, del+add to move). Library colors and fonts only, nothing like the reference game's look:
  - `TabBar`: fifth tab `Games` with `icon / games`, variant `TabBar/Games` (and the other four variants updated to five tabs);
  - screen `Games · List` (title, list with the Word Army card), component `GameCard` (Available, Locked; Demo label layer);
  - screen `Army · Battle` (header with Back, level, enemies left; battle field placeholder frame; base HP bar; `Army` title with total units/s; eight rows; result panel), component `ArmyUnitRow` (Available, Locked), `ArmyResultPanel` (Cleared, Fell, DemoEnd);
  - screens `Army · Question — Word` and `Army · Question — Sentence` (the battle screen with the panel open over the blurred list), components `ArmyQuestionPanel` (Word, Sentence) and `ArmyFeedbackBar` (Correct, Wrong); the panel uses `OptionCard` and `WordChip` instances, adding a smaller size variant of them if the default does not fit.
  - Previews are exported (`export_shape`) to the scratchpad and listed in the task report and the PR for Roman's review; the import is not blocked on it.
- Then the normal import and a new `BuildArmyQuiz()` and `BuildGames()` in `Editor/DesignSystem/DesignViewsBuilder.ArmyQuiz.cs` (partial, like `.Login.cs`), making `Views/ArmyQuizView.prefab` and `Views/GamesView.prefab` (buttons, hidden sample rows, `ArmyBattleFieldView` on the placeholder, `LocalizedTMPText` keys).
- **Art** (SVG, warm thick-outline storybook style of `Tools/WordImages/STYLE.md`, no background vignette, transparent, original drawings), in `Assets/Project/UI/Vectors/ArmyQuiz/`, imported as small textured sprites (128 px; projectiles 64 px):
  - units: Guard (Thai soldier with a dha sword and a round shield), Archer, Twin Blades (two swords, headband), Spear Thrower, Net Caster (round cast net, hae), Blowgun Hunter, War Drummer (a big war drum), Rocketeer (bamboo bang fai rocket); dressed in simple old Thai soldier clothes (pha chong kraben, sash), no real-army insignia;
  - enemies: will-o'-wisp (a small greenish flame with eyes), Krasue (a floating head with a glowing ribbon instead of organs — no gore), Phi Pop (a hunched grinning ghost), Pret (a very tall thin ghost with a tiny mouth), Yak (a big folk-tale ogre with tusks and a club — not a copy of a temple guardian statue);
  - the school hut (Kru Chaang's school, the base), the gate (a dark bamboo grove arch; no spirit house or other religious object), projectiles (arrow, spear, net, dart, rocket), a star.
- Texts: `ArmyQuiz.*` and `Games.*` keys in the `Lobby` sheet (list in tasks.md).

### 12. Tests and the first assembly definition

`Assets/Project/Tests/EditMode/Chang.ArmyQuiz.Tests.asmdef` (Editor only, `UNITY_INCLUDE_TESTS`, references `Chang.ArmyQuiz.Core`, `UnityEngine.TestRunner`, `UnityEditor.TestRunner`, `nunit.framework.dll`). Only the core is unit-tested; the question panel, the Games tab and the views are checked by hand in the Editor and in WebGL. Recorded as ADR 0002 (first `.asmdef`: only for code that is plain C# and needs tests; the rest stays in `Assembly-CSharp`).

### 13. Docs

- New `Docs/army-minigame.md`: the loop, units and enemies, tiers and difficulty levers, formulas, config fields, maps, how to tune, demo limit, what is saved; row in `Docs/README.md`.
- `Docs/architecture.md`: `ArmyQuizState` in the GameFSM diagram and table, the Games tab, `GameInstaller` bindings, the screens in the UI table, `SentenceQuestionPreparer` / `SentenceAnswerChecker`, "the project has no `.asmdef`" → the one exception.
- `Docs/learning-logic.md`: minigame answers count like lesson answers without a hint; no demonstrations there; tier presets override the mark presentation; `HiddenWordsCount` and `ExtraMixWordsCount`.
- `Docs/save-and-auth.md`: `ProfileData.ArmyQuiz`, the merge rule, the debounced save.
- `Docs/ui-design-system.md`: the fifth tab, the new screens, components and states, the blur backdrop, the battle field drawn at runtime like the mascot.
- `Docs/glossary.md`: Word Army, Games tab, Tier, Unit, Star, the enemy names. `Docs/known-issues.md`: the Tests item (EditMode tests now exist for the minigame core). `Docs/decisions/0002-first-assembly-definition.md` + its row.

## Monetization (out of scope, the owner's direction)

Recorded so later work starts from it; nothing of it is built now:

- Games are offered in a **demo mode**. Full access (for example after passing some level) and in-game purchases are to be designed later. The only hook now is `ArmyQuizConfig.DemoMaxLevel` (0 = off) and the Demo label on the card.
- Inside a game nothing is paid with an in-game currency: **the payment is always answering questions**.
- Some things may later be sold for real money, typically special "diamonds". What they buy, prices, stores (WebGL, Android, iOS, Telegram) and the account link are open.

## Risks / Trade-offs

- [The battle runs during a question, so slow readers fall behind] → that is the owner's intent ("the longer you think, the slower the progress"); a wrong answer costs only 2 of 20 HP and a correct one heals 1; levels are retried without losing units.
- [Too little long content for tiers 7–8 (18 sentences with ≥ 4 words, must be played first)] → difficulty comes from levers other than length (§5); rows say "learn sentences of 4+ words".
- [Guessing on Select Word] → 4–6 options, −2 base HP per wrong answer and a −3 mark that makes the word due sooner.
- [A question loads its sounds while the battle runs (a short "loading" in the panel on a cold cache)] → played words are usually cached by Addressables; one small provider per question.
- [`ScreenCapture.CaptureScreenshotIntoRenderTexture` may behave differently on WebGL (flip, unsupported on old devices)] → checked in the WebGL build; the scrim alone is the fallback.
- [Moving the sentence preparation and check out of `PagesState` / `SentenceSelectWordState` could change lessons] → code moved as is, checked by playing a Learn and a Repetition sentence lesson before and after.
- [Front-only targeting looks simple] → reads as a crowd brawl at the front line; areas and pierce add variety; cheap.
- [Canvas rebuild of ~160 images per frame on WebGL (bodies + projectiles)] → nested canvas, no raycast, no layout groups inside the field, caps in the config; checked in the WebGL build with the profiler.
- [Profile save traffic] → debounced to one save per 10 s at most (§9).
- [First `.asmdef` in the project] → small and leaf-only; ADR explains when to add another.
- [Folk-tale ghosts may feel scary or sensitive] → friendly-spooky drawings, no gore, no religious objects; open question for the owner.

## Migration Plan

- No data migration (no production users). Old profiles get the default progress.
- Ships with the next normal build: Editor → local WebGL build → `dev` → `staging` → production (`Docs/build-and-deploy.md`). Localization rows must be in the sheet and downloaded before the release build.
- Rollback: Cloudflare Pages rollback; the extra profile field is ignored by an older client.

## Decisions made without the owner (please review)

1. **Tier mapping and difficulty levers** (§5): word rows 1–3 differ by options, direction and audio-only; sentence rows 4–8 by places (2–4), extra wrong words (0–4), transliteration and an audio-only last row. At most 4 places, because only 4 sentences have 5–6 words.
2. **Units** (§7): of the owner's list, the four invented ranged units are cut to three (Blowgun Hunter, War Drummer, Rocketeer) to reach 8 units in total (2 melee + 6 ranged); see Open Questions.
3. **Unit order**: Guard, Archer, Twin Blades, Spear Thrower, Net Caster, Blowgun Hunter, War Drummer, Rocketeer — melee and ranged mixed so early rows already have both.
4. **Enemies** (§7): will-o'-wisp, Krasue, Phi Pop, Pret and the Yak boss, joining at levels 1, 3, 5, 8 and every 5th level; each one counters one unit mechanic.
5. **Answer effects apply at Check**, not at Continue, so the battle reacts at once. Continue after a correct answer closes the panel; after a wrong one it shows a new question of the same tier. Closing before Check costs nothing.
6. **A wrong answer can make the school fall** (it is base damage like any other).
7. **The tier preset overrides the mark-based presentation** (direction, transliteration); the marks change as usual.
8. **No picture** in the compact question.
9. **Stars grow damage and HP linearly** (+50 % of the base per star), see §7.
10. **Per-kind cap** of 15 living units, so one row cannot fill the whole field.
11. **Unlock**: tier N when tier N−1 reaches level 3. The Guard starts at level 1.
12. **Levels** endless, three maps in turn; losing restarts the level; unit levels are never lost; no reward for clearing except the next level.
13. **An answer finished after the level ended still counts**; the result panel waits for the question panel.
14. **Profile save** at most once per 10 s plus on level end, Back and app pause.
15. **Blur** as a one-shot snapshot with a scrim fallback.
16. **Games tab** between Repeat and Profile; `DemoMaxLevel` off (0) for now.
17. Names: game "Word Army", base = Kru Chaang's school, gate = a bamboo grove arch.
18. Numbers in §7 are a first guess; tuning happens in the config asset.

## Open Questions

- Final name of the minigame (Word Army is a working title).
- The owner's list named four invented ranged units ("(f)–(i)") but also "8 units"; this plan has 8 (three invented). Should a ninth unit be added? A ready idea: Slingshot Boy (knockback: pushes the front enemy back a little), one more config entry and row.
- Which level should end the demo (`DemoMaxLevel`), and what does the player see then (a message only, or a link to the future full version)?
- After a correct answer: close the panel (planned) or ask the next question of the same row at once?
- Is the one-shot blur enough, or is a plain dim fine?
- Are the folk-tale ghosts (especially Krasue and Phi Pop) right for the app's audience, drawn friendly-spooky?
- How many stars should a row show before switching to `★ N` (planned: always `★ N`)?
- Tab order: Games before Profile (planned) or elsewhere?
