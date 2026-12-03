# Tasks

Paths are from `Assets/Project/Scripts/` unless they start with `Assets/`, `Docs/` or `Tools/`. Follow design.md for names, numbers and rules; no code comments or XML docs; namespace `Chang.ArmyQuiz` for the core, `Chang` for the rest. Unit tiers are 1–8 in the order Guard, Archer, Twin Blades, Spear Thrower, Net Caster, Blowgun Hunter, War Drummer, Rocketeer. Run EditMode tests in Unity: **Window → General → Test Runner → EditMode → Run All**, or with the Editor closed:
`/Applications/Unity/Hub/Editor/6000.3.12f1/Unity.app/Contents/MacOS/Unity -batchmode -projectPath /Users/roman/Git/Chang -runTests -testPlatform EditMode -testResults <scratchpad>/editmode.xml -logFile -` (never `-nographics`).
Battle tests use small test settings built in the test (one unit kind, one enemy kind, round numbers) unless a task says "defaults".

## 1. Core assembly and test setup

- [ ] 1.1 Create `Game/ArmyQuiz/Core/Chang.ArmyQuiz.Core.asmdef` (name `Chang.ArmyQuiz.Core`, rootNamespace `Chang.ArmyQuiz`, no references, autoReferenced true, engine references allowed); verify Unity compiles with no errors and the existing game still enters Play mode
- [ ] 1.2 Create `Assets/Project/Tests/EditMode/Chang.ArmyQuiz.Tests.asmdef` (includePlatforms `Editor`, defineConstraints `UNITY_INCLUDE_TESTS`, references `Chang.ArmyQuiz.Core`, `UnityEngine.TestRunner`, `UnityEditor.TestRunner`, overrideReferences true, precompiledReferences `nunit.framework.dll`, autoReferenced false) with one trivial passing test; verify the Test Runner lists and passes it, then delete the trivial test when the first real test lands

## 2. Settings, stats, progress, tier rules, map, horde

