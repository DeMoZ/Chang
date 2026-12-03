# Tasks

Paths are from `Assets/Project/Scripts/` unless they start with `Assets/`, `Docs/` or `Tools/`. Follow design.md for names and rules; no code comments or XML docs; namespace `Chang.ArmyQuiz` for the core, `Chang` for the rest. Run EditMode tests in Unity: **Window → General → Test Runner → EditMode → Run All**, or with the Editor closed:
`/Applications/Unity/Hub/Editor/6000.3.12f1/Unity.app/Contents/MacOS/Unity -batchmode -projectPath /Users/roman/Git/Chang -runTests -testPlatform EditMode -testResults <scratchpad>/editmode.xml -logFile -` (never `-nographics`).

## 1. Core assembly and test setup

- [ ] 1.1 Create `Game/ArmyQuiz/Core/Chang.ArmyQuiz.Core.asmdef` (name `Chang.ArmyQuiz.Core`, rootNamespace `Chang.ArmyQuiz`, no references, autoReferenced true, engine references allowed); verify Unity compiles with no errors and the existing game still enters Play mode
- [ ] 1.2 Create `Assets/Project/Tests/EditMode/Chang.ArmyQuiz.Tests.asmdef` (includePlatforms `Editor`, defineConstraints `UNITY_INCLUDE_TESTS`, references `Chang.ArmyQuiz.Core`, `UnityEngine.TestRunner`, `UnityEditor.TestRunner`, overrideReferences true, precompiledReferences `nunit.framework.dll`, autoReferenced false) with one trivial passing test; verify the Test Runner lists and passes it, then delete the trivial test when the first real test lands

## 2. Settings, stats, progress, tier rules

- [ ] 2.1 Add `Game/ArmyQuiz/Core/ArmySettings.cs` with `[Serializable]` classes `BattleSettings`, `UnitSettings` (incl. `Id`, `NameKey`, `ThaiName`), `EnemySettings`, `ArmyMapSettings` (`Vector2[] Points`) holding the fields of design §5–6 as public fields; verify it compiles
- [ ] 2.2 Add `Game/ArmyQuiz/Core/ArmyQuizConfig.cs` (`ScriptableObject`, `[CreateAssetMenu(menuName = "Chang/Army Quiz Config")]`, `ResourcePath = "ArmyQuizConfig"`) with static `DefaultBattle()`, `DefaultUnits()`, `DefaultEnemy()`, `DefaultMaps()` returning the design §6 numbers and §9 maps, used as field initializers, plus `UnlockLevel = 3`; create `Assets/Project/Resources/ArmyQuizConfig.asset` from the menu; verify the inspector shows 6 units, 3 maps and the default numbers
- [ ] 2.3 Add `Game/ArmyQuiz/Core/ArmyStats.cs` (`UnitStats Unit(UnitSettings, int level)`, `EnemyStats Enemy(EnemySettings, int levelNumber)`, formulas of design §6); write `ArmyStatsTests`: level 0 → rate 0; level 1 → base values; level 5 values by formula (tolerance 1e-4); rate stops at `MaxRate`; enemy count/HP/damage/rate for levels 1 and 4; on `DefaultUnits()` damage × rate strictly grows with tier for every level 1–100; verify all pass
- [ ] 2.4 Add `Game/ArmyQuiz/Core/ArmyProgress.cs` (`CurrentLevel`, `BestLevel`, `UnitLevels` public fields; `Upgrade`, `CompleteLevel`, `Normalize`, static `PickForMerge`, design §7); write `ArmyProgressTests`: defaults; `Upgrade(4)` raises only tier 4; `CompleteLevel` on level 3 → current 4, best 3, and best never goes down; `Normalize` pads a 2-element array to 6, raises chick 0 → 1, current 0 → 1; `PickForMerge` higher best wins, tie and null guest → account, null account → guest; verify all pass
- [ ] 2.5 Add `Game/ArmyQuiz/Core/ArmyTierRules.cs` (`QuestionWords(tier)`, `TierState` enum `Available`/`NeedsPreviousLevel`/`NeedsContent`, `GetState(tier, progress, unlockLevel, hasContent)`, `SelectHiddenIndices(IReadOnlyList<int> displayIndices, int count)`); write `ArmyTierRulesTests`: words 0,2,3,4,5,6 for tiers 1–6; tier 1 with/without content; tier 3 with tier 2 at level 2 → `NeedsPreviousLevel` even without content; tier 3 with tier 2 at 3 and no content → `NeedsContent`; hidden indices for `[7,5,0,4]` count 2 → `{2,3}`, ties keep the earlier position, count ≥ length → all indices; verify all pass
- [ ] 2.6 Add `Game/ArmyQuiz/Core/ArmyMap.cs` (cumulative segment lengths, `PointAt(t)`, `DirectionAt(t)`, t clamped to 0–1); write `ArmyMapTests`: `PointAt(0)` = first, `PointAt(1)` = last, midpoint of an L-shaped 2-segment path with equal segments = the corner, direction of the first segment, all three default maps start at y = 1 and end at (0.5, 0.08); verify all pass

