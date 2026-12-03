# Design

## Context

See proposal.md for the why. What exists and shapes the approach (paths from `Assets/Project/Scripts/`):

- **Flow.** `Game/FSM/GameFSM.cs` has two states, `LobbyState` and `PagesState` (`StateType` in `Game/FSM/FSMEnums.cs`). States are created with `new` and injected with `DiContainer.Inject`. The lobby starts a lesson by filling `GameBus` (`SetLesson`, `GameType`) and returning `StateType.PlayPages` (`LobbyController` → `LobbyState.OnExitState`). `LobbyController` remembers the current tab, so coming back to the lobby reopens the same tab.
- **Questions.** `Game/FSM/GameFSMStates/PagesState.cs` runs a `Lesson` (`Game/Core/Lesson.cs`) through `PagesFSM`: it preloads images/sounds behind a loading popup, inserts a Demonstration for words with no log or mark < 1, checks answers (`OnCheckSelectWordAsync`, `OnCheckSentenceSelectWordsAsync`), writes logs (`ProfileService.AddVocabularyLog` / `AddSentenceLog`), re-queues wrong answers, saves after every answer, adds a generated MatchWords page when the queue is empty and ends on the Result page. The overlay (`GameOverlayController`) owns Check/Continue/Return/Hint.
- **Question types.** `QuestSelectWord` and `SentenceSelectWords` (`Game/Core/Questions.cs`). For a sentence, `PagesState.InitSentenceQuest` hides every `SentenceWord` with `DisplayIndex <= sentence mark`; the hidden words are what the player places. So "a sentence with N words" can be made by hiding exactly N words. Content today: 29 Thai sentences with 2 (1), 3 (10), 4 (14), 5 (3) and 6 (1) words.
- **Picking played content.** `Services/RepetitionService.cs` picks played keys, due first, weighted by priority (`GetVocabularyRepetition`, `GetSentencesRepetition`). `Services/RepetitionLessonBuilder.cs` turns candidates into a `Lesson` with the right answer options for words.
- **Saves.** `Profile/ProfileData.cs` (name, gender, mascot…) is saved by `ProfileService.SaveProfileDataAsync` to PlayerPrefs and Unity Cloud Save under one key. `Profile/PlayerDataMerge.MergeProfile` merges a guest profile into an account.
- **UI.** uGUI, Controller + View (`Docs/architecture.md`), views are prefab variants of screens generated from Penpot and built by `Editor/DesignSystem/DesignViewsBuilder*.cs` (`Docs/ui-design-system.md`). The Repeat tab is `RepetitionController` / `RepetitionView`. Configs are ScriptableObjects in `Assets/Project/Resources` bound with `FromScriptableObjectResource` (`RepetitionConfig`).
- **Tests.** None: everything is in `Assembly-CSharp`, no `.asmdef`; `com.unity.test-framework` 1.6.0 is installed. Assembly definitions cannot reference `Assembly-CSharp`.

## Goals / Non-Goals

**Goals:**
- One minigame on top of the existing question pages, with no new question UI.
- A battle core that is plain C#, deterministic and covered by EditMode tests.
- Smooth on WebGL on a mid phone: bounded body counts, pooled sprites, one cheap canvas.

**Non-Goals:**
- A generic minigame framework. Names stay `ArmyQuiz*`; a second game can extract what it needs.
- Balance perfection: the numbers live in a config asset and are tuned by playing.
- Rewriting `PagesState` or the overlay; only the minimum hooks for a one-question round trip.

## Decisions

### 1. A new GameFSM state; a question is a round trip through `PagesState`

`StateType.ArmyQuiz` (appended) → `Game/FSM/GameFSMStates/ArmyQuizState.cs`, created and injected in `GameFSM` like the other two.