- [ ] 2.1 Add `Game/ArmyQuiz/Core/ArmySettings.cs` with `[Serializable]` classes `BattleSettings`, `UnitSettings`, `EnemySettings`, `LevelSettings`, `ArmyMapSettings` (`Vector2[] Points`) and `TierPreset` (`Kind` enum `SelectWord`/`BuildSentence`, `Prompt` enum `LearnWord`/`Translation`/`SoundOnly`, `Options`, `WordsToPlace`, `ExtraWords`, `ShowTransliteration`, `ShowTranslation`) holding every field of design §6–7 as public fields (0 = no effect); verify it compiles
- [ ] 2.2 Add `Game/ArmyQuiz/Core/ArmyQuizConfig.cs` (`ScriptableObject`, `[CreateAssetMenu(menuName = "Chang/Army Quiz Config")]`, `ResourcePath = "ArmyQuizConfig"`) with static `DefaultBattle()`, `DefaultUnits()`, `DefaultEnemies()`, `DefaultLevel()`, `DefaultMaps()`, `DefaultPresets()` returning the numbers of design §5 and §7 and the maps of §10, used as field initializers, plus `UnlockLevel = 3`, `DemoMaxLevel = 0`, `SaveIntervalSeconds = 10`; create `Assets/Project/Resources/ArmyQuizConfig.asset` from the menu; verify the inspector shows 8 units, 5 enemies, 8 presets, 3 maps and the default numbers
- [ ] 2.3 Add `Game/ArmyQuiz/Core/ArmyStats.cs` (`UnitStats Unit(UnitSettings, BattleSettings, int level)` with rate, damage, hp, stars, star progress; `EnemyStats Enemy(EnemySettings, LevelSettings, int levelNumber)`; formulas of design §7); write `ArmyStatsTests`: level 0 → rate 0; level 1 → base rate, base damage and HP, 0 stars; level 5 rate by formula and damage/HP still base (tolerance 1e-4); level 9 → 0 stars, progress 9; level 10 → 1 star, progress 0, damage and HP × 1.5; level 25 → 2 stars, × 2.0; rate stops at `MaxRate`; enemy HP, damage and rate for levels 1 and 4; verify all pass
- [ ] 2.4 Add `Game/ArmyQuiz/Core/ArmyProgress.cs` (`CurrentLevel`, `BestLevel`, `UnitLevels` public fields; `Upgrade`, `Stars`, `StarProgress`, `CompleteLevel(demoMaxLevel)`, `Normalize(unitCount, demoMaxLevel)`, static `PickForMerge`, design §8); write `ArmyProgressTests`: defaults (8 levels, Guard 1, others 0, current 1, best 0); `Upgrade(4)` raises only tier 4; `CompleteLevel(0)` on level 3 → current 4, best 3, best never goes down; `CompleteLevel(10)` on level 10 → returns demo end, current stays 10, best 10; `Normalize` pads a 6-element array to 8, raises Guard 0 → 1, current 0 → 1, current 12 → 10 with demo limit 10; `PickForMerge` higher best wins, tie and null guest → account, null account → guest; verify all pass
- [ ] 2.5 Add `Game/ArmyQuiz/Core/ArmyTierRules.cs` (`TierState` enum `Available`/`NeedsPreviousLevel`/`NeedsContent`, `GetState(tier, progress, unlockLevel, hasContent)`, `SelectHiddenIndices(IReadOnlyList<int> displayIndices, int count)`); write `ArmyTierRulesTests`: tier 1 with/without content; tier 3 with tier 2 at level 2 → `NeedsPreviousLevel` even without content; tier 3 with tier 2 at 3 and no content → `NeedsContent`; tier 8 with tier 7 at 3 and content → `Available`; hidden indices for `[7,5,0,4]` count 2 → `{2,3}`, ties keep the earlier position, count ≥ length → all indices; on `DefaultPresets()`: tiers 1–3 are `SelectWord` with options 4, 6, 6 and prompts `LearnWord`, `Translation`, `SoundOnly`; tiers 4–8 are `BuildSentence` with places 2, 3, 3, 4, 4, extra words 0, 2, 3, 3, 4, transliteration on, on, off, off, off and translation hidden only on tier 8; verify all pass
- [ ] 2.6 Add `Game/ArmyQuiz/Core/ArmyMap.cs` (cumulative segment lengths, `PointAt(t)`, `DirectionAt(t)`, t clamped to 0–1); write `ArmyMapTests`: `PointAt(0)` = first, `PointAt(1)` = last, midpoint of an L-shaped 2-segment path with equal segments = the corner, direction of the first segment, all three default maps start at y = 1 and end at (0.5, 0.08); verify all pass
- [ ] 2.7 Add `Game/ArmyQuiz/Core/ArmyHorde.cs` (`HordeEntry` = enemy index + group size; `Build(EnemySettings[], LevelSettings, int levelNumber)`, design §6 "Horde"); write `ArmyHordeTests` on the defaults: level 1 and 2 contain only wisps; the body total of level n is `BaseCount + CountPerLevel × (n − 1)` (plus 1 on boss levels); groups never exceed the bodies left; level 3 contains Krasue and level 8 Pret; levels 5 and 10 end with the Yak and level 4 has no Yak; the same input gives the same sequence twice; verify all pass

## 3. Battle simulation

