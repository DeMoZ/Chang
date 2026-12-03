# Proposal

## Why

KruChaang has lessons and spaced repetition, but nothing that rewards coming back to practise beyond the marks. The owner wants "games inside the game": a first minigame that turns answering questions into visible progress. It copies the *genre* of an idle lane-defense game (a horde walks a winding road to your base, your units spawn at a steady rate and fight it, levels get harder), but the only economy is learning: **a correct answer upgrades a unit**. Each of the six unit buttons launches a question of its own difficulty, so harder questions give stronger units.

No GitHub issue exists yet; one should be opened on the board (DeMoZ/projects/1) and linked here.

## What Changes

- New minigame **Word Army** (working title, see design.md → Open questions), entered from a new card on the Repeat tab.
- The minigame screen (portrait, phone first, also works in a desktop browser):
  - top half: a battle field with a winding road, enemies walking from the far end to the player's base, units walking out of the base to meet them; base HP bar, level number, enemies left;
  - bottom half: an **Army** list of six unit rows (icon, name, level, units/s, damage) with an **Answer** button instead of a price button;
  - a level result panel (cleared / base fell) with one button.
- The six units are original characters in KruChaang style (a chick, a cat, a dog, a buffalo, a tiger, an elephant — each also shows its Thai name). Enemies are original "Muddles". No names, art, icons, levels or UI look are taken from the reference game.
- Question tiers: unit 1 launches a **Select Word** question; units 2–6 launch a **Build Sentence** question in which 2, 3, 4, 5 or 6 words must be placed. Questions are the existing lesson pages, picked from words and sentences the player has already played, preferring the ones due for repetition.
- A correct answer (without a hint) raises that unit's level by one: more units per second and more damage. The first correct answer unlocks a unit. A wrong answer gives nothing. Answers count for learning exactly like in a lesson (marks, repetition schedule).
- Levels: each level sends a fixed horde; killing it clears the level and opens the next one (harder enemies, a new road from a small set of maps that repeats); losing all base HP restarts the level. Unit levels are never lost.
- Saved per player: current level, best level, unit levels (cloud and local, with the profile). A battle in progress is not saved.
- Two small changes in the shared lesson code so a single question can be played from the minigame: a "minigame" game type that returns to the battle after one question, and a way to force how many words a sentence question hides.
- The project gets its first EditMode tests (battle simulation, upgrade math, tier rules), in a small separate assembly.
- Docs: a new page `Docs/army-minigame.md`, plus updates to `architecture.md`, `learning-logic.md`, `save-and-auth.md`, `ui-design-system.md`, `glossary.md`, `known-issues.md`, `README.md`, and an ADR about the first assembly definition and tests.

Out of scope:

- Currency, prices, shop, ads and ad boosts, prestige, heroes, turrets, abilities (airstrike etc.), stars/ranks, the AUTO button.
- Offline / idle progress while the minigame is closed; saving a battle in progress.
- Other minigames and a dedicated "Games" tab (one entry card is enough for one game).
- New question types: only the existing Select Word and Build Sentence pages are used.
- Sounds and music for the battle.
- Leaderboards and achievements.
- Fixing the hint on the sentence page (known issue); the minigame hides the hint there instead.

## Capabilities

### New Capabilities
- `army-minigame`: the Word Army minigame — entry, battle on a road map, units and their stats, question tiers and how a question's result upgrades a unit, levels, win/lose, what is saved.

### Modified Capabilities
<!-- none: the only existing spec is webgl-page-loading, which this change does not touch -->

## Impact

- New code: `Assets/Project/Scripts/Game/ArmyQuiz/` (controller, views, question builder) and the pure-C# battle core `Assets/Project/Scripts/Game/ArmyQuiz/Core/` with its own assembly definition; EditMode tests in `Assets/Project/Tests/EditMode/`.
- Changed code: `GameFSM` / `StateType` (new state), `LobbyState`, `LobbyController`, `RepetitionController` / `RepetitionView` (entry card), `PagesState` (minigame mode, forced hidden words), `SentenceSelectWords`, `GameBus`, `GameType`, `RepetitionService` (sentence filter by word count), `ProfileData` and `PlayerDataMerge` (saved minigame progress), `GameInstaller`.
- Assets: `Game.unity` (new view), `Assets/Project/Resources/ArmyQuizConfig.asset`, new SVG sprites, a new Penpot screen and components → generated prefabs and a view.
- Localization: new `ArmyQuiz.*` keys for the `Lobby` sheet (rows listed in tasks.md for the owner to add; CSVs are not edited).
- Performance: up to ~120 moving sprites on one canvas in WebGL; capped and pooled.
- Saves: a new field in the profile; no migration (no production users yet).
