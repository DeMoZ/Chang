# Proposal

## Why

KruChaang has lessons and spaced repetition, but nothing that rewards coming back to practise beyond the marks. The owner wants "games inside the game": minigames that turn answering questions into visible progress, developed independently of the Chang project and plugged into it. The first one, **Myth Army** (working title), copies the *genre* of an idle lane-defense game: a horde walks a winding road to your base, your units spawn at a steady rate and fight it, waves get harder. The only economy is learning: **a correct answer grows a unit**. Each of the eight unit rows asks a question of its own difficulty, so harder questions give stronger units. The battle never stops for a question: the longer the player thinks, the slower the progress. A roguelite loop (run progress, permanent progress on restart, achievements) and a one-time unlock of the 100-level free cap give it a long life and a first, honest monetization.

Issue: https://github.com/DeMoZ/Chang/issues/132

## What Changes

The work is split across three repositories (design.md Parts A–C):

**Chang — the host (this repo):**
- New **Games** tab in the lobby tab bar (Words, Sentences, Repeat, Games, Profile) with a scrollable list of game cards from a games catalog; Myth Army is the first card.
- Minigames are UPM packages (git URL with a tag) that implement a small **minigame SDK**; Chang implements the host side: loading a game (its assets from a remote Addressables group), launching it full screen, pausing, leaving back to the Games tab.
- Host services for games: a **save slot** per game in the player profile (local + cloud, merged on sign-in), a **question service** that asks lesson-style questions from the player's played words and sentences in a compact panel over an area the game chooses (blurred backdrop, no hints, no demonstrations, answers count for learning exactly like lessons, a correct answer goes straight to the next question of the same kind, close any time), **entitlements** saved to the account and counted on every platform, with a purchase interface (dev/test unlock only in this change) that only a signed-in player can use (a guest is sent to sign-in first), localization (each game reads its own localization sheet, shipped as a CSV in its package), audio and theme (fonts, colors).
- Shared lesson code: the sentence preparation moves out of `PagesState` into `SentenceQuestionPreparer` and the sentence check out of `SentenceSelectWordState` into `SentenceAnswerChecker`, unchanged for lessons; the preparer learns to hide an exact number of words and to add wrong words.
- First assembly definitions and EditMode tests in Chang (host rules), an ADR, docs.

**ChangGamesSdk — the contract (new repo):** interfaces and data types (`IMinigame`, `IGameHost`, `IGameSave`, `IQuestionService`, `IQuestionSession`, `IEntitlements`, `IGameLocalization`, `IGameAudio`, `IGameTheme`, `MinigameDefinition`, `QuestionPreset`…) and a fake host so games run standalone.

**MythArmy — the game (new repo, own Unity project and OpenSpec):**
- Battle on a winding road with **thousands of bodies** (caps 1,500 units and 1,500 enemies), built on a custom data-oriented ECS (struct-of-arrays + systems) with one batched mesh per frame; works on WebGL, Android, iOS and Telegram.
- Eight Thai-styled units (Guard, Archer, Twin Blades, Spear Thrower, Net Caster, Blowgun Hunter, War Drummer, Rocketeer) and five folk-tale enemies (will-o'-wisp, Krasue, Phi Pop, Pret, Yak boss), drawn **top-down and cartoony, no guts, no blood, no splatter**.
- Waves without an end; a correct answer raises a unit's level (spawn rate), every 10 levels a star (damage and HP); wrong answers hurt the school.
- **Run and permanent progression:** unit levels are run progress and burn on **Start over**; Start over converts the run into permanent points (more for deeper runs); achievements give points too; points buy permanent ranks per unit type.
- **Paywall:** the free version caps a run at 100 unit levels in total; a one-time unlock (175 THB intended on the web; store prices chosen later, from the provider) removes the cap; a guest signs in first; restarting is always the free alternative. No in-game currency.
- Own localization sheet `MythArmy` (downloaded into the package as `MythArmy.csv`), separate from Chang's sheets.

Out of scope:

- Real payment providers (Google Play, App Store, web checkout, Telegram Stars) and server-side receipt validation — follow-up changes; this change ships the purchase interface with a dev/test unlock.
- Runtime code download or hot-update of games; other games in the Games tab.
- In-game currency, "diamonds", ads, boosts, heroes, turrets, abilities, the AUTO button.
- Offline / idle progress while the game is closed; saving a battle in progress.
- New question types (typing, tones, script matching) and new long sentences in the content.
- Sounds and music for the battle; leaderboards.
- Fixing the hint on the sentence page (known issue): the minigame has no hints at all.
- A design-system builder shared with games.

## Capabilities

### New Capabilities
- `games-host`: Chang's Games tab, game catalog and loading, the save slot, the question service and its compact panel, entitlements with the dev unlock, and the host side of localization, audio and theme.
- `games-sdk`: the contract package between Chang and a minigame, and its fake host. Planned here; moves to the `DeMoZ/ChangGamesSdk` repo at bootstrap and is removed from this change before archive.
- `myth-army`: the Myth Army game — battle, units, enemies, waves, tiers, run and permanent progression, achievements, paywall, look. Planned here; moves to the `DeMoZ/MythArmy` repo at bootstrap and is removed from this change before archive.

### Modified Capabilities
<!-- none: the only existing spec is webgl-page-loading, which this change does not touch -->

## Impact

- **Chang new code:** `Assets/Project/Scripts/Game/Games/` (catalog, host config, `MinigameHostController`, `ChangGameHost`, save, questions with the panel and blur, purchases), `Game/Games/Core/` with `Chang.Games.Core.asmdef`, `Game/MainTabs/GamesScreen/`, `Game/FSM/GameFSMStates/MinigameState.cs`, `Services/SentenceQuestionPreparer.cs`, `Game/Core/SentenceAnswerChecker.cs`; EditMode tests in `Assets/Project/Tests/EditMode/`.
- **Chang changed code:** `GameFSM` / `StateType`, `MainTabType`, `MainUiView`, `LobbyController`, `LobbyState`, `PagesState`, `SentenceSelectWordState`, `SentenceSelectWords`, `RepetitionService`, `ProfileData`, `PlayerDataMerge`, `GameInstaller`, `DesignViewsBuilder.Screens.cs`.
- **Chang packages and assets:** `Packages/manifest.json` gets the SDK and Myth Army git URLs; `GamesCatalog.asset`, `GamesHostConfig.asset`, a remote Addressables group `Games`, the UI blur shader, `MinigameRoot` and new views in `Game.unity`; Penpot: five-tab `TabBar`, the Games screen and card, the question panel, and a "Myth Army" page for the game's screens.
- **New repos** (public, created by the agent on 2026-12-04, local checkouts `~/Git/ChangGamesSdk` and `~/Git/MythArmy`): `DeMoZ/ChangGamesSdk`, `DeMoZ/MythArmy`; consumed by HTTPS git URLs.
- **Localization:** new `Games.*`, `Question.*` and `Lobby.Tab.Games` keys for Chang's `Lobby` sheet; the `MythArmy.*` keys go to Myth Army's own `MythArmy` sheet, downloaded into the MythArmy package (rows listed in tasks.md §20; CSVs are not edited by hand).
- **Performance:** up to ~3,000 bodies plus 600 projectiles drawn in three draw calls into a render texture; the blur costs one snapshot per shown question.
- **Saves:** `ProfileData.Games` (one slot per game) and `ProfileData.Entitlements`; no migration (no production users).
- **Build size:** the game's code is in the app build; its art downloads on first open.