- [ ] 3.1 Add `Game/ArmyQuiz/Core/ArmyBattle.cs` with `ArmyBody` (fields of design §6), `BattleResult` (`None`, `Cleared`, `Fell`) and a constructor `(BattleSettings, UnitSettings[], EnemySettings[], LevelSettings, int levelNumber, int[] unitLevels)`; expose `Units`, `Enemies`, `BaseHp`, `MaxBaseHp`, `EnemiesLeft`, `Result`, `LevelNumber`, `TotalUnitsPerSecond`; write a test that a new battle has no bodies, full base HP, `EnemiesLeft` = the level's body total and `TotalUnitsPerSecond` = the sum of the unlocked rates; verify it passes
- [ ] 3.2 Implement `Step(float frameDeltaTime)` with the fixed-step accumulator capped at `MaxStepsPerFrame × FixedStep` (design §6); tests: `Step(60f)` advances at most 0.25 s of simulation (spawn count matches 0.25 s), and many small `Step` calls equal one large one up to the cap; verify both pass
- [ ] 3.3 Implement spawning (design §6 steps 1–2): enemy entries with groups at `0, −0.8, −1.6…`, units per tier at `LaneLength`, `MaxUnits`, `MaxUnitsPerKind`, `MaxEnemies`; tests: 10 s at rate 1/s → exactly 10 Guards; locked tiers spawn nothing; units never exceed `MaxUnits`, and spawning resumes after one dies; one kind never exceeds `MaxUnitsPerKind` while another kind still spawns; a group of 3 adds 3 bodies at once and never breaks `MaxEnemies`; the total spawned enemy bodies equal the horde total; verify all pass
- [ ] 3.4 Implement fronts, engagement by range, cooldowns, simultaneous hits and removal of dead bodies (steps 3–5, 7) for plain hits; tests: one melee unit vs one enemy placed in range with known HP/damage/interval → the expected side dies at the expected step; two bodies that kill each other on the same step both disappear; a body out of range does not hit; a ranged unit (range 18) hits an enemy 15 away while the enemy cannot hit back; verify all pass
- [ ] 3.5 Implement movement, blocking at the front, units leaving at 0, enemies reaching the base (step 8); tests: an enemy alone reaches the base after `LaneLength / Speed` s (±1 step) and lowers `BaseHp` by its `BaseDamage` (1 for a wisp, 3 for a Pret); a unit never passes the front enemy; a ranged unit stops at its range from the front enemy while a melee unit of the same spawn time walks on to contact; a unit alone disappears at 0; verify all pass
- [ ] 3.6 Implement `Pierce`, `SplashRadius` + `MaxTargets`, and slow (`SlowFactor`, `SlowSeconds`, speed × (1 − slow)); tests: pierce 2 hits the front enemy and the second one when it is within range, and only the front one when the second is out of range; splash radius 3 hits every enemy in `[front − 3, front]` and at most `MaxTargets`, highest positions first; a slowed enemy covers half the distance per second until the slow time ends, a second net hit refreshes the timer; verify all pass
- [ ] 3.7 Implement poison (`PoisonDps`, `PoisonSeconds`, the strongest dps kept, not reduced by armor), regeneration (only while not poisoned, up to max HP) and armor (`max(1, hit − Armor)`); tests: a poisoned enemy loses `PoisonDps × PoisonSeconds` (±1 step) with no other hit; a hit of 3 on armor 4 removes 1 HP; poison on an armored enemy is not reduced; a Phi Pop regains HP while not hit and not poisoned, stops regaining while poisoned, and never goes above its max; verify all pass
- [ ] 3.8 Implement the aura (`AuraRange`, `AuraDamageBonus`; drummers do not attack, `Damage = 0`); tests: a Guard within 15 of a drummer deals × 1.4, out of range × 1.0; two drummers do not stack; a drummer alone in contact never damages an enemy; verify all pass
- [ ] 3.9 Implement results (step 9) and `ApplyAnswer(bool isCorrect)` (design §6 "Answers"); tests: `Fell` at base HP 0 (clamped); `Cleared` when the horde is empty and no enemy is alive; nothing changes after a result (also `ApplyAnswer`); correct heals by `CorrectAnswerHeal` up to `MaxBaseHp`; wrong lowers by `WrongAnswerDamage`, and at 2 HP it gives `Fell` at once; `EnemiesLeft` counts down to 0; verify all pass
- [ ] 3.10 Implement `SetUnitLevel(tier, level)` and `AttackCount`: the rate changes at once, next spawns use the new stats, bodies on the road keep theirs, level 0 → 1 starts spawning; `AttackCount` grows by one per attack; tests for each; verify they pass
- [ ] 3.11 Write a determinism test (two battles with the same inputs stepped the same way have equal body ids, positions and HP after 60 s) and balance smoke tests on the defaults: level 1 with only the Guard at level 1 and no answers ends `Cleared` within 120 simulated seconds; level 10 with every unit at level 10 ends `Cleared`; level 10 with only the Guard at level 1 ends `Fell`; verify all pass (if a smoke test fails, tune the defaults, re-run the balance script of design §7 and record the change there)