## 3. Battle simulation

- [ ] 3.1 Add `Game/ArmyQuiz/Core/ArmyBattle.cs` with `ArmyBody`, `BattleResult` (`None`, `Cleared`, `Fell`) and a constructor `(BattleSettings, UnitSettings[], EnemySettings, int levelNumber, int[] unitLevels)`; expose `Units`, `Enemies`, `BaseHp`, `MaxBaseHp`, `EnemiesLeft`, `Result`, `LevelNumber`; write a test that a new battle has no bodies, full base HP and `EnemiesLeft` = enemy count of the level; verify it passes
- [ ] 3.2 Implement `Step(float frameDeltaTime)` with the fixed-step accumulator capped at `MaxStepsPerFrame × FixedStep` (design §5); test: `Step(60f)` advances at most 0.25 s of simulation (spawn count matches 0.25 s), and many small `Step` calls equal one large one up to the cap; verify both pass
- [ ] 3.3 Implement spawning of enemies and units with caps (design §5 steps 1–2); tests with test settings (rate 1/s, `FixedStep` 1/32, enemies far away or none): 10 s → exactly 10 chicks; locked tiers spawn nothing; units never exceed `MaxUnits` and spawning resumes after one dies; total spawned enemies equals the level count; verify all pass
- [ ] 3.4 Implement fronts, engagement, simultaneous hits and removal of dead bodies (steps 3–4); tests: one unit vs one enemy placed in range with known HP/damage/interval → the expected side dies at the expected step; two bodies that kill each other on the same step both disappear; a body out of range does not hit; verify all pass
- [ ] 3.5 Implement movement, blocking at the front, units leaving at 0, enemies reaching the base (step 5); tests: an enemy alone reaches the base after `LaneLength / Speed` s (±1 step) and lowers `BaseHp` by `BaseDamage`; a unit never passes the front enemy; a unit alone disappears at 0; verify all pass
- [ ] 3.6 Implement results (step 6): `Fell` at base HP 0 (clamped), `Cleared` when nothing is left to spawn or alive, no changes after a result; tests for both and for `EnemiesLeft` counting down to 0; verify all pass
- [ ] 3.7 Implement `SetUnitLevel(tier, level)`: next spawns use the new stats, bodies on the road keep theirs, level 0 → 1 starts spawning; test both; verify they pass
- [ ] 3.8 Write a determinism test: two battles with the same inputs stepped the same way have equal body ids, positions and HP after 60 s; and a balance smoke test: level 1 with default settings and only the chick at level 1 ends `Cleared` within 5 simulated minutes; verify both pass (if the smoke test fails, tune `DefaultEnemy()` and record the change in design §6)

