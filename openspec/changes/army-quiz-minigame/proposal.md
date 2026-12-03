# Proposal

## Why

KruChaang has lessons and spaced repetition, but nothing that rewards coming back to practise beyond the marks. The owner wants "games inside the game": a first minigame that turns answering questions into visible progress. It copies the *genre* of an idle lane-defense game (a horde walks a winding road to your base, your units spawn at a steady rate and fight it, levels get harder), but the only economy is learning: **a correct answer grows a unit**. Each of the eight unit rows asks a question of its own difficulty, getting harder down the list, so harder questions give stronger units. The battle never stops for a question: the longer the player thinks, the slower the progress.

Issue: https://github.com/DeMoZ/Chang/issues/132

## What Changes

- New **Games** tab in the lobby tab bar (Words, Sentences, Repeat, Games, Profile) with a scrollable list of game cards; the first card is the minigame **Word Army** (working title, see design.md → Open questions), marked Demo while a demo limit is set.
- The minigame screen (portrait, phone first, also works in a desktop browser):
  - top half: a battle field with a winding road, enemies walking from the gate to Kru Chaang's school, units walking out of the school to meet them; base HP bar, level number, enemies left;
  - bottom half: an **Army** list of eight unit rows (icon, level, name and Thai name, question kind, stars, a progress bar of 10 correct answers, units/s, damage) with an **Answer** button instead of a price button;
  - a result panel (cleared / school fell / demo end) with one button.
- Answering: the Answer button opens a compact question panel in place of the Army list, which is shown blurred behind it; the battle keeps running. The panel follows the lesson exercises (pick or place, Check, right/wrong with the right answer, Continue). No demonstrations and no hints in the minigame.
- Progression: a correct answer raises the unit's level by 1, which raises only its spawn rate; every 10 correct answers give the unit a star with a damage and HP step. A correct answer restores base HP, a wrong one takes base HP away and the next question of the same row is shown. No cooldown.
- Eight Thai-styled units: Guard (sword and shield) and Twin Blades (berserker with two swords) fight in melee; Archer, Spear Thrower (hits two in a row), Net Caster (a round fishing net that slows and deals small damage), Blowgun Hunter (poison), War Drummer (raises the damage of nearby units) and Rocketeer (a bamboo bang fai rocket with an area hit) fight at range.
- Enemies are original drawings of characters from Thai folk tales, each with one trait: will-o'-wisp (Phi Khamot, groups), Krasue (fast), Phi Pop (regenerates), Pret (tough, hits the school hard) and the Yak boss (armor) every fifth level. Nothing is taken from the reference game: no names, art, icons, levels or UI look.
- Question tiers: rows 1–3 ask Select Word questions (Thai → translation with 4 options; translation → Thai with 6; sound only with 6); rows 4–8 ask Build Sentence questions placing 2, 3, 3, 4 and 4 words with more wrong words among the choices, then no transliteration, and in the last row sound only. A sentence may be longer than the words to place but never shorter. Questions use only played words and sentences, due ones first, and count for learning exactly like lesson answers (logs, marks, repetition schedule).
- Levels: each level sends a horde; killing it clears the level and opens the next one (more and stronger enemies, a road from three maps in turn); losing all base HP restarts the level. Unit levels and stars are never lost.
- Demo hook only: a demo level limit in the config (off by default). No in-game currency and no purchases; monetization is future work (direction recorded in design.md).
- Saved per player, shared by all learn languages: current level, best level, unit levels (cloud and local, with the profile). A battle in progress is not saved.
- Shared lesson code: the sentence preparation moves out of `PagesState` into `SentenceQuestionPreparer` and the sentence answer check out of `SentenceSelectWordState` into `SentenceAnswerChecker`, unchanged for lessons, so the minigame asks and checks sentences exactly like a lesson; the preparer learns to hide an exact number of words and to add a number of wrong words.
- The project gets its first EditMode tests (battle simulation, stats, horde, progress, tier rules), in a small separate assembly.
- Docs: a new page `Docs/army-minigame.md`, plus updates to `architecture.md`, `learning-logic.md`, `save-and-auth.md`, `ui-design-system.md`, `glossary.md`, `known-issues.md`, `README.md`, and an ADR about the first assembly definition and tests.

Out of scope:

- Monetization: in-game currency, prices, shop, real-money "diamonds", ads, full-version unlock (only the demo level limit hook is built).
- Prestige, heroes, turrets, abilities (airstrike etc.), the AUTO button, boosts.
- Offline / idle progress while the minigame is closed; saving a battle in progress.
- Other games in the Games tab.
- New question types (typing, tones, script matching) and new long sentences in the content.
- Sounds and music for the battle.
- Leaderboards and achievements.
- Fixing the hint on the sentence page (known issue): the minigame has no hints at all.

## Capabilities

### New Capabilities
- `army-minigame`: the Games tab and the Word Army minigame — entry, battle on a road map, units, enemies and their mechanics, question tiers in the compact panel and how an answer changes units and base HP, levels, win/lose, demo limit, what is saved.

### Modified Capabilities
<!-- none: the only existing spec is webgl-page-loading, which this change does not touch -->

## Impact

- New code: `Assets/Project/Scripts/Game/ArmyQuiz/` (controllers, views, question panel, question builder, blur snapshot), the pure-C# battle core `Assets/Project/Scripts/Game/ArmyQuiz/Core/` with its own assembly definition, `Game/MainTabs/GamesScreen/` (Games tab), `Services/SentenceQuestionPreparer.cs`, `Game/Core/SentenceAnswerChecker.cs`; EditMode tests in `Assets/Project/Tests/EditMode/`.
- Changed code: `GameFSM` / `StateType` (new state), `MainTabType`, `MainUiView`, `LobbyController`, `LobbyState`, `PagesState` and `SentenceSelectWordState` (code moved to the shared classes), `SentenceSelectWords` (two fields), `RepetitionService` (played checks, sentence filter by word count), `ProfileData` and `PlayerDataMerge` (saved minigame progress), `GameInstaller`, `DesignViewsBuilder.Screens.cs` (five tabs).
- Assets: `Game.unity` (new views), `Assets/Project/Resources/ArmyQuizConfig.asset`, a UI blur shader and material, new SVG sprites; Penpot: the five-tab `TabBar`, the Games screen and card, the battle and question screens and components, drawn by the executor → generated prefabs and views.
- Localization: new `ArmyQuiz.*`, `Games.*` and `Lobby.Tab.Games` keys for the `Lobby` sheet (rows listed in tasks.md for the owner to add; CSVs are not edited).
- Performance: up to ~120 moving sprites and 40 projectiles on one nested canvas in WebGL; capped and pooled; the blur costs one snapshot per opened question.
- Saves: a new field in the profile, saved at most every 10 s; no migration (no production users yet).