## 4. Shared lesson code

- [ ] 4.1 Add `int HiddenWordsCount` and `int ExtraMixWordsCount` to `SentenceSelectWords` (`Game/Core/Questions.cs`, 0 = lesson rules); verify it compiles
- [ ] 4.2 Add `Services/SentenceQuestionPreparer.cs` (DI, bound in `GameInstaller`) and move `InitSentenceQuest`, `InitSentence`, `AddAlternativeMixWords`, `GetSectionWordKeys` there unchanged as `Prepare(SentenceSelectWords quest)`; `PagesState.PreloadContentAsync` calls it; verify in Play mode that a Learn sentence lesson and a Repetition lesson hide words by mark, fill the mix at mark ≥ 5, apply the Gender and Replaceable words, and look and log exactly as before
- [ ] 4.3 Add the forced mode to `Prepare` (design §4): when `HiddenWordsCount > 0` hide the words at `ArmyTierRules.SelectHiddenIndices`, skip `AddAlternativeMixWords`, add `ExtraMixWordsCount` wrong words (played words of the sentence words' sections first, then other played words; never a sentence key, never the `LearnWord` of a sentence word; shuffled); verify with a temporary Editor menu item or debugger on a played 4-word sentence: `HiddenWordsCount 3, ExtraMixWordsCount 2` gives 3 empty places and 5 mix words, none of them spelled like a visible sentence word; remove the temporary code
- [ ] 4.4 Add `Game/Core/SentenceAnswerChecker.cs` (static `Check(IReadOnlyList<Word> compare, IReadOnlyList<Word> display, out List<WordResult> wrongWords)`, the comparison of `SentenceSelectWordState.GetResult` moved as is) and call it from `GetResult`; verify in Play mode that a right sentence, a wrong order and a same-spelling word give the same results and logs as before
- [ ] 4.5 Add to `RepetitionService`: `HasPlayedWords()`, `HasPlayedSentences(int minWords)`, and `int minWords = 0` on `GetSentencesRepetition` and `GetSentencesCandidates` (filter by `SentenceWords.Count`, skip keys missing in `GameBus.Sentences`); verify the Repeat tab buttons and counters behave as before
- [ ] 4.6 Update `Docs/learning-logic.md`: minigame answers are logged like lesson answers without a hint, no demonstrations in the minigame, tier presets override the mark presentation, `HiddenWordsCount` / `ExtraMixWordsCount`, the shared `SentenceQuestionPreparer` and `SentenceAnswerChecker`; verify the page reads correctly on GitHub

## 5. Saves

- [ ] 5.1 Add `[JsonProperty] public ArmyProgress ArmyQuiz { get; set; } = new();` to `Profile/ProfileData.cs`; verify in the Editor that after an upgrade `Assets/Project/EditorCheckSaveLoad.asset` shows the `ArmyQuiz` field and that a profile saved before this change loads with default progress
- [ ] 5.2 In `Profile/PlayerDataMerge.MergeProfile` set `account.ArmyQuiz = ArmyProgress.PickForMerge(account.ArmyQuiz, guest.ArmyQuiz)`; verify by a guest → existing account sign-in in the Editor that the higher best level is kept
- [ ] 5.3 Update `Docs/save-and-auth.md` (profile fields list, merge rule, one progress for all learn languages, the debounced save of design §9); verify the page reads correctly

## 6. FSM state, question builder, Games tab

- [ ] 6.1 Append `ArmyQuiz` to `StateType` (`Game/FSM/FSMEnums.cs`) and `Games` to `MainTabType` (`ProjectEnums.cs`); verify it compiles and the existing tabs still open
- [ ] 6.2 Add `Game/ArmyQuiz/ArmyQuizQuestionBuilder.cs` (`HasContent(tier)`, `TryBuild(tier, excludeKey, out ArmyQuestion)`, design §5) and bind it and `ArmyQuizConfig` (`FromScriptableObjectResource`) in `Game/Installers/GameInstaller.cs`; verify with a temporary log in Play mode that tier 1 builds a `QuestSelectWord` of a played word with 3 mix keys, tier 2 with 5, and tier 7 a `SentenceSelectWords` of ≥ 4 words with 4 empty places and 7 mix words; that `excludeKey` gives another key when there are two candidates; remove the log
- [ ] 6.3 Add `Game/FSM/GameFSMStates/ArmyQuizState.cs` (design §1) and register it in `GameFSM`; verify it compiles
- [ ] 6.4 Add `Game/MainTabs/GamesScreen/GamesController.cs`, `GamesView.cs` and `GameCardItem.cs` (design §2: one Word Army card, available from `HasContent(1)`, locked reason, Demo label when `DemoMaxLevel > 0`), bind the controller in `GameInstaller`; verify it compiles
- [ ] 6.5 Wire the tab: `MainUiView` (`gamesToggle`, `EnableToggleType`, `ShowTab`, `ShowSelectedTab` → `"Games"`), `LobbyController.Init(onExitState, onArmyQuiz)` with `GamesController` in `OnToggleSelectedAsync`, `LobbyState` returns `StateType.ArmyQuiz`; verify it compiles (the view is wired in 9.8)

## 7. Question panel

- [ ] 7.1 Add `Game/ArmyQuiz/ArmyQuestionPanelView.cs` (header kind text, sound `PlayStopButton`, close button, prompt `ChangText`, options content + `ToggleGroup`, translation text, display and mix contents, Check button, feedback bar with `DesignStates` Correct / Wrong, answer text, Continue button, loading state, blur `RawImage` and scrim; `DesignStates` Word / Sentence; `Show…`/`Hide` methods taking plain data and callbacks); verify it compiles
- [ ] 7.2 Add `Game/ArmyQuiz/ArmyQuestionController.cs` (bound in `GameInstaller`) with `Open(tier)`, `Close()`, `IsOpen`, `event Action<int, bool> OnAnswer`: builds the question (6.2), shows the loading state, preloads with a new `PagesContentProvider`, then shows it; Select Word flow of design §3 (prompt by preset, transliteration by preset via `Word.SetShowPhonetics`, options, auto-play of the sound, one selected option enables Check); verify in Play mode with a temporary button that tiers 1, 2 and 3 show the right prompt, number of options and sound while a scripted battle keeps moving behind it; remove the temporary button
- [ ] 7.3 Add the Build Sentence flow (design §3: display sequence with empty places, chips into the first empty place, a placed chip back to the mix, Check when no place is empty, translation hidden on tier 8, transliteration by preset, sentence sound with `PagesSoundController.PlaySoundsAsync` as `SentenceSelectWordState` does); verify tiers 4, 5 and 8 in Play mode: 2/3/4 places, 2/5/8 chips, tier 8 without translation
- [ ] 7.4 Implement Check, Continue and close: result (option key / `SentenceAnswerChecker`), logs as design §4, `SaveProgressAsync`, `OnAnswer(tier, isCorrect)`, option and chip right/wrong states, feedback bar with the right answer; Continue after correct → close, after wrong → `Open(tier)` with the last key excluded; close before Check → nothing changes; dispose the provider on close; verify in Play mode that a right and a wrong answer change the word mark as in a lesson (check `EditorCheckSaveLoad.asset`), that a wrong answer shows a different question when there is another candidate, and that closing before Check changes no log
- [ ] 7.5 Add `Assets/Project/UI/Shaders/UIBlur.shader` (built-in RP, 5-tap Gaussian, horizontal/vertical pass by a property), a material in `Assets/Project/Resources/`, and `Game/ArmyQuiz/ArmyBlurSnapshot.cs` (end-of-frame `ScreenCapture.CaptureScreenshotIntoRenderTexture`, ×4 downsample, two blur blits, `uvRect` cropped to the Army rect and flipped when `SystemInfo.graphicsUVStartsAtTop`, render textures released on close, scrim only when the capture throws or fails); verify in the Editor that the list behind the panel is blurred and the battle above stays sharp, and that the Profiler shows no per-frame cost while the panel stays open

## 8. Battle screen

- [ ] 8.1 Add `Game/ArmyQuiz/ArmyLaneGraphic.cs` (`MaskableGraphic`, quads per segment + square joints, design §10); verify in a test scene that the three default maps draw as closed roads without gaps at the corners
- [ ] 8.2 Add `Game/ArmyQuiz/ArmyBattleFieldView.cs` (nested `Canvas`, prewarmed pools of `Image` for bodies and projectiles, id → image map, sprite by kind, slow/poison tints, sideways spread by id, projectiles on `AttackCount` growth of ranged bodies with the pool cap, `Render(ArmyBattle, ArmyMap)`, `SetMap(ArmyMap)`); verify in a test scene with a scripted battle that bodies move along the road, ranged units shoot visible projectiles, and images are reused (no `Instantiate` after prewarm, check with the Profiler)
- [ ] 8.3 Add `Game/ArmyQuiz/ArmyUnitRowView.cs` and `Game/ArmyQuiz/ArmyQuizView.cs` (fields and `Init` callbacks of design §10, `Update` → `onTick(Time.unscaledDeltaTime)`, `OnApplicationPause` / `OnApplicationFocus` → `onPause`, result panel show/hide with Cleared / Fell / DemoEnd states, row pulse on level up); verify it compiles
- [ ] 8.4 Add `Game/ArmyQuiz/ArmyQuizController.cs` (design §10: battle ownership, `Enter`/`Exit`, `OnAnswer` → `progress.Upgrade`, `battle.SetUnitLevel`, `battle.ApplyAnswer` (only while `Result == None`), row states from `ArmyTierRules` + `HasContent`, header refresh, the result panel only when no question is open, `CompleteLevel(DemoMaxLevel)` and the demo-end panel, the debounced profile save of design §9 flushed on level end, Back and pause, `ArmyProgress.Normalize(8, DemoMaxLevel)` on enter) and bind it in `GameInstaller`; verify it compiles

## 9. Art, Penpot and views

- [ ] 9.1 Draw the 8 unit SVGs (design §11) in the `Tools/WordImages/STYLE.md` look without the background into `Assets/Project/UI/Vectors/ArmyQuiz/Units/`, import as 128 px textured sprites (Unity batch import without `-nographics`); verify each reads clearly at 32 px in a phone-size Game view and the melee and ranged units are told apart by silhouette
- [ ] 9.2 Draw the 5 enemy SVGs, the school hut, the bamboo-grove gate, 5 projectiles (64 px), a star and `icon / games` the same way into `Assets/Project/UI/Vectors/ArmyQuiz/` (enemies friendly-spooky, no gore, no religious objects); verify each reads at 32 px (projectiles at 16 px)
- [ ] 9.3 In Penpot (MCP; if it does not connect, the REST `update-file` route with a named snapshot first): add the fifth tab `Tab / Games` with `icon / games` to `TabBar` and the variant `TabBar/Games`, all five variants with five tabs; verify by `export_shape` previews of the five variants saved to the scratchpad
- [ ] 9.4 In Penpot: screen `Games · List` (title, the Word Army card) and component `GameCard` (Available, Locked; icon, title, description, Demo label, reason); library colors and fonts only; verify by an exported preview
- [ ] 9.5 In Penpot: screen `Army · Battle` (design §11) with components `ArmyUnitRow` (Available, Locked: icon with level badge, name, Thai name, kind line, `★ N`, progress bar, units/s, damage, Answer button, reason) and `ArmyResultPanel` (Cleared, Fell, DemoEnd), all fitting 540×1080 design units with the field in the top half; nothing like the reference game's look; verify by exported previews
- [ ] 9.6 In Penpot: screens `Army · Question — Word` and `Army · Question — Sentence` with components `ArmyQuestionPanel` (Word, Sentence) and `ArmyFeedbackBar` (Correct, Wrong), using `OptionCard` and `WordChip` instances (a smaller size variant if needed), the panel in the bottom half over a blurred-looking list; verify by exported previews that 6 options and 8 chips with 4 places fit without scrolling; list all preview paths in the task report for the PR
- [ ] 9.7 Run **Chang → Design System → Download and Import from Penpot**; in `DesignViewsBuilder.Screens.cs` add the fifth tab (`Tab("Games", "Lobby.Tab.Games")`, state `"Games"`, label width / 5, `gamesToggle`) and hide `Chang DS / TabBar / Games` like the other tab screens; add `Editor/DesignSystem/DesignViewsBuilder.ArmyQuiz.cs` with `BuildGames()` (`Views/GamesView.prefab`) and `BuildArmyQuiz()` (`Views/ArmyQuizView.prefab`: rows, panel, result panel, buttons, hidden sample content, `ArmyBattleFieldView` on the placeholder, `LocalizedTMPText` keys) and call both from `BuildAll`; run **Build Views**; verify the prefabs exist, the lobby shows five tabs, and a second Build Views run changes nothing
- [ ] 9.8 Put `GamesView` into the `MainUI` tabs and `ArmyQuizView` into `Game.unity`, add `[SerializeField]` references to `GameInstaller` and bind them; verify Play mode: Games tab → card → battle runs; Answer → panel over the blurred list while the battle runs; Back returns to the Games tab
- [ ] 9.9 Update `Docs/ui-design-system.md` (five tabs, the new screens, components and states table rows, the blur backdrop, the battle field drawn at runtime like the mascot); verify the page reads correctly

## 10. Localization

- [ ] 10.1 Give Roman these rows for the `Lobby` sheet (Key, English, Russian; other columns empty) and do not edit `Assets/Resources/Localization/*.csv`; reuse the existing `Lesson.Check` and `Lesson.Continue` for the panel buttons; verify that before the download every text shows its English fallback, and after Roman's Download Sheets the Russian UI shows the Russian texts:
  - `Lobby.Tab.Games` — Games — Игры
  - `Games.Title` — Games — Игры
  - `Games.Demo` — Demo — Демо
  - `ArmyQuiz.Title` — Word Army — Армия слов
  - `ArmyQuiz.Card.Subtitle` — Answer questions, grow your army — Отвечай на вопросы, расти армию
  - `ArmyQuiz.Card.Locked` — Play a lesson first — Сначала пройди урок
  - `ArmyQuiz.Level` — Level {0} — Уровень {0}
  - `ArmyQuiz.EnemiesLeft` — {0} left — Осталось {0}
  - `ArmyQuiz.Army` — Army — Армия
  - `ArmyQuiz.UnitsPerSecond` — {0} units/s — {0} в сек.
  - `ArmyQuiz.Damage` — Dmg {0} — Урон {0}
  - `ArmyQuiz.UnitLevel` — Lv. {0} — Ур. {0}
  - `ArmyQuiz.Button.Answer` — Answer — Ответить
  - `ArmyQuiz.Task.T1` — Translate the word — Переведи слово
  - `ArmyQuiz.Task.T2` — Find the Thai word — Найди тайское слово
  - `ArmyQuiz.Task.T3` — Listen and choose — Послушай и выбери
  - `ArmyQuiz.Task.T4` — Place 2 words — Вставь 2 слова
  - `ArmyQuiz.Task.T5` — Place 3 words — Вставь 3 слова
  - `ArmyQuiz.Task.T6` — 3 words, Thai script only — 3 слова, только тайское письмо
  - `ArmyQuiz.Task.T7` — 4 words, Thai script only — 4 слова, только тайское письмо
  - `ArmyQuiz.Task.T8` — Listen and place 4 words — Послушай и вставь 4 слова
  - `ArmyQuiz.Locked.PreviousLevel` — Reach level {0} with the {1} — Подними «{1}» до уровня {0}
  - `ArmyQuiz.Locked.Content` — Learn sentences of {0}+ words — Изучи предложения от {0} слов
  - `ArmyQuiz.Question.Loading` — Loading… — Загрузка…
  - `ArmyQuiz.Question.Correct` — Right! — Верно!
  - `ArmyQuiz.Question.Wrong` — Not quite — Не совсем
  - `ArmyQuiz.Cleared.Title` — Level {0} cleared! — Уровень {0} пройден!
  - `ArmyQuiz.Cleared.Button` — Next level — Следующий уровень
  - `ArmyQuiz.Fell.Title` — The school fell — Школа пала
  - `ArmyQuiz.Fell.Button` — Try again — Ещё раз
  - `ArmyQuiz.DemoEnd.Title` — Demo complete! — Демо пройдено!
  - `ArmyQuiz.DemoEnd.Text` — More levels are coming soon — Скоро будут новые уровни
  - `ArmyQuiz.DemoEnd.Button` — Play again — Сыграть ещё
  - `ArmyQuiz.Unit.Guard` — Guard — Страж
  - `ArmyQuiz.Unit.Archer` — Archer — Лучник
  - `ArmyQuiz.Unit.TwinBlades` — Twin Blades — Два меча
  - `ArmyQuiz.Unit.SpearThrower` — Spear Thrower — Метатель копья
  - `ArmyQuiz.Unit.NetCaster` — Net Caster — Ловец с сетью
  - `ArmyQuiz.Unit.BlowgunHunter` — Blowgun Hunter — Охотник с трубкой
  - `ArmyQuiz.Unit.WarDrummer` — War Drummer — Барабанщик
  - `ArmyQuiz.Unit.Rocketeer` — Rocketeer — Ракетчик

## 11. Docs

- [ ] 11.1 Write `Docs/army-minigame.md` (the loop, the Games tab, units and enemies with their mechanics, tiers and difficulty levers, unlocks, level / stars, base HP on answers, formulas and config fields, maps, demo limit and the monetization direction, how to tune in `ArmyQuizConfig.asset`, what is saved, how to run the EditMode tests) and add its row to `Docs/README.md`; verify the Mermaid diagram renders on GitHub
- [ ] 11.2 Update `Docs/architecture.md` (GameFSM diagram and state list with `ArmyQuizState`, the Games tab, `GameInstaller` bindings, UI table rows, the shared sentence classes, the `.asmdef` exception), `Docs/glossary.md` (Word Army, Games tab, Tier, Unit, Star, Will-o'-wisp, Krasue, Phi Pop, Pret, Yak), `Docs/known-issues.md` (Tests item: EditMode tests exist for the minigame core); verify the pages read correctly
- [ ] 11.3 Add `Docs/decisions/0002-first-assembly-definition.md` from the template and its row in `Docs/decisions/README.md`; verify the table links work

## 12. Integration checks

- [ ] 12.1 Editor playthrough against every scenario of `specs/army-minigame/spec.md` (fresh guest: card disabled → play one lesson → card enabled; five tabs; first entry; level 1 with no answer; Guard answer right/wrong; wrong → new question and base damage; close before Check; Archer locked reason; unlock the Archer; battle keeps running during a question; level ends during a question; star at level 10; clear a level and see the next map; lose and retry; demo limit set to 2 → demo-end panel; Back to the Games tab; switch the learn language; restart the Editor and check saved levels); verify every scenario and note any failure as a fix task
- [ ] 12.2 Play levels 1–10 with the default config and tune `ArmyQuizConfig.asset` so level 1 is cleared with no answers and each later level needs about 2–5 correct answers; re-run the balance script (design §7) with the final numbers, copy them into design §7 and `Docs/army-minigame.md`; verify the EditMode tests still pass
- [ ] 12.3 Local WebGL build (**Chang/Build/WebGL Development**): on a 375×667 and a desktop viewport the battle screen and the open question panel fit; a full battle at the caps with projectiles keeps ~60 fps on desktop and no long frames in the Profiler; opening a question costs one short frame (the blur snapshot) and the blur shows (or the scrim fallback); hiding the tab for a minute does not fast-forward the battle; verify and record the numbers in the PR
- [ ] 12.4 Deploy to `dev.kruchaang.win` and then `staging.kruchaang.win` (Roman runs the wrangler commands) and check on a real phone: Games tab, entry card, a word and a sentence question while the battle runs, an upgrade saved across a reload, a level cleared; verify before promoting to production

## Workflow follow-up

- Reference the GitHub issue (proposal.md "Issue:") in the PR and `Docs/army-minigame.md`.
- Open a PR from `army-quiz-minigame`; merging into `main` is Roman's step.
- Archive the change (`/opsx:archive`) after the PR is merged, creating `openspec/specs/army-minigame/spec.md`.