## 4. Shared lesson code hooks

- [ ] 4.1 Append `ArmyQuiz` to `StateType` (`Game/FSM/FSMEnums.cs`) and to `GameType` (`ProjectEnums.cs`); add `int ArmyQuizTier` and `bool ArmyQuizUpgrade` to `Game/GameBus.cs`; verify it compiles
- [ ] 4.2 Add `HiddenWordsCount` to `SentenceSelectWords` (`Game/Core/Questions.cs`); in `PagesState.InitSentenceQuest` hide the words from `ArmyTierRules.SelectHiddenIndices` when it is > 0, else keep the mark rule (design §3); verify in Play mode that a normal sentence lesson still hides words by mark
- [ ] 4.3 Add the minigame mode to `PagesState` (design §2: result into `GameBus`, no re-queue, return to `StateType.ArmyQuiz` from `OnContinueAsync` and `ExitToLobby`, hint only for Select Word); verify in Play mode that a normal Learn and a Repetition lesson still re-queue wrong answers, show MatchWords and the Result page
- [ ] 4.4 Add `int minWords = 0` to `RepetitionService.CanRepeatSentences`, `GetSentencesRepetition` and `GetSentencesCandidates` (filter by `SentenceWords.Count`, skip keys missing in `GameBus.Sentences`); verify the Repeat tab buttons and counters behave as before
- [ ] 4.5 Update `Docs/learning-logic.md`: minigame answers are logged like lesson answers, `HiddenWordsCount` overrides the mark rule, no re-queue and no MatchWords/Result in the minigame, hint only on Select Word; verify the page reads correctly on GitHub

## 5. Saves

- [ ] 5.1 Add `[JsonProperty] public ArmyProgress ArmyQuiz { get; set; } = new();` to `Profile/ProfileData.cs`; verify in the Editor that after an upgrade `Assets/Project/EditorCheckSaveLoad.asset` shows the `ArmyQuiz` field and that a profile saved before this change loads with default progress
- [ ] 5.2 In `Profile/PlayerDataMerge.MergeProfile` set `account.ArmyQuiz = ArmyProgress.PickForMerge(account.ArmyQuiz, guest.ArmyQuiz)`; verify by a guest → existing account sign-in in the Editor that the higher best level is kept
- [ ] 5.3 Update `Docs/save-and-auth.md` (profile fields list, merge rules); verify the page reads correctly

## 6. Question builder and the FSM state

- [ ] 6.1 Add `Game/ArmyQuiz/ArmyQuizQuestionBuilder.cs` (`HasContent(tier)`, `TryBuild(tier, out Lesson)`, design §4) and bind it in `Game/Installers/GameInstaller.cs`; verify in Play mode (temporary log or debugger) that tier 1 builds a `QuestSelectWord` of a played word and tier 3 a `SentenceSelectWords` with `HiddenWordsCount = 3` and ≥ 3 words
- [ ] 6.2 Add `Game/FSM/GameFSMStates/ArmyQuizState.cs` (design §1) and register it in `GameFSM`; verify it compiles
- [ ] 6.3 Entry: `LobbyController.Init(onExitState, onArmyQuiz)`, `LobbyState` returns `StateType.ArmyQuiz`, `RepetitionController.Init` takes `onArmyQuizClick` and `SetAsync` sets the card from `ArmyQuizQuestionBuilder.HasContent(1)`, `RepetitionView` gets the card button/subtitle fields and `SetArmyQuizCard(bool)`; verify it compiles (the card is wired in 7.7)

## 7. Screen

