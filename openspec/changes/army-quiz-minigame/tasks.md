# Tasks

The work runs in three repos. Every section says its repo. **Order:** §0 (bootstrap) → §1 (SDK, tag `v0.1.0`) → Chang host §2–§9 and MythArmy §10–§18 can run in parallel (both need only the SDK; MythArmy's sheet rows 20.2 are downloaded before its tag in 18.4) → MythArmy tag `v0.1.0` → Chang integration §19 → Chang's `Lobby` rows 20.1 → wrap-up §21.

- **Chang** paths are from `Assets/Project/Scripts/` unless they start with `Assets/`, `Packages/`, `Docs/` or `Tools/`. Namespace `Chang`; host rules in `Chang.Games`.
- **SDK** paths are from the `ChangGamesSdk` repo root; namespace `KruChaang.Games`.
- **MythArmy** paths are from `Packages/com.kruchaang.mytharmy/` unless they start with `Assets/`, `Tools/` or `Docs/`; namespace `MythArmy`.
- Follow design.md for names, numbers and rules; no code comments or XML docs. Unit tiers 1–8: Guard, Archer, Twin Blades, Spear Thrower, Net Caster, Blowgun Hunter, War Drummer, Rocketeer.
- EditMode tests: **Window → General → Test Runner → EditMode → Run All**, or with the Editor closed `/Applications/Unity/Hub/Editor/6000.3.12f1/Unity.app/Contents/MacOS/Unity -batchmode -projectPath <project path> -runTests -testPlatform EditMode -testResults <scratchpad>/editmode.xml -logFile -` (never `-nographics`).
- Local checkouts: `~/Git/Chang`, `~/Git/ChangGamesSdk`, `~/Git/MythArmy`. Both new repos are public and consumed by HTTPS git URLs.
- After §0, the SDK and MythArmy sections (§1; §10–§18 and 20.2) are copied into each repo's own OpenSpec change and ticked **there**; task 21.1 ticks them here at the end.

## 0. Bootstrap — agent unless marked Roman, before any other section

- [x] 0.1 Create the public GitHub repos `DeMoZ/ChangGamesSdk` and `DeMoZ/MythArmy` with `gh repo create` (done by the agent on 2026-12-04; both empty)
- [x] 0.2 Roman (`main` is protected for agents): give each repo its first commit on `main` with a `README.md` (the agent prepares the README and shows the command blocks); verify `gh repo view` shows `main` as the default branch for both
- [x] 0.3 Clone both repos to `~/Git/ChangGamesSdk` and `~/Git/MythArmy`; verify `git ls-remote https://github.com/DeMoZ/ChangGamesSdk.git` and `git ls-remote https://github.com/DeMoZ/MythArmy.git` list `main`
- [x] 0.4 On a branch of MythArmy, create the Unity project in batch mode with Editor `6000.3.12f1` (never `-nographics`): `/Applications/Unity/Hub/Editor/6000.3.12f1/Unity.app/Contents/MacOS/Unity -batchmode -quit -createProject <scratchpad>/MythArmyNew -logFile -`, then move its `Assets/`, `Packages/` and `ProjectSettings/` into `~/Git/MythArmy` (Built-in Render Pipeline is the default; set Editor Settings → Default Behaviour Mode to 2D); add a Unity `.gitignore` and commit; verify a second batch run (`-batchmode -quit -projectPath ~/Git/MythArmy -logFile -`) opens it with no compile errors in the log
- [x] 0.5 In each new repo run `openspec init --tools none` on a branch and create the first change from this plan: `ChangGamesSdk` → change `games-sdk-v0` with `specs/games-sdk/spec.md`, design Part B and tasks §1; `MythArmy` → change `myth-army-mvp` with `specs/myth-army/spec.md`, design Part C (plus A5's preset list and A7's localization rules for reference) and tasks §10–§18 and 20.2; verify `openspec validate --strict` passes in both repos

## 1. SDK — repo ChangGamesSdk

- [ ] 1.1 Add `package.json` (`com.kruchaang.games.sdk`, `0.1.0`, Unity `6000.3`, dependency `com.unity.ugui` `2.0.0`), `README.md` (what the SDK is, how to consume it by git URL with a tag, how to run a game with the fake host), `CHANGELOG.md`; verify a scratch Unity project resolves the package from a local `file:` path
- [ ] 1.2 Add `Runtime/KruChaang.Games.Sdk.asmdef` and the contract types of design Part B: `SdkInfo`, `MinigameDefinition`, `IMinigame`, `IGameHost`, `IPlayerContext`, `IGameSave`, `GameSaveSlot`, `IQuestionService`, `IQuestionSession`, `QuestionPreset` (+ `QuestionKind`, `PromptMode`), `QuestionAvailability` (+ state enum), `AnswerResult`, `IEntitlements`, `ProductInfo` (with `NeedsSignIn`), `PurchaseResult` (with `NeedsSignIn`), `IGameLocalization`, `LocalizationTable`, `IGameAudio`, `IGameTheme`; `MinigameDefinition` has `TextAsset Localization` and no SDK version field; `GameSaveSlot.MergeRank` is `long`; `IGameHost` has `RequestSignIn()`; verify it compiles with no dependency other than UnityEngine and TMP
- [ ] 1.3 Add `Testing/KruChaang.Games.Sdk.Testing.asmdef` (`defineConstraints` `UNITY_EDITOR || KRUCHAANG_GAMES_FAKE_HOST`) with `MemoryGameSave` (`Load()` never returns null: an empty slot when nothing is stored), `FakePlayerContext` (settable `IsGuest`), `FakeEntitlements` (`Grant`, `Revoke`, `CanPurchase`, `PriceText`, purchase result to return; `NeedsSignIn` and `PurchaseResult.NeedsSignIn` while the player context is a guest), `FakeLocalization` (optional `LocalizationTable` + language name; table text, else the fallback; `SetLanguage`, `RaiseChanged()`), `FakeAudio`, `FakeTheme` (TMP default font, neutral colors); verify it compiles
- [ ] 1.4 Add `FakeQuestionService` + `FakeQuestionSession` to Testing: `GetAvailability` from a settable table (default Available), `Open` returns null for a preset that is not available, otherwise builds a small uGUI panel at runtime inside the area (preset described in text, "Right", "Wrong", "Close" buttons) and raises `Answered` / `Closed`; `AnswerNext(bool)` and `CloseFromTest()` for tests; after a "Right" the panel shows the next fake question at once; verify in a scratch scene that the buttons raise the events
- [ ] 1.5 Add `FakeGameHost : IGameHost` composing the fakes, with `ExitRequested` and `SignInRequested` events (`RequestSignIn()` for a guest makes the player context signed in, raises `SignInRequested` and ends the game like `RequestExit`; for a signed-in player it does nothing), and `LaunchedGame` helper `Launch(IMinigame, RectTransform)`; verify it compiles
- [ ] 1.6 Add `Tests/Editor/KruChaang.Games.Sdk.Tests.asmdef` (references Runtime and Testing, NUnit) with tests: `MemoryGameSave` round trip of version, merge rank and text; `FakeEntitlements` grant/revoke raises `Changed` and `Has` follows; `FakeQuestionSession` raises one `Answered(true)` for `AnswerNext(true)` and one `Closed` for `CloseFromTest`; `FakeGameHost.RequestExit` raises `ExitRequested`; for a guest `FakeEntitlements` reports `NeedsSignIn` and `Purchase` returns `NeedsSignIn`, and `RequestSignIn` raises `SignInRequested`, clears the guest flag and ends the game, and does nothing for a signed-in player; `MemoryGameSave.Load()` on an empty save returns an empty slot, not null; `FakeQuestionService.Open` returns null for a preset set to not available; `LocalizationTable` reads a quoted field with a comma, quotes and a line break, returns the Russian text, falls back to English for a missing column or an empty cell, and reports a missing key; run them from a scratch project with `"testables": ["com.kruchaang.games.sdk"]`; verify all pass
- [ ] 1.7 Open a PR, merge (owner), tag `v0.1.0` on `main` (owner); verify `https://github.com/DeMoZ/ChangGamesSdk.git#v0.1.0` resolves in a scratch project

## 2. Chang — SDK dependency and test assemblies

- [x] 2.1 Add `"com.kruchaang.games.sdk": "https://github.com/DeMoZ/ChangGamesSdk.git#v0.1.0"` to `Packages/manifest.json`; verify Unity resolves it, compiles, and the game still enters Play mode
- [x] 2.2 Create `Game/Games/Core/Chang.Games.Core.asmdef` (name `Chang.Games.Core`, rootNamespace `Chang.Games`, references `KruChaang.Games.Sdk`, autoReferenced true) and `Assets/Project/Tests/EditMode/Chang.Games.Tests.asmdef` (includePlatforms `Editor`, defineConstraints `UNITY_INCLUDE_TESTS`, references `Chang.Games.Core`, `KruChaang.Games.Sdk`, `UnityEngine.TestRunner`, `UnityEditor.TestRunner`, overrideReferences true, precompiledReferences `nunit.framework.dll`, autoReferenced false) with one trivial passing test; verify the Test Runner lists and passes it; delete the trivial test when 3.1 lands

## 3. Chang — host rules (plain C#, tested)

- [x] 3.1 Add `Game/Games/Core/PresetRules.cs`: `Validate(QuestionPreset) → bool` (design A5 ranges), `RequiredContent(QuestionPreset) → (needsWords, minSentenceWords)`, `SelectHiddenIndices(IReadOnlyList<int> displayIndices, int count)`; write `PresetRulesTests`: SelectWord with 2, 4, 6 options valid and 1 or 7 invalid; BuildSentence with 0 or 5 places invalid, 1–4 valid, extra 0–6 valid and 7 invalid; required content for both kinds; hidden indices for `[7,5,0,4]` count 2 → `{2,3}`, ties keep the earlier position, count ≥ length → all; verify all pass
- [x] 3.2 Add `Game/Games/Core/GameSlotMerge.cs` (`Pick(GameSaveSlot account, GameSaveSlot guest)`, `MergeAll(IDictionary account, IDictionary guest)` per game id); write `GameSlotMergeTests`: higher merge rank wins, tie → account, null guest → account, null account → guest, a game only in the guest is added, a game only in the account stays; verify all pass
- [x] 3.3 Add `Game/Games/Core/EntitlementRecord.cs` and `EntitlementMerge.cs` (`Union(account, guest)` by product id, the earlier `GrantedAtUtc` kept); write `EntitlementMergeTests`: union of disjoint lists, duplicates collapse to one, null lists; verify all pass

## 4. Chang — shared lesson code

- [x] 4.1 Add `int HiddenWordsCount` and `int ExtraMixWordsCount` to `SentenceSelectWords` (`Game/Core/Questions.cs`, 0 = lesson rules); verify it compiles
- [x] 4.2 Add `Services/SentenceQuestionPreparer.cs` (DI, bound in `GameInstaller`) and move `InitSentenceQuest`, `InitSentence`, `AddAlternativeMixWords`, `GetSectionWordKeys` there unchanged as `Prepare(SentenceSelectWords quest)`; `PagesState.PreloadContentAsync` calls it; verify in Play mode that a Learn sentence lesson and a Repetition lesson hide words by mark, fill the mix at mark ≥ 5, apply the Gender and Replaceable words, and look and log exactly as before
- [x] 4.3 Add the forced mode to `Prepare` (design A5): with `HiddenWordsCount > 0` hide the words at `PresetRules.SelectHiddenIndices`, skip `AddAlternativeMixWords`, add `ExtraMixWordsCount` wrong words (played words of the sentence words' sections first, then other played words; never a sentence key, never a sentence word's `LearnWord`; shuffled); verify with a temporary Editor menu item on a played 4-word sentence that `3, 2` gives 3 empty places and 5 mix words, none spelled like a visible sentence word; remove the temporary code
- [x] 4.4 Add `Game/Core/SentenceAnswerChecker.cs` (static `Check(IReadOnlyList<Word> compare, IReadOnlyList<Word> display, out List<WordResult> wrongWords)`, moved from `SentenceSelectWordState.GetResult`) and call it from `GetResult`; verify in Play mode that a right sentence, a wrong order and a same-spelling word give the same results and logs as before
- [x] 4.5 Add to `RepetitionService`: `HasPlayedWords()`, `HasPlayedSentences(int minWords)`, and `int minWords = 0` on `GetSentencesRepetition` and `GetSentencesCandidates` (filter by `SentenceWords.Count`, skip keys missing in `GameBus.Sentences`); verify the Repeat tab buttons and counters behave as before
- [x] 4.6 Update `Docs/learning-logic.md` (game answers are logged like lesson answers without a hint, no demonstrations in games, presets override the mark presentation, the two new `SentenceSelectWords` fields, the shared preparer and checker); verify the page reads correctly on GitHub

## 5. Chang — saves and entitlements

- [x] 5.1 Add `[JsonProperty] public Dictionary<string, GameSaveSlot> Games { get; set; } = new();` and `[JsonProperty] public List<EntitlementRecord> Entitlements { get; set; } = new();` to `Profile/ProfileData.cs`; verify in the Editor that `Assets/Project/EditorCheckSaveLoad.asset` shows both after a save and that a profile saved before this change loads with empty values
- [x] 5.2 In `Profile/PlayerDataMerge.MergeProfile` call `GameSlotMerge.MergeAll` and `EntitlementMerge.Union`; verify by a guest → existing account sign-in in the Editor that a higher-rank guest slot and a guest-only entitlement end up in the account
- [x] 5.3 Add `Game/Games/GamesHostConfig.cs` (`ScriptableObject`, `[CreateAssetMenu(menuName = "Chang/Games Host Config")]`: `CorrectFeedbackSeconds 0.5`, `SaveIntervalSeconds 10`, `Products` with `mytharmy.full`, NonConsumable, dev price text `175 THB` — the intended web price) and `Game/Games/GamesCatalog.cs` (`List<MinigameDefinition> Games`, `List<MinigameDefinition> DevGames`); create both assets in `Assets/Project/Resources/`; bind with `FromScriptableObjectResource` in `GameInstaller`; verify the inspector shows the defaults
- [x] 5.4 Add `Game/Games/GameSaveService.cs` (`IGameSave` for one game id over `ProfileData.Games`; `Store` marks dirty; a debounced `ProfileService.SaveProfileDataAsync` at most once per `SaveIntervalSeconds`; `Flush` saves now; `Tick(float)` driven by the host); verify in Play mode with a temporary menu item that two `Store` calls within 10 s cause one save, and `Flush` saves at once; remove the temporary code
- [x] 5.5 Add `Game/Games/Purchases/IPurchaseProvider.cs`, `DevPurchaseProvider.cs` (grants at once, price text from the config), `UnavailablePurchaseProvider.cs` (`IsAvailable = false`, `NotAvailable`), and `EntitlementService.cs` (`IEntitlements` over `ProfileData.Entitlements`, `Source = "dev"`, `Changed` event, saves the profile after a grant; price text always from the provider; for a guest `NeedsSignIn = true` and `Purchase` returns `NeedsSignIn` without calling the provider, design A6); bind the provider by `#if UNITY_EDITOR || DEVELOPMENT_BUILD`; add Editor menu items **Chang → Games → Grant mytharmy.full** / **Revoke mytharmy.full**; verify in Play mode that a signed-in player's purchase grants and raises `Changed`, a guest's purchase returns `NeedsSignIn` and grants nothing, the menu items work for a guest too, revoke removes it, and in a release-define test build `GetProduct` reports `CanPurchase = false`
- [x] 5.6 Update `Docs/save-and-auth.md` (`ProfileData.Games` and `Entitlements`, merge rules, one slot for all learn languages, the debounced save, an unlock counts on every platform, sign-in before buying and `RequestSignIn` from a game, the dev unlock and why real purchases are a follow-up); verify the page reads correctly

## 6. Chang — question service and compact panel

- [ ] 6.1 Add `Game/Games/Questions/QuestionPresetBuilder.cs` (`TryBuild(QuestionPreset, string excludeKey, out IQuestion question, out string key)`, design A5) and bind it; verify with a temporary log in Play mode: LearnWord / 4 builds a `QuestSelectWord` with 3 mix keys, Translation / 6 with 5 mix keys in the reverse direction, BuildSentence 4 places / 3 extra a `SentenceSelectWords` of ≥ 4 words with 4 empty places and 7 mix words, and `excludeKey` gives another key when there are two candidates; remove the log
- [ ] 6.2 Add `Game/Games/Questions/QuestionPanelView.cs` (header kind text, `PlayStopButton`, close button, prompt, options content + `ToggleGroup`, translation text, display and mix contents, Check button, feedback bar `DesignStates` Correct / Wrong with the answer text and Continue, loading state, blur `RawImage` + scrim; `DesignStates` Word / Sentence; `Place(RectTransform area)` fits the panel to the area; plain-data `Show…` / `Hide` methods); verify it compiles
- [ ] 6.3 Add `Game/Games/Questions/QuestionSession.cs` (`IQuestionSession`) with the Select Word flow (design A5 steps 1–2: loading state, a new `PagesContentProvider`, prompt by `Prompt`, transliteration by `ShowTransliteration`, options, auto-play of the sound, one selected option enables Check); verify in Play mode with a temporary button that LearnWord / Translation / SoundOnly presets show the right prompt, option count and sound; remove the button
- [ ] 6.4 Add the Build Sentence flow to `QuestionSession` (display sequence with empty places, chips to the first empty place and back, Check with no empty place, translation by `ShowTranslation`, sentence sound via `PagesSoundController.PlaySoundsAsync`); verify presets 2/0, 3/2 and 4/4 sound-only show 2/3/4 places and 2/5/8 chips, the last without translation
- [ ] 6.5 Implement Check, next and close (design A5 steps 3–5): result, logs, `SaveProgressAsync`, `Answered` raised at Check; correct → right state for `CorrectFeedbackSeconds` while the next question is built and preloaded, then shown without a tap; wrong → feedback with the right answer and Continue → next question; the last key excluded; close ✕ and `Close()` → `Closed`, nothing counted before Check; the provider disposed on every question change and on close; verify in Play mode that a right and a wrong answer change the word mark like a lesson (`EditorCheckSaveLoad.asset`), that a correct answer goes straight to the next question, and that closing before Check changes no log
- [ ] 6.6 Add `Assets/Project/UI/Shaders/UIBlur.shader` (built-in RP, 5-tap Gaussian, horizontal/vertical by a property), its material in `Assets/Project/Resources/`, and `Game/Games/Questions/BlurSnapshot.cs` (end-of-frame `ScreenCapture.CaptureScreenshotIntoRenderTexture`, ×4 downsample, two blits, `uvRect` cropped to the area and flipped when `SystemInfo.graphicsUVStartsAtTop`, refreshed per shown question, textures released on close, scrim only on failure); verify in the Editor that the area behind the panel is blurred and the Profiler shows no per-frame cost while the panel stays open
- [ ] 6.7 Add `Game/Games/Questions/QuestionService.cs` (`IQuestionService`: `GetAvailability` from `PresetRules` + `RepetitionService`, `Open` returns null and shows nothing when `GetAvailability` is not `Available`, otherwise creates a `QuestionSession` on the shared `QuestionPanelView`; one open session at a time — opening a new one closes the old) and bind it; verify it compiles

## 7. Chang — host shell, Games tab and game loading

- [ ] 7.1 Append `Minigame` to `StateType` (`Game/FSM/FSMEnums.cs`) and `Games` to `MainTabType` (`ProjectEnums.cs`); verify it compiles and the existing tabs still open
- [ ] 7.2 Add `Game/Games/GameLocalization.cs` (the game's `MinigameDefinition.Localization` parsed once with `LocalizationTable`; current `LocalizationService` language, else English, else the fallback; `Changed` on language switch), `GameAudio.cs`, `GameTheme.cs` (fonts and five colors from the design-system tokens), `PlayerContext.cs` (`IsGuest` from the auth state) (design A7); verify it compiles
- [ ] 7.3 Add `Game/Games/ChangGameHost.cs` (`IGameHost` over the services of §5–§7, one `GameSaveService` per running game id, `RequestExit` and `RequestSignIn` events for the host controller; `RequestSignIn` does nothing for a signed-in player; for a guest the host ends the game and does not relaunch it; `IGameSave.Load()` never returns null) and bind it; verify it compiles
- [ ] 7.4 Add `Game/Games/MinigameHostController.cs` (design A3: loading popup with progress, `DownloadDependenciesAsync` + `InstantiateAsync` under `MinigameRoot`, `Launch`, `SetPaused` on pause/focus, `End` + `Flush` + close an open session + release on exit, `Games.LoadFailed` on failure, save `Tick` each frame) and `Game/FSM/GameFSMStates/MinigameState.cs` registered in `GameFSM`; verify it compiles
- [ ] 7.5 Add `Game/MainTabs/GamesScreen/GamesController.cs`, `GamesView.cs`, `GameCardItem.cs` (design A3: cards from `GamesCatalog.Games` plus `DevGames` in the Editor and development builds; title and description from each definition's localization table with its fallbacks; Available / Locked with `Games.Card.NeedsLesson`; no SDK version check) and bind the controller; verify it compiles
- [ ] 7.6 Wire the tab: `MainUiView` (`gamesToggle`, `EnableToggleType`, `ShowTab`, `ShowSelectedTab` → `"Games"`), `LobbyController.Init(onExitState, onMinigame)` with `GamesController` in `OnToggleSelectedAsync`, `LobbyState` returns `StateType.Minigame` with the game id, coming back reopens the Games tab, and coming back from `RequestSignIn` opens the Profile tab with the guest upgrade card (design A3); verify it compiles (the views are wired in 8.5)

## 8. Chang — Penpot, views and scene

- [ ] 8.1 In Penpot (MCP; if it does not connect, the REST `update-file` route with a named snapshot first): fifth tab `Tab / Games` with `icon / games` in `TabBar`, variant `TabBar/Games`, all five variants with five tabs; export previews of the five variants to the scratchpad; verify by the previews
- [ ] 8.2 In Penpot: screen `Games · List` (title, list with a sample card) and component `GameCard` (Available, Locked; icon, title, description, reason); library colors and fonts only; verify by an exported preview
- [ ] 8.3 In Penpot: components `QuestionPanel` (Word, Sentence) and `QuestionFeedbackBar` (Correct, Wrong) using `OptionCard` and `WordChip` instances (a smaller size variant if needed), shown in a sample screen over a blurred-looking half; verify by exported previews that 6 options, and 8 chips with 4 places, fit half of a 375×667 screen without scrolling; list all preview paths in the task report for the PR
- [ ] 8.4 Run **Chang → Design System → Download and Import from Penpot**; in `DesignViewsBuilder.Screens.cs` add the fifth tab (`Tab("Games", "Lobby.Tab.Games")`, state `"Games"`, label width / 5, `gamesToggle`) and hide `Chang DS / TabBar / Games` like the other tab screens; add `Editor/DesignSystem/DesignViewsBuilder.Games.cs` with `BuildGames()` (`Views/GamesView.prefab`) and `BuildQuestionPanel()` (`Views/QuestionPanelView.prefab`) called from `BuildAll`; run **Build Views**; verify the prefabs exist, the lobby shows five tabs, and a second Build Views run changes nothing
- [ ] 8.5 Put `GamesView` into the `MainUI` tabs, add `MinigameRoot` (full-screen `RectTransform` on its own canvas, above the lobby, below popups) and `QuestionPanelView` (on a canvas above `MinigameRoot`) to `Game.unity`, add the `[SerializeField]` references to `GameInstaller` and bind them; verify Play mode shows the Games tab with an empty list and no errors
- [ ] 8.6 Update `Docs/ui-design-system.md` (five tabs, Games screen and card, question panel components and states, the blur backdrop); verify the page reads correctly

## 9. Chang — host check with a dev sample game

- [ ] 9.1 Add `Assets/Project/Dev/SampleMinigame/` (Editor and development builds only, in `DevGames`): a `MinigameDefinition`, an entry prefab with `SampleMinigame : IMinigame` (a top half with a moving square and an answer counter, a bottom area, buttons for the 8 Myth Army presets, Buy `mytharmy.full`, Sign in (shown while `NeedsSignIn`, calls `RequestSignIn`), Store/Flush a counter in the save slot, Back; a small localization CSV with two keys) and an Addressables entry in a local `DevGames` group; verify it compiles and shows as a card in the Editor
- [ ] 9.2 Play the sample in the Editor against the host scenarios of `specs/games-host/spec.md` (tab bar, nothing learned yet, open with progress, the square keeps moving while a question is open, all 8 presets ask the right question, correct → next question without a tap, wrong → right answer + Continue, close before Check, game-side close, availability reasons with and without long sentences, guest purchase → `NeedsSignIn` → Sign in → guest upgrade card → signed-in purchase, dev purchase and Editor revoke, card and game texts from the game's table and a language switch, save slot across a restart of Play mode and a learn-language switch, guest merge, Back to the Games tab, app pause); verify every scenario and add a fix task for each failure

## 10. MythArmy — repo setup

- [ ] 10.1 In the MythArmy project: portrait reference resolution 1080×2160, WebGL/Android/iOS targets added, IL2CPP, color space and quality as in Chang; `Packages/manifest.json` with the SDK git URL `https://github.com/DeMoZ/ChangGamesSdk.git#v0.1.0`, `com.unity.ugui`, `com.unity.test-framework`, `com.unity.addressables`; verify it compiles
- [ ] 10.2 Create the embedded package `Packages/com.kruchaang.mytharmy/` (`package.json` `0.1.0`, Unity `6000.3`, dependency `com.kruchaang.games.sdk` `0.1.0`) with `Runtime/Core/MythArmy.Core.asmdef` (no references), `Runtime/Game/MythArmy.Game.asmdef` (Core, SDK), `Editor/MythArmy.Editor.asmdef`, `Tests/Editor/MythArmy.Core.Tests.asmdef` and `MythArmy.Game.Tests.asmdef` (Game, SDK, SDK Testing, NUnit), and `"testables"` for the package in the project manifest; one trivial test per test assembly; verify the Test Runner passes them, then delete them when real tests land
- [ ] 10.3 Copy the balance script to `Tools/Balance/myth_sim.js` (from `openspec/changes/army-quiz-minigame/tools/myth_sim.js` in Chang, the version that produced design C5) with a short `Tools/Balance/README.md` (how to run each mode); verify `node Tools/Balance/myth_sim.js idle` prints wave 1 cleared in ~30 s
- [ ] 10.4 Add `Docs/README.md` (what the repo is, how it runs standalone, how Chang consumes it, tags) and `Docs/architecture.md` (assemblies, ECS world and systems, renderer, run/meta, SDK use); verify the pages read correctly

## 11. MythArmy — settings, stats, horde, map

- [ ] 11.1 Add `Runtime/Core/Settings.cs` with `[Serializable]` `BattleSettings`, `UnitSettings`, `EnemySettings`, `WaveSettings`, `MetaSettings`, `MapSettings` (`Vector2[] Points`) and `AttackProfile` (pierce, splash radius, max targets, slow, poison, aura) holding every field of design C3, C5–C7 as public fields (0 = no effect); verify it compiles
- [ ] 11.2 Add `Runtime/Game/MythArmyConfig.cs` (`ScriptableObject`) with static `Default…()` for battle, units, enemies, waves, meta, maps (A, B, C) and the 8 tier `QuestionPreset`s of design C8, used as field initializers; create `Content/MythArmyConfig.asset`; verify the inspector shows 8 units, 5 enemies, 8 presets, 3 maps and the defaults
- [ ] 11.3 Add `Runtime/Core/Stats.cs` (unit stats from level and rank, enemy stats from wave, design C5); write `StatsTests`: level 0 → rate 0; level 1 → base values; level 5 rate by formula, damage/HP unchanged; level 10 → 1 star, × 1.5; level 25 → 2 stars, × 2.0; rate stops at `MaxRate`; rank 2 → damage and HP × 1.5625; enemy HP, damage and rate for waves 1 and 4; verify all pass
- [ ] 11.4 Add `Runtime/Core/Horde.cs` (`Build(enemies, wave settings, wave)`: interleave by weight, groups, boss last every `BossEvery`); write `HordeTests` on the defaults: waves 1–2 only wisps; the body total is `BaseCount + CountPerWave × (n − 1)` (+1 on boss waves); groups never exceed the bodies left; wave 3 has Krasue, wave 8 Pret; waves 5 and 10 end with the Yak, wave 4 has none; same input → same sequence; verify all pass
- [ ] 11.5 Add `Runtime/Core/LaneMap.cs` (`PointAt(t)`, `DirectionAt(t)`, t clamped); write `LaneMapTests`: ends, the corner of an equal L, the first segment's direction, the three default maps start at y = 1 and end at (0.5, 0.08); verify all pass

## 12. MythArmy — ECS battle world and systems

Battle tests use small settings built in the test (one unit kind, one enemy kind, round numbers) unless a task says "defaults".

- [ ] 12.1 Add `Runtime/Core/BodyStore.cs` (struct-of-arrays sized to a cap, `Add`, swap-`Remove`, `Count`, ids from a shared counter) and `KindTable.cs`; write tests: add up to the cap, `Add` beyond the cap fails, swap-remove keeps every other body's data, ids never repeat; verify all pass
- [ ] 12.2 Add `Runtime/Core/BattleWorld.cs` (stores, kind table, `BaseHp`, `Result`, `Wave`, `EnemiesLeft`, `TotalUnitsPerSecond`, event ring buffer, constructor from settings + wave + unit levels + ranks) and `Step(float frameDeltaTime)` with the fixed-step accumulator capped at `MaxStepsPerFrame × FixedStep`; tests: a new world has no bodies, full base HP, `EnemiesLeft` = the horde total; `Step(60f)` advances at most 0.25 s; many small steps equal one large one up to the cap; verify all pass
- [ ] 12.3 Add `SpawnSystem` (design C3 step 1); tests: 10 s at 4/s → exactly 40 Guards; locked tiers spawn nothing; `MaxUnits` and `MaxUnitsPerKind` hold and spawning resumes after a death; a wisp group adds 3 bodies at once and never breaks `MaxEnemies`; spawned enemy bodies equal the horde total; verify all pass
- [ ] 12.4 Add `OrderSystem` (sorted index arrays by insertion sort) and `EngageSystem`; tests: after random-order spawns the indices are sorted (enemies descending, units ascending); a body out of range is not engaged; a ranged unit (range 18) is engaged with an enemy 15 away while the enemy is not; verify all pass
- [ ] 12.5 Add `AttackSystem` for single hits with cooldowns and target spread, and `DamageSystem` (pending damage, simultaneous deaths, `Death` events); tests: one melee unit vs one enemy with known numbers → the expected side dies at the expected step; two bodies that kill each other on the same step both disappear; 20 Guards engaged with 20 wisps in reach hit more than one wisp in one round; the target index is the same for the same ids (deterministic); verify all pass
- [ ] 12.6 Add `MoveSystem` (blocking, units leave at 0, enemies reach the base) and `ResultSystem`; tests: a lone enemy reaches the base after `LaneLength / Speed` s (±1 step) and lowers `BaseHp` by its base damage; a unit never passes the front enemy; a ranged unit stops at its range while a melee unit walks to contact; a lone unit disappears at 0; `Fell` at base HP 0 (clamped); `Cleared` when the horde is empty and no enemy lives; nothing changes after a result; verify all pass
- [ ] 12.7 Add pierce, area (`SplashRadius`, `MaxTargets`, nearest first) and slow to `AttackSystem`; tests: pierce hits the target and the next one only when in range; an area hits every enemy within the radius of the target up to `MaxTargets`; a slowed enemy covers half the distance per second until the slow ends, a new hit refreshes it; the Yak's area hit damages up to 10 units; verify all pass
- [ ] 12.8 Add `EffectSystem` (poison, regeneration, timers) and armor with `MinHit`; tests: a poisoned enemy loses `PoisonDps × PoisonSeconds` (±1 step) with no other hit; a hit of 3 on armor 4 removes `MinHit`; poison on an armored enemy is not reduced; Phi Pop regenerates only while not poisoned and never above max; the stronger poison dps is kept; verify all pass
- [ ] 12.9 Add the aura (drummers do not attack); tests: a Guard within 15 of a drummer deals × 1.4, out of range × 1.0; two drummers do not stack; a drummer alone never damages; verify all pass
- [ ] 12.10 Add `ApplyAnswer(bool)`, `SetUnit(tier, level, rank)` and the `Attack` / `BossKilled` events; tests: correct heals up to max; wrong damages and at 20 HP gives `Fell` at once; no effect after a result; a new level changes the rate at once and only the next spawns' stats; level 0 → 1 starts spawning; one `Attack` event per ranged attack; `BossKilled` when a Yak dies; verify all pass
- [ ] 12.11 Write `DeterminismTests` (two worlds, same inputs, 60 s → equal ids, positions, HP) and `BalanceSmokeTests` on the defaults: wave 1 with only the Guard at level 1 is `Cleared` within 120 s; wave 10 with every unit at level 10 is `Cleared`; wave 10 with only the Guard at level 1 is `Fell`; a world at full caps runs 10 s with no GC allocation after the first step (`GC.GetAllocatedBytesForCurrentThread`); verify all pass (if a smoke test fails, tune the defaults, re-run the balance script and record the change in `Docs/balance.md`)

## 13. MythArmy — run, permanent progress, achievements, save

- [ ] 13.1 Add `Runtime/Core/RunState.cs` and `MetaState.cs` (design C6 fields) with `RunRules`: `Upgrade(tier)`, `LevelSum`, `IsCapped(cap, unlocked)`, `PointsFor(run, meta settings)`, `StartOver(run, meta)` (adds points, `LifetimePoints`, `Restarts`, resets the run); write tests: defaults (wave 1, Guard 1, others 0); points for (W 25, L 99) = 174, (W 4, L 6) = 11, (W 0, L 0) = 0; start over resets the run and keeps ranks and points; capped at a sum of 100 unless unlocked; verify all pass
- [ ] 13.2 Add `MetaRules`: `RankCost(rank)`, `CanBuy`, `BuyRank(meta, tier)` (max 20); tests: costs 10, 15, 20; buying with too few points fails and changes nothing; rank 20 cannot be bought; a buy lowers points and raises only that tier; verify all pass
- [ ] 13.3 Add `Runtime/Core/Achievements.cs` (the 12 ids and points of design C6, `Evaluate(run, meta, event)` returning newly granted ids, each once); tests: each achievement is granted by its trigger exactly once and adds its points; `streak_20` resets on a wrong answer; `full_army` needs all 8 unlocked in the same run; verify all pass
- [ ] 13.4 Add `Runtime/Core/MythArmySave.cs` (run + meta, `Version 1`, `ToJson`/`FromJson` with `JsonUtility`, `MergeRank = LifetimePoints × 1000 + LevelSum`, a missing or broken text → a new save); tests: round trip keeps every field; an empty text gives defaults; merge rank grows with lifetime points; verify all pass

## 14. MythArmy — renderer

- [ ] 14.1 Add `Runtime/Shaders/MythArmyBatch.shader` (Built-in RP, unlit, one atlas texture, vertex color, alpha blend) and its material in `Content/`; verify it compiles for WebGL, Android and iOS in the shader inspector
- [ ] 14.2 Add `Runtime/Game/Rendering/QuadBatch.cs` (preallocated vertex and index arrays for N quads, `Begin`, `Add(position, size, uvRect, color)`, `Upload(Mesh)` via `SetVertexBufferData` with no bounds recalculation); write an EditMode test that 3,600 quads fill and upload without GC allocation after the first frame; verify it passes
- [ ] 14.3 Add `Runtime/Game/Rendering/BattleRenderer.cs` (`IBattleRenderer`: render texture sized to the field rect, `CommandBuffer` with clear + 3 `DrawMesh`; road mesh rebuilt on map change; bodies with map position, sideways offset from the id hash, slow/poison tint, walk bob; y-bucket order; projectiles from `Attack` events (cap 600) and puffs from `Death` events (cap 300)); verify in `DevScene` with a scripted battle that bodies follow the road, ranged units shoot visible projectiles, deaths puff, and the Profiler shows 3 draw calls for the field and no per-frame GC
- [ ] 14.4 Add `Assets/Benchmarks/StressScene.unity` with a world forced to full caps and an on-screen frame-time readout (simulation ms, mesh fill ms); verify it runs in the Editor and record the numbers in `Docs/architecture.md`

## 15. MythArmy — game layer

- [ ] 15.1 Add `Runtime/Game/RunController.cs` (plain C#: owns the world, the save, row states from `RunRules` + `IQuestionService.GetAvailability`, `OnAnswer` → upgrade, heal/damage, achievements, `Store`; cap → close the session and raise `PaywallRequested` once; `Entitlements.Changed` removes the cap; wave cleared → next wave after the banner; fell → close the session and raise `Fell`; `StartOver`, `BuyRank`, `Flush` rules of design C6–C7); verify it compiles
- [ ] 15.2 Write `RunControllerTests` with `FakeGameHost`: a correct fake answer on tier 2 raises its level and heals; a wrong one damages; a locked row's reason follows availability; at a level sum of 99 a correct answer reaches 100, closes the session and requests the paywall once; capped rows open the paywall; granting `mytharmy.full` removes the cap and answers go past 100; `CanPurchase = false` reports "coming soon"; a guest's unlock flushes the slot and calls `RequestSignIn` without a purchase; start over adds the points and resets the run; fell closes an open session; every answer stores the slot; verify all pass
- [ ] 15.3 Add the views in `Runtime/Game/Views/`: `RunScreenView` (header, field `RawImage`, base HP bar, Army list, banner), `UnitRowView` (icon, level badge, names, task line, `★ N`, progress bar, units/s, damage, rank pips, Answer / lock / reason), `FellPanelView`, `PaywallPanelView`, `StartOverConfirmView`, `CampView` (ranks with cost and Upgrade, achievements list), `ToastView`; fonts and colors from `IGameTheme`; texts from `IGameLocalization` with English fallbacks; verify it compiles
- [ ] 15.4 Add `Runtime/Game/MythArmyGame.cs` (`IMinigame` on the entry prefab: `Launch` builds `RunController` and views, ticks with `Time.unscaledDeltaTime`, `SetPaused` stops ticking, `End` flushes and disposes; Back → `RequestExit`; an Answer button opens `IQuestionService.Open(preset, armyArea)` only for an available row and treats a null session as nothing opened), `Content/MythArmyEntry.prefab` and `Content/MythArmyDefinition.asset` (id `myth-army`, keys `MythArmy.Title` / `MythArmy.Card.Description` with fallbacks, `Localization` = `Content/Localization/MythArmy.csv`, icon, `EntryAddress` `MythArmy/Entry`, `RequiresPlayedWords` true; SDK compatibility comes from the `com.kruchaang.games.sdk` dependency version in `package.json`, not from a field); verify it compiles
- [ ] 15.5 Add `Assets/Dev/DevScene.unity` + `DevBootstrap.cs` (creates `FakeGameHost` with `FakeLocalization` over `MythArmy.csv`, instantiates the entry prefab, a dev panel to grant/revoke the unlock, toggle `CanPurchase`, toggle guest, pick the language, set availability per preset and reset the save); verify the game plays standalone: answer with the fake panel, units grow, waves advance, the cap shows the paywall, a guest gets Sign in to unlock, the unlock removes the cap, start over gives points, ranks can be bought
- [ ] 15.6 Add `Editor/MythArmyLocalizationSettings.cs` + `.asset` (spreadsheet id, sheet name `MythArmy`) and `Editor/LocalizationDownloader.cs` with the menu **MythArmy → Localization → Download Sheet** (downloads the sheet's CSV export into `Content/Localization/MythArmy.csv`, overwrites it, reimports; an error dialog and no change on a failed download); create an empty `MythArmy.csv` with only the header row until the sheet exists; verify the menu downloads the sheet once Roman has created it (20.2) and the file has the `Key,English,Russian,…` header

## 16. MythArmy — art

- [ ] 16.1 Write `Docs/art-style.md` (top-down, cartoony, bold outlines, team rims, readable at 16–24 px, no guts, no blood, no splatter, no corpses, death = puff or fading wisp, no religious objects, Thai old-soldier clothes without insignia); verify the page reads correctly
- [ ] 16.2 Draw the 8 unit sprites top-down (design C8) as SVG into `Content/Art/Units/` and import at 64 px; verify each reads at 16–24 px in a phone-size Game view and melee and ranged units are told apart by silhouette
- [ ] 16.3 Draw the 5 enemies, the school hut, the bamboo-grove gate, the road tiles and props, 5 projectiles (32 px), the puff, a star, rank pips and the game icon into `Content/Art/`; verify each reads at its size and nothing looks bloody
- [ ] 16.4 Pack everything into one atlas (`Editor` atlas packer writing `Content/MythArmyAtlas.png` + a rect table asset) used by the renderer; verify the renderer shows every kind with the right sprite

## 17. MythArmy — Penpot screens and prefabs

- [ ] 17.1 In Chang's Penpot file, page "Myth Army": screens `Myth Army · Run` (header, field placeholder, base HP bar, Army list with 8 rows), `Myth Army · Run — Question` (the host panel over the Army area), `Myth Army · Fell`, `Myth Army · Paywall` (unlock, coming soon, start over, keep fighting), `Myth Army · Start over`, `Myth Army · Camp`; components `MythArmy/UnitRow` (Available, Locked, Capped) and `MythArmy/Toast`; library colors and fonts only, nothing like the reference game; verify by exported previews listed in the task report
- [ ] 17.2 Build the prefabs of 15.3 by hand to match the previews (portrait, 375 px phone and desktop column), wire them into `MythArmyEntry.prefab`; verify in `DevScene` on 375×667 and a wide window that the field, the HP bar and three rows are visible, the rest scrolls, and nothing overlaps

## 18. MythArmy — checks and release v0.1.0

- [ ] 18.1 Play `DevScene` against every scenario of `specs/myth-army/spec.md` that does not need Chang (first entry, wave 1 without answers, texts from the downloaded CSV, mechanics visible, spawn and spread, waves and maps, fell and retry, tiers and availability with the fake table, answering while the battle runs, cap and paywall, guest unlock leads to sign-in, unlock, coming soon, start over points, camp ranks, achievements toasts, save across Play mode restarts, Back); verify every scenario and add a fix task for each failure
- [ ] 18.2 Local WebGL development build of the MythArmy project with `StressScene` and `DevScene`, with the scripting define `KRUCHAANG_GAMES_FAKE_HOST` added in Player Settings (otherwise the SDK Testing assembly and `FakeGameHost` do not compile into a player build): on a mid-range phone and a desktop browser record simulation and fill ms at full caps, check no long frames and that hiding the tab for a minute does not fast-forward; tune caps in `MythArmyConfig.asset` if the budget of design C3 is not met; verify and record the numbers in `Docs/architecture.md`
- [ ] 18.3 Play waves 1–15 with the defaults and tune `MythArmyConfig.asset` so wave 1 needs no answers and each later wave needs a few correct answers; re-run `Tools/Balance/myth_sim.js` with the final numbers and write `Docs/balance.md` (formulas, defaults, the run results of design C5 updated); verify the EditMode tests still pass
- [ ] 18.4 Check that `Content/Localization/MythArmy.csv` is freshly downloaded (20.2); open a PR, merge (owner), tag `v0.1.0` on `main` (owner); verify `https://github.com/DeMoZ/MythArmy.git?path=Packages/com.kruchaang.mytharmy#v0.1.0` resolves in a scratch project together with the SDK URL

## 19. Chang — Myth Army integration

- [ ] 19.1 Add `"com.kruchaang.mytharmy": "https://github.com/DeMoZ/MythArmy.git?path=Packages/com.kruchaang.mytharmy#v0.1.0"` to `Packages/manifest.json`; verify Unity resolves it with the SDK and compiles
- [ ] 19.2 Add a remote Addressables group `Games` (CCD, like the content groups) with `MythArmyEntry.prefab` (address `MythArmy/Entry`) and its dependencies from the package; add `MythArmyDefinition.asset` to `GamesCatalog.Games`; add an Editor check that every catalog entry's `EntryAddress` exists in an Addressables group; verify the check passes and **Build → New Build** of Addressables includes the group
- [ ] 19.3 Editor playthrough in Chang against the Chang-side scenarios of `specs/myth-army/spec.md` and `specs/games-host/spec.md` (fresh guest: card locked → play one lesson → card available; first open with progress; Guard right/wrong with real words; tier 4–8 with real sentences; long-sentence reason; correct → next question at once; close and switch rows; level cap → paywall → as a guest Sign in to unlock → guest upgrade card → sign in → reopen the game, progress kept → dev purchase → cap removed; Editor grant on another account; start over; save across an Editor restart and a learn-language switch; guest merge keeps progress and the unlock; Back to the Games tab); verify every scenario and add a fix task for each failure
- [ ] 19.4 Local WebGL build (**Chang/Build/WebGL Development**): on 375×667 and desktop the run screen and the open question panel fit; the battle at full caps keeps ~60 fps on desktop and no long frames; the blur shows (or the scrim); the first open downloads the `Games` group with progress; hiding the tab does not fast-forward; in a non-development build the unlock shows "coming soon"; verify and record the numbers in the PR
- [ ] 19.5 Deploy to `dev.kruchaang.win` and then `staging.kruchaang.win` (Roman runs the wrangler commands) and check on a real phone (and in the Telegram Mini App if it is set up): Games tab, first open, a word and a sentence question while the battle runs, an upgrade saved across a reload, a cleared wave, "coming soon" on the unlock; verify before promoting to production
- [ ] 19.6 Write `Docs/games.md` (design A9) and its row in `Docs/README.md`; update `Docs/architecture.md` (`MinigameState`, Games tab, bindings, the game packages, the `.asmdef` exception), `Docs/content-pipeline.md` and `Docs/build-and-deploy.md` (the `Games` group, rebuilding content with a game tag bump, local `file:` override for development), `Docs/glossary.md` (Games tab, minigame, SDK, host, preset, save slot, entitlement, Myth Army, wave, run, rank), `Docs/known-issues.md` (tests exist for the host rules); verify the pages read correctly and the Mermaid diagrams render on GitHub
- [ ] 19.7 Add `Docs/decisions/0002-minigames-as-packages.md` from the template (design A1 options and the first `.asmdef`s) and its row in `Docs/decisions/README.md`; verify the table links work

## 20. Localization — rows for the owner (never edit CSVs by hand)

- [ ] 20.1 Chang (`Lobby` sheet): give Roman these host rows (Key, English, Russian; other columns empty) and do not edit `Assets/Resources/Localization/*.csv`; reuse the existing `Lesson.Check` and `Lesson.Continue` for the panel buttons; verify that before the download every text shows its English fallback, and after Roman's Download Sheets the Russian UI shows the Russian texts. Host rows:
  - `Lobby.Tab.Games` — Games — Игры
  - `Games.Title` — Games — Игры
  - `Games.Card.NeedsLesson` — Play a lesson first — Сначала пройди урок
  - `Games.Loading` — Loading the game… — Загружаем игру…
  - `Games.LoadFailed` — Could not load the game. Try again later — Не удалось загрузить игру. Попробуй позже
  - `Games.Store.ComingSoon` — Coming soon — Скоро
  - `Games.Store.Unlocked` — Unlocked! — Открыто!
  - `Games.Store.Failed` — The purchase did not go through — Покупка не прошла
  - `Question.Loading` — Loading… — Загрузка…
  - `Question.Correct` — Right! — Верно!
  - `Question.Wrong` — Not quite — Не совсем
  - `Question.Kind.TranslateWord` — Translate the word — Переведи слово
  - `Question.Kind.FindThai` — Find the Thai word — Найди тайское слово
  - `Question.Kind.ListenChoose` — Listen and choose — Послушай и выбери
  - `Question.Kind.PlaceWords` — Place {0} words — Вставь слова: {0}
  - `Question.Kind.ListenPlace` — Listen and place {0} words — Послушай и вставь слова: {0}
  - `Question.Needs.Words` — Learn some words first — Сначала выучи слова
  - `Question.Needs.Sentences` — Learn sentences of {0}+ words — Изучи предложения от {0} слов
- [ ] 20.2 MythArmy (repo MythArmy, its own `MythArmy` sheet, before 18.4): Roman creates the sheet `MythArmy` with the columns of Chang's sheets (`Key,English,Russian,German,…` in the same order), shared "anyone with the link can view", and gives the spreadsheet id for `MythArmyLocalizationSettings.asset` (15.6); give Roman these rows (Key, English, Russian; other columns empty); none of them goes to Chang's sheets; after Roman adds them, run **MythArmy → Localization → Download Sheet** and commit `Content/Localization/MythArmy.csv` (never edited by hand); verify `DevScene` shows the English fallbacks before the download and the Russian texts after it with Russian picked, and inside Chang (19.3) the card and the game show the Russian texts in the Russian UI:
  - `MythArmy.Title` — Myth Army — Армия мифов
  - `MythArmy.Card.Description` — Answer questions, grow your army — Отвечай на вопросы, расти армию
  - `MythArmy.Wave` — Wave {0} — Волна {0}
  - `MythArmy.EnemiesLeft` — {0} left — Осталось {0}
  - `MythArmy.Army` — Army — Армия
  - `MythArmy.UnitsPerSecond` — {0} units/s — {0} в сек.
  - `MythArmy.Damage` — Dmg {0} — Урон {0}
  - `MythArmy.UnitLevel` — Lv. {0} — Ур. {0}
  - `MythArmy.Button.Answer` — Answer — Ответить
  - `MythArmy.Task.T1` — Translate the word — Переведи слово
  - `MythArmy.Task.T2` — Find the Thai word — Найди тайское слово
  - `MythArmy.Task.T3` — Listen and choose — Послушай и выбери
  - `MythArmy.Task.T4` — Place 2 words — Вставь 2 слова
  - `MythArmy.Task.T5` — Place 3 words — Вставь 3 слова
  - `MythArmy.Task.T6` — 3 words, Thai script only — 3 слова, только тайское письмо
  - `MythArmy.Task.T7` — 4 words, Thai script only — 4 слова, только тайское письмо
  - `MythArmy.Task.T8` — Listen and place 4 words — Послушай и вставь 4 слова
  - `MythArmy.Locked.PreviousLevel` — Reach level {0} with the {1} — Подними «{1}» до уровня {0}
  - `MythArmy.Locked.Cap` — Unlock the full version to grow further — Открой полную версию, чтобы расти дальше
  - `MythArmy.WaveCleared` — Wave {0} cleared! — Волна {0} пройдена!
  - `MythArmy.Fell.Title` — The school fell — Школа пала
  - `MythArmy.Fell.Retry` — Try again — Ещё раз
  - `MythArmy.StartOver` — Start over — Начать заново
  - `MythArmy.StartOver.Points` — Start over (+{0} points) — Начать заново (+{0} очков)
  - `MythArmy.StartOver.Confirm` — Start a new run? Your units go back to the start; you get {0} points and keep all ranks. — Начать новый забег? Отряды вернутся к началу; ты получишь {0} очков и сохранишь все ранги.
  - `MythArmy.Paywall.Title` — Your army reached 100 levels — Твоя армия достигла 100 уровней
  - `MythArmy.Paywall.Text` — Unlock the full version once to grow without a limit, or start over and come back stronger. — Открой полную версию один раз, чтобы расти без ограничений, или начни заново и вернись сильнее.
  - `MythArmy.Paywall.Unlock` — Unlock forever — {0} — Открыть навсегда — {0}
  - `MythArmy.Paywall.ComingSoon` — Coming soon — Скоро
  - `MythArmy.Paywall.SignIn` — Sign in to unlock — {0} — Войди, чтобы открыть — {0}
  - `MythArmy.Paywall.SignInHint` — The purchase is kept on your account on every device — Покупка сохранится в аккаунте на всех устройствах
  - `MythArmy.Paywall.Keep` — Keep fighting — Сражаться дальше
  - `MythArmy.Unlocked` — Full version unlocked! — Полная версия открыта!
  - `MythArmy.Camp.Title` — Camp — Лагерь
  - `MythArmy.Camp.Points` — {0} points — Очки: {0}
  - `MythArmy.Camp.Rank` — Rank {0} — Ранг {0}
  - `MythArmy.Camp.Upgrade` — Upgrade ({0}) — Улучшить ({0})
  - `MythArmy.Camp.Max` — Max — Макс.
  - `MythArmy.Achievements` — Achievements — Достижения
  - `MythArmy.Achievement.Toast` — {0}: +{1} points — {0}: +{1} очков
  - `MythArmy.Ach.wave_1` — First wave — Первая волна
  - `MythArmy.Ach.wave_10` — Ten waves — Десять волн
  - `MythArmy.Ach.wave_25` — Wave 25 — Волна 25
  - `MythArmy.Ach.wave_50` — Wave 50 — Волна 50
  - `MythArmy.Ach.first_boss` — Yak defeated — Як повержен
  - `MythArmy.Ach.first_star` — First star — Первая звезда
  - `MythArmy.Ach.full_army` — Full army — Вся армия
  - `MythArmy.Ach.streak_20` — 20 in a row — 20 подряд
  - `MythArmy.Ach.answers_100` — 100 right answers — 100 верных ответов
  - `MythArmy.Ach.answers_500` — 500 right answers — 500 верных ответов
  - `MythArmy.Ach.sentences_50` — 50 sentences — 50 предложений
  - `MythArmy.Ach.first_restart` — A new beginning — Новое начало
  - `MythArmy.Unit.Guard` — Guard — Страж
  - `MythArmy.Unit.Archer` — Archer — Лучник
  - `MythArmy.Unit.TwinBlades` — Twin Blades — Два меча
  - `MythArmy.Unit.SpearThrower` — Spear Thrower — Метатель копья
  - `MythArmy.Unit.NetCaster` — Net Caster — Ловец с сетью
  - `MythArmy.Unit.BlowgunHunter` — Blowgun Hunter — Охотник с трубкой
  - `MythArmy.Unit.WarDrummer` — War Drummer — Барабанщик
  - `MythArmy.Unit.Rocketeer` — Rocketeer — Ракетчик

## 21. Wrap-up

- [ ] 21.1 When `games-sdk-v0` (ChangGamesSdk) and `myth-army-mvp` (MythArmy) are archived in their repos, tick §1, §10–§18 and 20.2 here
- [ ] 21.2 Delete `specs/games-sdk/` and `specs/myth-army/` from this change (they live in their repos now) and run `openspec validate army-quiz-minigame --strict`; verify only `specs/games-host/` is left
- [ ] 21.3 Reference the GitHub issue (proposal.md "Issue:") in the PRs of all three repos and in `Docs/games.md`; open the Chang PR from `army-quiz-minigame` (merging into `main` is Roman's step); after it is merged, `/opsx:archive`, creating `openspec/specs/games-host/spec.md`