```mermaid
stateDiagram-v2
    Lobby --> ArmyQuiz: Word Army card (Repeat tab)
    ArmyQuiz --> PlayPages: Answer button (GameBus: one-question lesson, GameType.ArmyQuiz, pending tier)
    PlayPages --> ArmyQuiz: Continue after the answer / Return
    ArmyQuiz --> Lobby: Back
```

- The battle lives in `ArmyQuizController` (a DI singleton), not in the state, so it survives the state switch. `ArmyQuizState.Exit` only hides the view; the view's `Update` is what ticks the battle, so a hidden view means a paused battle (spec "Answering pauses the battle") with no extra pause flag.
- `ArmyQuizState.Enter`: if `GameBus.ArmyQuizTier > 0` (coming back from a question) → `controller.ApplyAnswer(tier, GameBus.ArmyQuizUpgrade)`, then clear both; then `controller.Enter()`, which starts the current level if there is no battle.
- Back → `controller.DropBattle()` → `StateType.Lobby`.
- *Alternatives:* (a) open the pages over the battle inside `ArmyQuizState` with its own `PagesFSM` — would duplicate the check/log/save code of `PagesState` (≈300 lines); (b) a mini question widget inside the battle screen — a new question UI, against "reuse the exercises". The round trip costs a short loading popup per question (see Risks) but reuses everything.

### 2. Minigame mode in `PagesState` (`GameType.ArmyQuiz`)

`GameType.ArmyQuiz` is appended to the enum. `GameBus` gets `int ArmyQuizTier` and `bool ArmyQuizUpgrade`. In `PagesState`, with `IsArmyQuiz => Bus.GameType == GameType.ArmyQuiz`:

1. **Result.** In both `OnCheckSelectWordAsync` and `OnCheckSentenceSelectWordsAsync`, when `IsArmyQuiz` and `lesson.Questions.Contains(lesson.CurrentQuestion)` (so a Demonstration page doesn't count): `Bus.ArmyQuizUpgrade = isCorrect && !QuestionResult.IsHintUsed`.
2. **No retry.** Skip `EnqueueCurrentQuestion()` on a wrong answer when `IsArmyQuiz`.
3. **Back to the battle.** In `OnContinueAsync`, right after the Result check: `if (IsArmyQuiz && lesson.QuestionQueue.Count == 0) { OnStateResult.Invoke(StateType.ArmyQuiz); return; }` — no generated MatchWords, no Result page.
4. **Return button.** `ExitToLobby` returns `StateType.ArmyQuiz` when `IsArmyQuiz` (the confirm popup text stays the lesson one). `ArmyQuizUpgrade` stays `false`.
5. **Hint.** `EnableHintButton(!IsArmyQuiz || Bus.Lesson.Questions[0].Type == ChangTypes.SelectWord)`: the sentence hint throws `NotImplementedException` (`Docs/known-issues.md`), so it is hidden on minigame sentence questions.

Logs, marks, saves and the demonstration insertion are untouched, which gives spec "Answers count for learning" for free.

### 3. Forced number of hidden words

`SentenceSelectWords` gets `public int HiddenWordsCount { get; set; }` (0 = the usual mark rule). `PagesState.InitSentenceQuest` turns its `foreach` into a `for` and, when `HiddenWordsCount > 0`, hides the words whose indices come from `ArmyTierRules.SelectHiddenIndices(displayIndices, HiddenWordsCount)`: the N words with the lowest `DisplayIndex`, ties by position. Lowest first matches the authored difficulty order (the mark rule also hides low indices first). The distractor padding (`AddAlternativeMixWords`, mark ≥ 5) stays as it is.

### 4. Picking a question: `ArmyQuizQuestionBuilder`

`Game/ArmyQuiz/ArmyQuizQuestionBuilder.cs`, bound in `GameInstaller`, depends on `RepetitionService` and `RepetitionLessonBuilder`:

- `bool HasContent(int tier)`: tier 1 → `CanRepeatVocabulary()`; tier N → `CanRepeatSentences(null, minWords: N)`.
- `bool TryBuild(int tier, out Lesson lesson)`: candidates from `GetVocabularyRepetition()` or `GetSentencesRepetition(null, minWords: tier)`; take the first (already a due-first weighted pick); `RepetitionLessonBuilder.Build([candidate])`; for tiers ≥ 2 set `HiddenWordsCount = tier` on the sentence question.

`RepetitionService` gets an optional `int minWords = 0` on `CanRepeatSentences`, `GetSentencesRepetition` and the private `GetSentencesCandidates`, filtering by `_gameBus.Sentences[key].SentenceWords.Count >= minWords`. Existing callers are unchanged. *Alternative:* a separate picker copying the weighting — duplicate logic.

### 5. Battle core: plain C#, 1D lane, fixed step

Folder `Game/ArmyQuiz/Core/` with its own assembly `Chang.ArmyQuiz.Core` (namespace `Chang.ArmyQuiz`, engine references allowed, references nothing of `Assembly-CSharp`; `Assembly-CSharp` sees it automatically). Files:

| File | What |
|---|---|
| `ArmyQuizConfig.cs` | `ScriptableObject`, `ResourcePath = "ArmyQuizConfig"`; holds `BattleSettings`, `UnitSettings[6]`, `EnemySettings`, `ArmyMapSettings[]`, `UnlockLevel`; static `DefaultUnits()` etc. used as field initializers and by tests |
| `ArmySettings.cs` | `[Serializable]` plain classes `BattleSettings`, `UnitSettings`, `EnemySettings`, `ArmyMapSettings` with public fields |
| `ArmyStats.cs` | static `UnitStats Unit(UnitSettings, int level)`, `EnemyStats Enemy(EnemySettings, int levelNumber)`; readonly structs |
| `ArmyBattle.cs` | the simulation; `ArmyBody` (Id, Tier, Position, Hp, MaxHp, Damage, Speed, Range, AttackInterval, Cooldown, BaseDamage) |
| `ArmyMap.cs` | polyline with cumulative lengths: `PointAt(t)`, `DirectionAt(t)`, t ∈ [0, 1] |
| `ArmyProgress.cs` | `[Serializable]` saved progress + rules |
| `ArmyTierRules.cs` | tier → question kind, tier state, `SelectHiddenIndices` |

**Why 1D.** The road is a polyline, so every body is just a distance along it (0 = enemy gate, `LaneLength` = base). Fighting, blocking and reaching the base are comparisons of floats; the map only matters for drawing. Speeds are in lane units, so a longer-looking map doesn't change difficulty. *Alternative:* 2D steering/physics — far more code and CPU, no gameplay gain for a single road.

**Step.** `Step(float frameDeltaTime)` adds the time to an accumulator capped at `MaxStepsPerFrame × FixedStep` (8 × 1/32 s = 0.25 s; spec "Battle stays smooth on the web") and runs fixed steps of `FixedStep = 1/32 s` (exact in binary, so tests count spawns exactly). One step, `h = FixedStep`, does nothing once `Result != None`:

1. **Spawn enemies.** `enemyProgress += rate·h`; while `≥ 1`, `toSpawn > 0` and `enemies < MaxEnemies`: add one at position 0, `enemyProgress -= 1`. If the cap blocks, clamp `enemyProgress` to 1.
2. **Spawn units.** The same per unlocked tier (level ≥ 1) at position `LaneLength`, cap `MaxUnits` over all tiers, tiers in order 1→6.
3. **Fronts.** Front enemy = max position; front unit = min position.
4. **Hits.** A unit is engaged when a front enemy exists and `unit.Position − frontEnemy.Position ≤ unit.Range`; an enemy likewise against the front unit. An engaged body lowers its cooldown by `h`; at ≤ 0 it adds its damage to the target's pending damage and adds its interval to the cooldown. A not engaged body's cooldown goes to `max(0, cooldown − h)` (so it hits on contact). Pending damage is applied after all bodies, then bodies with HP ≤ 0 are removed (simultaneous hits, order-independent).
5. **Move.** Not engaged units: `pos = max(pos − speed·h, frontEnemy?.Position ?? -∞)`; a unit at `pos ≤ 0` is removed. Not engaged enemies: `pos = min(pos + speed·h, frontUnit?.Position ?? +∞)`; an enemy at `pos ≥ LaneLength` is removed and `BaseHp -= BaseDamage`.
6. **Result.** `BaseHp ≤ 0` → `BaseHp = 0`, `Fell`; else `toSpawn == 0 && enemies == 0` → `Cleared`.

Public read side: `Units`, `Enemies` (lists of `ArmyBody`), `BaseHp`, `MaxBaseHp`, `EnemiesLeft = toSpawn + enemies.Count`, `Result`, `LevelNumber`. `SetUnitLevel(tier, level)` changes the stats of the *next* spawns of that tier (bodies on the road keep theirs). Ids increase from 1 and are never reused within a battle (the view maps id → pooled image). No randomness in the core.

### 6. Stats formulas and default numbers

Unit of level ℓ (ℓ = 0: locked, rate 0):

- `rate = min(BaseRate × (1 + RateGrowth × (ℓ − 1)), MaxRate)`
- `damage = BaseDamage × (1 + DamageGrowth)^(ℓ − 1)`, `hp = BaseHp × (1 + HpGrowth)^(ℓ − 1)`

Enemy of level number n ≥ 1:

- `count = BaseCount + CountPerLevel × (n − 1)`, `rate = min(BaseRate + RatePerLevel × (n − 1), MaxRate)`
- `hp = BaseHp × (1 + HpGrowth)^(n − 1)`, `damage = BaseDamage × (1 + DamageGrowth)^(n − 1)`; `BaseDamage` to the base = 1 per enemy

Defaults (starting point for tuning, all in the config asset):

| Tier | Unit (Thai) | Base rate /s | Max rate | Damage | HP | Speed | Interval s | Range |
|---|---|---|---|---|---|---|---|---|
| 1 | Chick (ไก่) | 1.0 | 4.0 | 5 | 20 | 10 | 1.0 | 2 |
| 2 | Cat (แมว) | 0.6 | 3.0 | 12 | 45 | 10 | 1.0 | 2 |
| 3 | Dog (หมา) | 0.4 | 2.0 | 25 | 90 | 9 | 1.0 | 2 |
| 4 | Buffalo (ควาย) | 0.25 | 1.5 | 60 | 250 | 7 | 1.2 | 2 |
| 5 | Tiger (เสือ) | 0.15 | 1.0 | 150 | 450 | 12 | 1.0 | 2 |
| 6 | Elephant (ช้าง) | 0.08 | 0.6 | 400 | 1500 | 6 | 1.5 | 3 |

All units: `RateGrowth 0.10`, `DamageGrowth 0.15`, `HpGrowth 0.15`. Damage × rate per tier at level 1: 5, 7.2, 10, 15, 22.5, 32 and at the caps 20, 36, 50, 90, 150, 240 (same multiplier per level), so a harder tier is always worth more (spec "Harder tier, stronger unit"; a test checks levels 1–100 on the defaults).

Enemy ("Muddle"): `BaseCount 20`, `CountPerLevel 8`, `BaseHp 25`, `HpGrowth 0.30`, `BaseDamage 3`, `DamageGrowth 0.20`, `BaseRate 0.8`, `RatePerLevel 0.1`, `MaxRate 4`, `Speed 5`, `Interval 1`, `Range 2`, base damage 1. Battle: `LaneLength 100`, `BaseHp 20`, `MaxUnits 60`, `MaxEnemies 60`, `FixedStep 1/32`, `MaxStepsPerFrame 8`. `UnlockLevel 3`.

A quick script of these rules (chick only) clears levels 1–3 at chick level 1, then needs chick level 4, 5, 7, 8, 10, 12, 13 for levels 4–10: about 1.5 correct answers per level on tier 1, fewer with higher tiers. Levels 1–3 work as onboarding.

### 7. Tiers, unlocks and progress

- `ArmyTierRules.QuestionWords(tier)`: 0 for tier 1 (Select Word), `tier` for 2–6.
- `ArmyTierRules.GetState(tier, progress, unlockLevel, hasContent)` → `Available`, `NeedsPreviousLevel`, `NeedsContent` (checked in this order; tier 1 only needs content).
- `ArmyProgress`: `CurrentLevel = 1`, `BestLevel = 0` (highest cleared), `UnitLevels = {1, 0, 0, 0, 0, 0}`; `Upgrade(tier)` (+1), `CompleteLevel()` (`BestLevel = max(BestLevel, CurrentLevel)`, `CurrentLevel++`), `Normalize()` (array length 6, chick ≥ 1, `CurrentLevel ≥ 1`; called after load), static `PickForMerge(account, guest)` (higher `BestLevel` wins, account on a tie or when guest is null).

### 8. Saves: a field in `ProfileData`

`ProfileData` gets `[JsonProperty] public ArmyProgress ArmyQuiz { get; set; } = new();`; `PlayerDataMerge.MergeProfile` sets `account.ArmyQuiz = ArmyProgress.PickForMerge(account.ArmyQuiz, guest.ArmyQuiz)`. The controller saves with `ProfileService.SaveProfileDataAsync` after an upgrade and after a cleared level. Progress is per player, not per learn language (it is a game reward; open question below).

*Alternative:* its own Cloud Save key — needs new methods in `IDataProvider`, both providers, `LoadAllAsync`/`SaveAllAsync` and the merge; the profile already carries the mascot the same way. No migration: no production users (missing field → defaults).

### 9. Screen: controller, views, drawing

Assembly-CSharp, `Game/ArmyQuiz/`:

- `ArmyQuizController : IViewController` — deps `ArmyQuizView`, `ArmyQuizConfig`, `ProfileService`, `ArmyQuizQuestionBuilder`. `Init(Action<int> onAnswer, Action onBack)`, `Enter()`, `Exit()`, `ApplyAnswer(int tier, bool upgrade)`, `DropBattle()`. Owns the `ArmyBattle` and builds `ArmyMap`s from the config. On each tick: `battle.Step(dt)`, `view.Render(battle, map)`, refresh the header (level, enemies left, base HP) and the rows when something changed (level, tier state); on `Result` shows the panel once. Panel button: `Cleared` → `CompleteLevel`, save, new battle; `Fell` → new battle of the same level.
- `ArmyQuizView : MonoBehaviour` — header texts, base HP bar, Back button, six `ArmyUnitRowView`, result panel, `ArmyBattleFieldView`; `Init(...)` takes the callbacks (`onTick(float)`, `onAnswer(int)`, `onBack`, `onPanelButton`); `Update` calls `onTick(Time.unscaledDeltaTime)`.
- `ArmyUnitRowView : MonoBehaviour` — icon, name, Thai name, level, `units/s`, damage, button label (`Word` / `N words`), reason text; `DesignStates` Available / Locked.
- `ArmyBattleFieldView : MonoBehaviour` — on its own nested `Canvas` (only it rebuilds every frame); `ArmyLaneGraphic` draws the road; pooled `Image`s (prewarmed to `MaxUnits` + `MaxEnemies`, `raycastTarget = false`) keyed by body id; position = `map.PointAt(pos / LaneLength)` in the field rect plus a fixed sideways offset from the id (golden-ratio hash → ±35 % of the road width), so a crowd spreads across the road without randomness in the core.
- `ArmyLaneGraphic : MaskableGraphic` — one quad per segment plus a square at each joint, width from the field size.

Maps (normalized, y up, first point = enemy gate at the top, last = base at the bottom center); level n uses `Maps[(n − 1) % Maps.Length]`:

- A: (0.75,1.00) (0.75,0.72) (0.25,0.72) (0.25,0.42) (0.50,0.42) (0.50,0.08)
- B: (0.20,1.00) (0.20,0.62) (0.80,0.62) (0.80,0.30) (0.50,0.30) (0.50,0.08)
- C: (0.50,1.00) (0.50,0.82) (0.15,0.82) (0.15,0.55) (0.85,0.55) (0.85,0.28) (0.50,0.28) (0.50,0.08)

`GameInstaller` binds `ArmyQuizConfig` (`FromScriptableObjectResource`), `ArmyQuizQuestionBuilder`, `ArmyQuizController` and the `ArmyQuizView` scene reference.

**Entry card.** `RepetitionView` gets a Word Army card (button + subtitle); `RepetitionController.Init` takes `onArmyQuizClick` and `SetAsync` sets the card interactable from `ArmyQuizQuestionBuilder.HasContent(1)`. `LobbyController.Init(onExitState, onArmyQuiz)` passes it on; `LobbyState` returns `StateType.ArmyQuiz`. The lobby keeps the Repeat tab, so Back lands there.

### 10. Look

- Penpot (source of truth): screen `Army · Battle` on `Redesign · Screens` (header, battle field placeholder frame, base HP bar, Army list, result panel), components `ArmyUnitRow` (variants Available, Locked), `ArmyResultPanel` (Cleared, Fell), and the Word Army card on the `Repeat` screen. Library colors and fonts only. Then the normal import and a new `BuildArmyQuiz()` in `Editor/DesignSystem/DesignViewsBuilder.ArmyQuiz.cs` (partial, like `.Login.cs`) that makes `Views/ArmyQuizView.prefab`: adds buttons, hides sample rows, puts `ArmyBattleFieldView` on the placeholder.
- Art: 6 unit sprites + 1 enemy + base + gate as SVGs in the warm, thick-outline storybook style of `Tools/WordImages/STYLE.md` (no background vignette, transparent), in `Assets/Project/UI/Vectors/ArmyQuiz/`, imported as small textured sprites (128 px). The Muddle is a small grey-violet fuzzy cloud with eyes (it "muddles words"). The base is Kru Chaang's little school hut.
- Texts: `ArmyQuiz.*` keys in the `Lobby` sheet (list in tasks.md).

### 11. Tests and the first assembly definition

`Assets/Project/Tests/EditMode/Chang.ArmyQuiz.Tests.asmdef` (Editor only, `UNITY_INCLUDE_TESTS`, references `Chang.ArmyQuiz.Core`, `UnityEngine.TestRunner`, `UnityEditor.TestRunner`, `nunit.framework.dll`). Only the core is unit-tested; the flow through `PagesState` and the views is checked by hand in the Editor and in WebGL. Recorded as ADR 0002 (first `.asmdef`: only for code that is plain C# and needs tests; the rest stays in `Assembly-CSharp`).

### 12. Docs

- New `Docs/army-minigame.md`: the loop, tiers, formulas, config fields, maps, how to tune, what is saved; row in `Docs/README.md`.
- `Docs/architecture.md`: `ArmyQuizState` in the GameFSM diagram and table, `GameInstaller` bindings, the screen in the UI table, "the project has no `.asmdef`" → the one exception.
- `Docs/learning-logic.md`: minigame answers count like lesson answers; `HiddenWordsCount`; no re-queue in the minigame.
- `Docs/save-and-auth.md`: `ProfileData.ArmyQuiz` and its merge rule.
- `Docs/ui-design-system.md`: the new screen, components and states, the entry card.
- `Docs/glossary.md`: Word Army, Tier, Unit, Muddle. `Docs/known-issues.md`: the Tests item (EditMode tests now exist for the minigame core). `Docs/decisions/0002-first-assembly-definition.md` + its row.

## Risks / Trade-offs

- [A loading popup on every question: `PagesState` preloads and releases the question's images/sounds each time] → acceptable for the MVP (a few small assets, usually cached); if it feels slow, keep the content provider alive while in the minigame (later change).
- [Too little long content: tier 5 has 4 sentences, tier 6 only 1, and they must be played first] → rows show "learn longer sentences"; add longer sentences in the Google Sheet (open question).
- [Guessing: Select Word has 1 in ~6 right by chance] → every attempt costs time and a wrong answer costs −3 to the mark, which also makes the word due sooner; a cooldown is an open question.
- [Front-only targeting looks simple (everyone hits the first body)] → reads as a crowd brawl at the front line; good enough for the genre, cheap.
- [Bodies stack at the same position] → sideways spread by id; a small backward offset by stack index can be added in the view if it looks flat.
- [Canvas rebuild of ~120 images per frame on WebGL] → nested canvas, no raycast, no layout groups inside the field, caps in the config; checked in the WebGL build with the profiler.
- [The profile save after each upgrade adds a cloud request per correct answer] → the progress save already does one; Cloud Save has retry on rate limit. Batch later if needed.
- [First `.asmdef` in the project] → small and leaf-only (nothing in it references the game); ADR explains when to add another.

## Migration Plan

- No data migration (no production users). Old profiles get the default progress.
- Ships with the next normal build: Editor → local WebGL build → `dev` → `staging` → production (`Docs/build-and-deploy.md`). Localization rows must be in the sheet and downloaded before the release build.
- Rollback: Cloudflare Pages rollback; the extra profile field is ignored by an older client.

## Decisions made without the owner (please review)

1. Entry is a card on the **Repeat** tab, not a new "Games" tab (one game does not need a tab; the game uses played content like repetition).
2. "A sentence with two/three… words" = a sentence in which exactly 2…6 words are **hidden and must be placed**, the sentence may be longer. Tier N needs a played sentence with ≥ N words.
3. Questions use only **played** words and sentences, due first (the minigame doubles as repetition).
4. One tap = one question. The battle **pauses** while the question is open.
5. **Wrong answer:** no upgrade, no other penalty in the game; the learning mark drops as usual; the question is not repeated.
6. **Hint:** allowed on Select Word, but then a correct answer gives no upgrade; hidden on sentence questions.
7. **Upgrade:** +1 level per clean correct answer, no stars/ranks; chick starts at level 1, the rest at 0; tier N unlocks when tier N−1 is level 3.
8. **Levels:** endless, three maps in turn; losing restarts the level, unit levels are never lost; no reward for clearing except the next level.
9. **No offline/idle progress**, no AUTO, no currency, no turrets/abilities. A battle in progress is not saved.
10. Progress is **per player**, not per learn language, stored in the profile.
11. Names: game "Word Army", units chick/cat/dog/buffalo/tiger/elephant with Thai names, enemy "Muddle", base = Kru Chaang's school.
12. Numbers in §6 are a first guess; tuning happens in the config asset.

## Open Questions

- Final name of the minigame (Word Army is a working title) and of the enemy.
- Should progress be per learn language (when more languages come) instead of per player?
- Is a short cooldown after a wrong answer (e.g. 5 s on that button) wanted to stop guessing?
- Should the battle keep running while a question is open (more pressure, but breaks "pause = fair for learners")?
- Content: add more 5- and 6-word sentences to the Google Sheet so tiers 5–6 are reachable? Today a player must have played the only 6-word sentence to unlock the elephant.
- Penpot: will Roman draw the `Army · Battle` screen and components himself, or should the executor draw them (Penpot MCP / REST)? Tasks assume the executor drafts them and Roman approves the look before the import.
- A GitHub issue for this change: number to reference in the PR and docs.