- [ ] 7.1 Add `Game/ArmyQuiz/ArmyLaneGraphic.cs` (`MaskableGraphic`, quads per segment + square joints, design §9); verify in a test scene that the three default maps draw as closed roads without gaps at the corners
- [ ] 7.2 Add `Game/ArmyQuiz/ArmyBattleFieldView.cs` (nested `Canvas`, prewarmed pools of `Image` per tier and for enemies, id → image map, sideways spread by id, `Render(ArmyBattle, ArmyMap)`, `SetMap(ArmyMap)`); verify in a test scene with a scripted battle that bodies move along the road and images are reused (no `Instantiate` after prewarm, check with the Profiler)
- [ ] 7.3 Add `Game/ArmyQuiz/ArmyUnitRowView.cs` and `Game/ArmyQuiz/ArmyQuizView.cs` (fields and `Init` callbacks of design §9, `Update` → `onTick(Time.unscaledDeltaTime)`, result panel show/hide); verify it compiles
- [ ] 7.4 Add `Game/ArmyQuiz/ArmyQuizController.cs` (design §9: battle ownership, `Enter`/`Exit`/`ApplyAnswer`/`DropBattle`, row states from `ArmyTierRules` + `HasContent`, header refresh, panel handling, `SaveProfileDataAsync` after upgrade and cleared level, `ArmyProgress.Normalize()` on enter) and bind it in `GameInstaller`; verify it compiles
- [ ] 7.5 Draw the art as SVG in the `Tools/WordImages/STYLE.md` look without the background (chick, cat, dog, buffalo, tiger, elephant, Muddle, school hut base, enemy gate) into `Assets/Project/UI/Vectors/ArmyQuiz/`, import as 128 px textured sprites; verify each reads clearly at 32 px on a phone-size Game view
- [ ] 7.6 Draft the Penpot design on `Redesign · Screens`: screen `Army · Battle` (header with Back, level, enemies left; battle field placeholder frame; base HP bar; `Army` title with total units/s; six rows; result panel), components `ArmyUnitRow` (Available, Locked) and `ArmyResultPanel` (Cleared, Fell), the Word Army card on the `Repeat` screen (Enabled, Disabled); library colors and fonts only, nothing like the reference game's look (Penpot MCP, or the REST `update-file` route if MCP does not connect); verify by asking Roman to approve the look before importing
- [ ] 7.7 Run **Chang → Design System → Download and Import from Penpot**; add `Editor/DesignSystem/DesignViewsBuilder.ArmyQuiz.cs` with `BuildArmyQuiz()` (makes `Assets/Project/UI/Views/ArmyQuizView.prefab`, row items, buttons, hides sample rows, puts `ArmyBattleFieldView` on the placeholder, `LocalizedTMPText` keys) and the card wiring in the Repeat view build; call it from `BuildAll`; run **Build Views**; verify the prefabs exist and a second Build Views run changes nothing
- [ ] 7.8 Put `ArmyQuizView` into `Game.unity`, add `[SerializeField] ArmyQuizView` to `GameInstaller` and bind it; verify Play mode: Repeat tab → card → battle runs, Back returns to the Repeat tab
- [ ] 7.9 Update `Docs/ui-design-system.md` (new screen, components and states table rows, the card, the battle field drawn at runtime like the mascot); verify the page reads correctly

## 8. Localization

- [ ] 8.1 Give Roman these rows for the `Lobby` sheet (Key, English, Russian; other columns empty) and do not edit `Localization/*.csv`; verify that before the download every text shows its English fallback, and after Roman's Download Sheets the Russian UI shows the Russian texts:
  - `ArmyQuiz.Title` — Word Army — Армия слов
  - `ArmyQuiz.Card.Subtitle` — Answer questions, grow your army — Отвечай на вопросы, расти армию
  - `ArmyQuiz.Card.Locked` — Play a lesson first — Сначала пройди урок
  - `ArmyQuiz.Level` — Level {0} — Уровень {0}
  - `ArmyQuiz.EnemiesLeft` — {0} left — Осталось {0}
  - `ArmyQuiz.Army` — Army — Армия
  - `ArmyQuiz.UnitsPerSecond` — {0} units/s — {0} в сек.
  - `ArmyQuiz.Damage` — Dmg {0} — Урон {0}
  - `ArmyQuiz.UnitLevel` — Lv. {0} — Ур. {0}
  - `ArmyQuiz.Button.Word` — Word — Слово
  - `ArmyQuiz.Button.Words` — {0} words — {0} слова
  - `ArmyQuiz.Locked.PreviousLevel` — Reach level {0} with the {1} — Подними {1} до уровня {0}
  - `ArmyQuiz.Locked.Content` — Learn sentences of {0}+ words — Изучи предложения от {0} слов
  - `ArmyQuiz.Cleared.Title` — Level {0} cleared! — Уровень {0} пройден!
  - `ArmyQuiz.Cleared.Button` — Next level — Следующий уровень
  - `ArmyQuiz.Fell.Title` — The school fell — Школа пала
  - `ArmyQuiz.Fell.Button` — Try again — Ещё раз
  - `ArmyQuiz.Unit.Chick` — Chick — Цыплёнок
  - `ArmyQuiz.Unit.Cat` — Cat — Кошка
  - `ArmyQuiz.Unit.Dog` — Dog — Собака
  - `ArmyQuiz.Unit.Buffalo` — Buffalo — Буйвол
  - `ArmyQuiz.Unit.Tiger` — Tiger — Тигр
  - `ArmyQuiz.Unit.Elephant` — Elephant — Слон

## 9. Docs

- [ ] 9.1 Write `Docs/army-minigame.md` (loop, tiers → questions, unlocks, formulas and config fields, maps, how to tune in `ArmyQuizConfig.asset`, what is saved, how to run the EditMode tests) and add its row to `Docs/README.md`; verify the Mermaid diagram renders on GitHub
- [ ] 9.2 Update `Docs/architecture.md` (GameFSM diagram and state list with `ArmyQuizState`, `GameInstaller` bindings, UI table row, the `.asmdef` exception), `Docs/glossary.md` (Word Army, Tier, Unit, Muddle), `Docs/known-issues.md` (Tests item: EditMode tests exist for the minigame core); verify the pages read correctly
- [ ] 9.3 Add `Docs/decisions/0002-first-assembly-definition.md` from the template and its row in `Docs/decisions/README.md`; verify the table links work

## 10. Integration checks

- [ ] 10.1 Editor playthrough against every scenario of `specs/army-minigame/spec.md` (fresh guest: card disabled → play one lesson → card enabled; first entry; chick answer right/wrong/with hint; cat locked reason; unlock the cat; pause during a question; Return from a question; clear a level and see the next map; lose and retry; Back; restart the Editor and check saved levels); verify every scenario and note any failure as a fix task
- [ ] 10.2 Play levels 1–5 with the default config and tune `ArmyQuizConfig.asset` so level 1 is cleared with no answers and each later level needs about 1–3 correct answers; copy the final numbers into design §6 and `Docs/army-minigame.md`; verify the EditMode tests still pass
- [ ] 10.3 Local WebGL build (**Chang/Build/WebGL Development**): on a 375×667 and a desktop viewport the screen fits; a full battle at the caps keeps ~60 fps on desktop and no long frames in the Profiler; hiding the tab for a minute does not fast-forward the battle; verify and record the numbers in the PR
- [ ] 10.4 Deploy to `dev.kruchaang.win` and then `staging.kruchaang.win` (Roman runs the wrangler commands) and check on a real phone: entry card, a question round trip, an upgrade saved across a reload, a level cleared; verify before promoting to production

## Workflow follow-up

- Open a GitHub issue for the minigame on the board (DeMoZ/projects/1) and reference it in the PR and `Docs/army-minigame.md`.
- Open a PR from `army-quiz-minigame`; merging into `main` is Roman's step.
- Archive the change (`/opsx:archive`) after the PR is merged, creating `openspec/specs/army-minigame/spec.md`.
