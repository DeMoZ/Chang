# Design

This change is split across three repositories. Each part says where it lives:

- **Part A — Chang (this repo): the host.** Games tab, game catalog and loading, the SDK host implementation (save slot, question service with the compact question panel, entitlements with a dev unlock, localization, audio, theme), and Myth Army as a package dependency. Spec: `specs/games-host/spec.md`.
- **Part B — `DeMoZ/ChangGamesSdk`: the minigame SDK.** A small UPM package with the contract between the host and a game, plus a fake host for standalone development. Spec: `specs/games-sdk/spec.md`.
- **Part C — `DeMoZ/MythArmy`: the game.** Its own Unity project and UPM package: data-oriented battle (custom ECS), batched rendering, units, enemies, waves, run and permanent progression, achievements, paywall UI. Spec: `specs/myth-army/spec.md`.

Parts B and C are planned here because their repos were empty when this plan was written (both created public on GitHub on 2026-12-04, cloned to `~/Git/ChangGamesSdk` and `~/Git/MythArmy`). At bootstrap (tasks.md §0) each repo gets its own OpenSpec, seeded with its part of this plan; from then on that repo's change is where its tasks are ticked. Before this change is archived in Chang, `specs/games-sdk/` and `specs/myth-army/` are deleted from it (they live on in their repos), so Chang's `openspec/specs/` only gets `games-host`.

## Context

See proposal.md for the why. What exists and shapes the approach (paths from `Assets/Project/Scripts/`):

- **Engine and rendering.** Unity `6000.3.12f1` (`ProjectSettings/ProjectVersion.txt`). **Built-in Render Pipeline** (`m_CustomRenderPipeline: {fileID: 0}` in `GraphicsSettings.asset` and every quality level). uGUI with Screen Space – Overlay canvases. WebGL: IL2CPP, `webGLThreadsSupport: 0` (no threads), memory growth on. No Entities, Burst, Collections or Mathematics package in `Packages/manifest.json`.
- **Packages and modules today.** UPM git dependencies are already used (`com.cysharp.unitask`, Tri-Inspector); `ChangExternal` and `DMZ.Legacy.LoginScreen` are git submodules under `Assets/`. Everything of the app is in `Assembly-CSharp`; there is no `.asmdef`; `com.unity.test-framework` 1.6.0 is installed.
- **Flow.** `Game/FSM/GameFSM.cs` has `LobbyState` and `PagesState` (`StateType` in `Game/FSM/FSMEnums.cs`), created with `new` and injected with `DiContainer.Inject`. `LobbyState.Enter` reloads stored data behind a loading popup. `LobbyController` remembers the current tab (`MainTabType`).
- **Tabs.** `MainTabType` (`ProjectEnums.cs`: `None, Vocabulary, Sentences, Repetition, Profile`); `MainUiView` has one `TabToggle` per tab and a `DesignStates` look per tab (`TabBar` variants). The tab bar is built by `Editor/DesignSystem/DesignViewsBuilder.Screens.cs` from the Penpot component `TabBar/Words` (4 tabs, label width = bar width / 4).
- **Question pages.** `PagesState` runs a `Lesson` through `PagesFSM` with full-screen pages (`SelectWordView`, `SentenceSelectWordView`) and `GameOverlayController` (Check, Continue, Return, Hint). It inserts a Demonstration page for words with no log or mark < 1, writes logs (`ProfileService.AddVocabularyLog` / `AddSentenceLog`, `needIncrement = !hint`), and saves with `SaveProgressAsync` after every answer.
- **Sentence preparation** is private in `PagesState` (`InitSentenceQuest`, `InitSentence`, `AddAlternativeMixWords`, `GetSectionWordKeys`); the sentence check is `SentenceSelectWordState.GetResult`. Content: 29 Thai sentences with 2 (1), 3 (10), 4 (14), 5 (3) and 6 (1) words.
- **Presentation by mark.** `WordHelper.GetQuestInTranslation(mark)` and `GetShowPhonetics(mark < 7)`.
- **Content.** `PagesContentProvider.PreloadWordsContentAsync` loads word images and sounds through Addressables (Unity CCD); `PagesSoundController` plays clips. `RepetitionService` picks due content; `RepetitionLessonBuilder` builds Select Word questions with mix words.
- **Saves.** `Profile/ProfileData.cs` is saved by `ProfileService.SaveProfileDataAsync` to PlayerPrefs and Unity Cloud Save; `Profile/PlayerDataMerge.MergeProfile` merges a guest profile into an account. Google sign-in on WebGL and Android exists (#126), with a popup flow on the web.
- **UI.** Controller + View (`Docs/architecture.md`), views are prefab variants of Penpot screens built by `Editor/DesignSystem/DesignViewsBuilder*.cs`. Configs are ScriptableObjects in `Assets/Project/Resources` bound with `FromScriptableObjectResource`.
- **Platforms.** WebGL (main; Cloudflare Pages), Android, iOS, Telegram (the WebGL build as a Mini App). No store purchases exist anywhere yet.

## Goals / Non-Goals

**Goals:**
- Minigames are developed in their own repos and Unity projects, run standalone with a fake host, and plug into Chang as packages that read the player's account data through a small contract.
- One minigame, Myth Army, whose battle never pauses for a question and shows thousands of bodies smoothly on WebGL on a mid phone.
- Questions follow the lesson exercises (same check, same logs and marks), asked by the host in a compact panel.
- A roguelite loop: run progress from answers, permanent progress from restarts and achievements, a 100-level free cap with a one-time unlock.
- Deterministic, plain C# cores (battle, run/meta, host rules) covered by EditMode tests.

**Non-Goals:**
- Runtime code download or hot-update of games (see A1). A new game version ships with a Chang app build.
- Real payment providers (follow-up, see A6); an in-game currency; ads.
- A design-system builder shared with games: the game builds its own prefabs from the shared Penpot designs.
- Balance perfection: numbers live in the game's config asset and are tuned by playing.

---

## Part A — Chang: the host

### A1. Separate projects: options and choice

The constraint: IL2CPP (all four platforms, WebGL included) compiles all C# ahead of time into the player, so code cannot be loaded at runtime from a downloaded file. A game's code must be in Chang's build; only its assets can be downloaded later.

| Option | How | Verdict |
|---|---|---|
| **A. UPM package per game + SDK package** | Each game is its own repo with its own Unity project; the game code and assets are an embedded package in it (`Packages/com.kruchaang.mytharmy`). Chang lists it in `Packages/manifest.json` as a git URL with a tag. A small SDK package holds the contract; Chang implements it, the game consumes it, a fake host runs the game standalone. Game assets go into a remote Addressables group of Chang. | **Chosen** |
| B. Git submodule under `Assets/` | Like `DMZ.Legacy.LoginScreen`. | Weaker boundaries (no package version, the game folder can be edited inside Chang by mistake), no `package.json` dependencies; no gain over A. |
| C. Runtime code loading (HybridCLR, ILRuntime, Lua) | Download game code as data and interpret or patch IL2CPP. | Third-party patching of IL2CPP on four platforms, App Store review risk for downloaded code, a second debugging world. Not worth it for games that ship with app releases anyway. |
| D. Separate builds (an iframe on the web, a separate app on mobile) | Each game is its own player. | No shared account or questions on mobile, two downloads of the engine on the web, no Android/iOS story. |

Why A: it is the standard Unity way to share code between projects; asmdefs enforce that the game only sees the SDK, never `Assembly-CSharp`; tags give versions; the game project stays small and fast to iterate; Chang's build compiles the code with IL2CPP like any package. During development Chang can point the dependency at a local checkout (`"file:../../MythArmy/Packages/com.kruchaang.mytharmy"`), never committed.

**Repos and packages:**

| Repo | Content | Package | Consumed by |
|---|---|---|---|
| `DeMoZ/ChangGamesSdk` | the package at the repo root, no Unity project; own `openspec/` | `com.kruchaang.games.sdk` (namespace `KruChaang.Games`) | Chang and every game, git URL `https://github.com/DeMoZ/ChangGamesSdk.git#v0.1.0` |
| `DeMoZ/MythArmy` | Unity project + embedded package; own `openspec/` | `com.kruchaang.mytharmy` (namespace `MythArmy`) | Chang, `https://github.com/DeMoZ/MythArmy.git?path=Packages/com.kruchaang.mytharmy#v0.1.0` |
| `DeMoZ/Chang` | the host | — | — |

Both repos are **public**, so the HTTPS git URLs resolve on any machine (CI included) without SSH keys. A `package.json` cannot declare git dependencies, so every consuming project lists the SDK git URL in its own `Packages/manifest.json`; the game's `package.json` names `com.kruchaang.games.sdk` with the same version, which the project-level entry satisfies. The SDK has no dependencies beyond `com.unity.ugui` (for `TMP_FontAsset` in the theme), so no UniTask in the contract: callbacks and events only.

**Assets.** Game code is in the main build; the game's prefabs, sprites, atlas and config are added by Chang to a remote Addressables group `Games` (assets inside an immutable package can be addressable entries of the host's group) and are downloaded the first time the game is opened. The small `MinigameDefinition` assets (id, texts, icon, entry address) are referenced by Chang's `GamesCatalog` in `Resources`. A new game version means: bump the tag in Chang's manifest, rebuild the Addressables content and the app together (bundles serialize the game's script layouts).

### A2. Host architecture

New folder `Game/Games/` (Assembly-CSharp unless said otherwise):

| File | What |
|---|---|
| `GamesCatalog.cs` | `ScriptableObject` in `Assets/Project/Resources/GamesCatalog.asset`: `List<MinigameDefinition> Games` |
| `GamesHostConfig.cs` | `ScriptableObject` in `Resources`: `CorrectFeedbackSeconds 0.5`, `SaveIntervalSeconds 10`, `Products` (id, type NonConsumable, dev price text) — first product `mytharmy.full`, `175 THB` (the intended web price) |
| `MainTabs/GamesScreen/GamesController.cs`, `GamesView.cs`, `GameCardItem.cs` | the Games tab (A3) |
| `FSM/GameFSMStates/MinigameState.cs` | `StateType.Minigame` (appended); runs `MinigameHostController` |
| `MinigameHostController.cs` | loads, launches, pauses and ends a game (A3) |
| `ChangGameHost.cs` | `IGameHost`: composes the services below; `RequestExit()`, `RequestSignIn()` |
| `GameSaveService.cs` | `IGameSave` over `ProfileData.Games` (A4) |
| `Questions/QuestionService.cs`, `QuestionSession.cs`, `QuestionPanelView.cs`, `QuestionPresetBuilder.cs`, `BlurSnapshot.cs` | `IQuestionService` and the compact panel (A5) |
| `Purchases/EntitlementService.cs`, `IPurchaseProvider.cs`, `DevPurchaseProvider.cs`, `UnavailablePurchaseProvider.cs` | `IEntitlements` (A6) |
| `GameLocalization.cs`, `GameAudio.cs`, `GameTheme.cs`, `PlayerContext.cs` | thin adapters: the game's own localization table read in the language of `LocalizationService` (A7), the app's audio, the design-system fonts and colors, the profile and sign-in state |
| `Core/Chang.Games.Core.asmdef` + `PresetRules.cs`, `GameSlotMerge.cs`, `EntitlementMerge.cs` | plain C# rules with EditMode tests (A8); references `KruChaang.Games.Sdk` only |

`GameInstaller` binds `GamesCatalog`, `GamesHostConfig` (`FromScriptableObjectResource`), `SentenceQuestionPreparer`, `QuestionPresetBuilder`, `QuestionService`, `EntitlementService` (with the provider chosen in A6), `GameSaveService`, `ChangGameHost`, `MinigameHostController`, `GamesController` and the `GamesView` / `QuestionPanelView` / `MinigameRoot` scene references.

### A3. Games tab, loading and leaving a game

```mermaid
stateDiagram-v2
    Lobby --> Minigame: tap a game card (Games tab)
    Minigame --> Lobby: game calls RequestExit / load failed
    state Minigame {
        Loading --> Running: entry prefab loaded, Launch(host, root)
        Running --> Paused: app paused / tab hidden
        Paused --> Running
        Running --> Ending: RequestExit
    }
```

- `MainTabType.Games` appended; tab order on screen: Words, Sentences, Repeat, Games, Profile. `MainUiView` gets `gamesToggle` and the `"Games"` cases; `LobbyController.Init(onExitState, onMinigame)` adds `GamesController` to `OnToggleSelectedAsync`; `LobbyState` returns `StateType.Minigame` with the chosen game id.
- `GamesController` fills a `ScrollRect` with one `GameCardItem` per catalog entry: icon, title, description (from the definition's localization table, A7, with the definition's fallback texts). States: Available; Locked with a reason — `Games.Card.NeedsLesson` when `RequiresPlayedWords` and `RepetitionService.HasPlayedWords()` is false. There is no SDK version check at runtime: Chang compiles exactly one SDK version, and a game package that needs another one does not resolve or compile (Part B, Versioning).
- `MinigameHostController.Enter(gameId)`: shows the loading popup with progress, `Addressables.DownloadDependenciesAsync(entryAddress)` then `InstantiateAsync` under `MinigameRoot` (a full-screen `RectTransform` on its own canvas in `Game.unity`, above the lobby, below popups), gets the `IMinigame` component, calls `Launch(host, root)`. A failed download shows `Games.LoadFailed` and returns to the Games tab.
- `ChangGameHost.RequestExit()` → `IMinigame.End()`, `IGameSave.Flush()`, release the instance and handle, any open question session closed → `StateType.Lobby` on the Games tab.
- `ChangGameHost.RequestSignIn()` (only for a guest; does nothing for a signed-in player) → the same exit steps, then `StateType.Lobby` on the **Profile** tab with the guest upgrade card open (**Continue with Google** / **Save my progress**, `Docs/save-and-auth.md`). Linking keeps the player id; switching to an existing account reboots and merges the guest data (the game slot by `MergeRank`, entitlements as a union, A4/A6). The game is not relaunched by the host: the player opens it again from the Games tab.
- `MinigameState` forwards `OnApplicationPause` / `OnApplicationFocus` to `IMinigame.SetPaused` and flushes the save on pause.
- Penpot: `TabBar` gets a fifth tab `Tab / Games` (`icon / games`) and variant `TabBar/Games`; the builder adds `Tab("Games", "Lobby.Tab.Games")` and divides the label width by 5. Screen `Games · List` and component `GameCard` (Available, Locked).

### A4. Save slot per game

- `ProfileData` gets `[JsonProperty] public Dictionary<string, GameSaveSlot> Games { get; set; } = new();` — one slot per game id, per player, shared by all learn languages, saved locally and to Cloud Save with the profile. `GameSaveSlot` (SDK type) = `int Version`, `long MergeRank`, `string Json`.
- `GameSaveService` (`IGameSave` for the running game): `Load()` returns the slot or an empty one, never null; `Store(slot)` keeps it in memory and marks it dirty; the host saves the profile at most once per `SaveIntervalSeconds` while dirty, and always on `Flush()`, on exit and on app pause. The game decides when a change matters (it calls `Store` after every answer and `Flush` after a restart or purchase).
- Merge (`GameSlotMerge.Pick(account, guest)` in `PlayerDataMerge.MergeProfile`): per game id, the slot with the higher `MergeRank` wins; account on a tie or when the guest has none. The host never parses `Json`.
- No migration (no production users); a profile without `Games` gets an empty dictionary.

### A5. Question service and the compact panel (host side)

**Why the panel lives in the host.** It needs Chang's content (words, sentences, sounds through Addressables), the learning rules (repetition picking, logs, marks, sentence preparation and check) and Chang's design-system items (`Items/OptionToggle`, `ChipToggle`, `PlayStopButton`). The game only says *what kind* of question it wants (a `QuestionPreset`) and *where* (a `RectTransform`), and listens to answers. This keeps all learning code in Chang and lets a second game reuse it.

**API** (SDK, Part B): `IQuestionService.GetAvailability(preset)` and `IQuestionService.Open(preset, area) → IQuestionSession` (`Answered(AnswerResult)`, `Closed`, `IsOpen`, `Close()`). `Open` returns null and shows no panel when `GetAvailability(preset)` is not `Available`; the game checks availability first and treats null as "nothing opened".

**Supported presets** (`PresetRules.Validate`): `Kind` SelectWord with `Prompt` LearnWord / Translation / SoundOnly and `Options` 2–6; BuildSentence with `WordsToPlace` 1–4, `ExtraWords` 0–6, `ShowTransliteration`, `ShowTranslation`. Anything else → `Unsupported`. Availability: SelectWord needs a played word (`NeedsPlayedWords`); BuildSentence needs a played sentence with at least `WordsToPlace` words (`NeedsPlayedSentences`, `MinWords`).

**Difficulty levers** (what presets can express; the game picks the values):

| Lever | Effect | MVP |
|---|---|---|
| Number of options | 4 → 6 options: fewer lucky guesses | yes |
| Direction | Thai → translation is easier than translation → Thai | yes |
| Audio-only prompt | listening only | yes |
| Transliteration off | must read Thai script | yes |
| Words to place | 1–4 places, never more than the sentence has | yes (18 sentences have ≥ 4 words) |
| Extra wrong words | 0–6 distractors among the chips | yes |
| Translation hidden | sentence by ear | yes |
| Picture | — | never in the compact panel |
| Time bonus, older/weaker marks, typing, tones, script matching | — | future |

**Panel layout** (`QuestionPanelView`, placed over the game's `area`): header row with the question kind text, sound button and close ✕; body: Select Word = prompt + options in a 2-column grid; Build Sentence = translation line (hidden when `ShowTranslation` is false) + the display sequence + choice chips; footer: Check, then the feedback bar (`Correct` / `Wrong` with the right answer as Thai + translation) with Continue on a wrong answer. No picture, no Hint button.

**Flow** (`QuestionSession`):
1. `Open`: the panel appears in the area with a loading state; `QuestionPresetBuilder.TryBuild(preset, excludeKey, out question)`; a new `PagesContentProvider` preloads its words (no popup); then the question shows and its sound plays once (on SoundOnly the sound is the whole prompt).
2. Select Word: tap an option (one at a time) to enable Check. Build Sentence: a chip goes into the first empty place, a placed chip goes back; Check is enabled with no empty place.
3. Check: result (option key == correct key, or `SentenceAnswerChecker.Check`); logs as a lesson without a hint; `SaveProgressAsync`; `Answered(isCorrect)` is raised at once, so the game reacts at Check.
4. **Correct:** the right state shows for `CorrectFeedbackSeconds` (0.5 s) while the next question of the same preset is built and preloaded, then the next question replaces it — no Continue tap. **Wrong:** the feedback bar with the right answer and Continue; Continue shows the next question of the same preset. The just-asked key is excluded when another candidate exists.
5. Close ✕ at any time closes the session: before Check nothing is counted; after Check the answer already counted. `IQuestionSession.Close()` from the game does the same (for example when its battle is lost). On close the question's `PagesContentProvider` is disposed and the blur textures released.

**Blur.** On open, one snapshot of the screen at the end of the frame (`ScreenCapture.CaptureScreenshotIntoRenderTexture`), downsampled ×4, two passes of `Assets/Project/UI/Shaders/UIBlur.shader` (5-tap Gaussian, material in `Resources`), shown in a `RawImage` under the panel cropped to the area (`uvRect`, flipped when `SystemInfo.graphicsUVStartsAtTop`), with a scrim on top. The snapshot is refreshed when a new question is shown. If the capture fails, only the scrim is shown.

**`QuestionPresetBuilder`** (deps `RepetitionService`, `RepetitionLessonBuilder`, `SentenceQuestionPreparer`, `GameBus`): candidates from `GetVocabularyRepetition()` / `GetSentencesRepetition(null, preset.WordsToPlace)`; the first candidate whose key is not `excludeKey`; `RepetitionLessonBuilder.Build([candidate])`; SelectWord keeps `Options − 1` mix keys and sets direction and transliteration from `Prompt` / `ShowTransliteration`; BuildSentence sets `HiddenWordsCount = WordsToPlace`, `ExtraMixWordsCount = ExtraWords`, then `SentenceQuestionPreparer.Prepare`. The preset overrides the mark-based presentation; the marks change as usual. No demonstration page.

**Shared lesson code (no behaviour change for lessons):**
- `Services/SentenceQuestionPreparer.cs`: `PagesState.InitSentenceQuest`, `InitSentence`, `AddAlternativeMixWords`, `GetSectionWordKeys` move here unchanged as `Prepare(SentenceSelectWords quest)`; `PagesState` calls it. New fields in `SentenceSelectWords`: `HiddenWordsCount`, `ExtraMixWordsCount` (0 = lesson rules). With `HiddenWordsCount > 0`: hide the words at `PresetRules.SelectHiddenIndices(displayIndices, count)` (the N lowest `DisplayIndex`, ties by position), skip `AddAlternativeMixWords`, add `ExtraMixWordsCount` wrong words (played words of the sentence words' sections first, then other played words; never a sentence key, never a word whose `LearnWord` equals a sentence word's; shuffled).
- `Game/Core/SentenceAnswerChecker.cs`: the comparison of `SentenceSelectWordState.GetResult`, which calls it.
- Logging repeats the `ProfileService` calls of `PagesState` (word: `AddVocabularyLog(key, isCorrect, true)`; sentence: `AddVocabularyLog(key, false, true)` per wrong word, then `AddSentenceLog(key, isCorrect, true)`), then `SaveProgressAsync`.
- `RepetitionService`: `HasPlayedWords()`, `HasPlayedSentences(int minWords)`, optional `minWords` on `GetSentencesRepetition` / `GetSentencesCandidates`.

### A6. Entitlements and purchases

- `IEntitlements` (SDK): `Has(productId)`, `GetProduct(productId) → ProductInfo { Id, CanPurchase, NeedsSignIn, PriceText }`, `Purchase(productId, onDone(PurchaseResult))`, `event Changed(productId)`.
- `EntitlementService`: records in `ProfileData.Entitlements` (`List<EntitlementRecord>`: `ProductId`, `Source` (`dev` now; store names later), `GrantedAtUtc`), saved with the profile to the account (local + Cloud Save), so an unlock follows the account to every device and **counts on every platform**, whichever store sold it (owner decision). Guest → account merge: union of records (`EntitlementMerge.Union`). Products come from `GamesHostConfig.Products`.
- **Sign-in before buying** (owner decision): `EntitlementService` checks `IPlayerContext.IsGuest` before the provider. For a guest `GetProduct` sets `NeedsSignIn = true` and `Purchase` returns `PurchaseResult.NeedsSignIn` at once, with no provider call, for every provider (the dev one too). The game then calls `IGameHost.RequestSignIn()` (A3). The Editor grant/revoke menu items work for guests too (testing only).
- **Price**: `PriceText` always comes from the provider: the store's own localized price on the real providers, the config text on the dev provider. 175 THB is the intended web price; the store prices are chosen in the purchase follow-ups, leaning to the lowest price point of each store (App Store and Google Play tiers, a Stars amount on Telegram).
- `IPurchaseProvider`: `bool IsAvailable`, `string GetPriceText(productId)`, `void Purchase(productId, Action<PurchaseResult>)`. Bound by build: Editor and development builds → `DevPurchaseProvider` (grants at once, `Source = dev`, shows the config price text); release builds → `UnavailablePurchaseProvider` (`CanPurchase = false`; the game shows "coming soon"). A debug menu item **Chang → Games → Grant / Revoke mytharmy.full** in the Editor.
- **Decision: real payment providers go to follow-up changes**, not this one. Reason: each platform needs its own store setup and rules — Google Play Billing and App Store (Unity IAP) with store accounts, products and price points; the web needs a checkout provider with server-side confirmation; Telegram Mini Apps must sell digital goods for Telegram Stars through the bot; and every provider needs server-side receipt validation (for example Unity Cloud Code writing protected player data) because a client-written Cloud Save entry can be faked. None of it exists in the project yet, and none of it changes the game or the contract: providers plug in behind `IPurchaseProvider`. This change ships the full paywall flow with the dev unlock; in production the unlock button shows "coming soon" until the follow-up lands. Planned follow-ups: `games-purchases-mobile` (Unity IAP: Google Play, App Store, restore), `games-purchases-web` (web checkout + Cloud Code validation), `games-purchases-telegram` (Stars).
- **Concern for the follow-ups — store rules on cross-platform unlocks.** Honouring an unlock bought elsewhere is allowed by the App Store's multiplatform-services rule only while the same unlock is also sold through in-app purchase in the iOS app, and the iOS app must not point players to the web price or checkout; Google Play and Telegram (digital goods for Stars only) have similar rules. Each follow-up re-checks the current store rules before it ships, and the iOS one keeps its IAP product even if most sales come from the web.

### A7. Localization, audio, theme

- **Game texts live in the game's own sheet** (owner decision), not in Chang's sheets. Each game owns a localization sheet with the columns of Chang's sheets (`Key,English,Russian,…`, language names as in `Languages`). For Myth Army: the sheet `MythArmy` (in a Google spreadsheet chosen by the owner, shared "anyone with the link can view" like Chang's), downloaded in the MythArmy repo by the Editor menu **MythArmy → Localization → Download Sheet** (`Editor/LocalizationDownloader.cs`: the sheet's CSV export URL from `Editor/MythArmyLocalizationSettings.asset` with the spreadsheet id and sheet name) into `Packages/com.kruchaang.mytharmy/Content/Localization/MythArmy.csv`. The CSV is never edited by hand (the next download overwrites it); it is committed and ships with the package tag, so Chang gets new game texts with a tag bump. Chang's `LocalizationSettings.asset` does not list it.
- `MinigameDefinition.Localization` (a `TextAsset`) points at that CSV. The host parses it once with the SDK's `LocalizationTable` when the Games tab is built (the card texts) and keeps it for the running game.
- `IGameLocalization.Get(key, fallback)` → the game's table in the current UI language of `LocalizationService`, else English, else the fallback from the game's code; `Changed` on language switch. Host keys (`Games.*`, `Question.*`, `Lobby.Tab.Games`) stay rows of Chang's `Lobby` sheet (tasks.md 20.1); Myth Army rows go to its own sheet (tasks.md 20.2); CSVs are not edited by hand.
- `IGameAudio`: `Muted` from the app settings, `PlayOneShot(clip, volume)` through one `AudioSource` of the host.
- `IGameTheme`: the design-system `TMP_FontAsset`s (regular, bold; Thai fallback included) and five colors (accent, surface, text, positive, negative) from the theme tokens, so game texts look like Chang.

### A8. Tests and the first assembly definitions

- `Game/Games/Core/Chang.Games.Core.asmdef` (references `KruChaang.Games.Sdk`), `Assets/Project/Tests/EditMode/Chang.Games.Tests.asmdef` (Editor only, `UNITY_INCLUDE_TESTS`, NUnit). Tested: `PresetRules` (validate, required content, hidden indices), `GameSlotMerge`, `EntitlementMerge`. Panel, tab and loading are checked by hand in the Editor and in WebGL.
- ADR `Docs/decisions/0002-minigames-as-packages.md`: minigames are external UPM packages behind an SDK; the first `.asmdef`s in Chang are only for plain C# that needs tests.

### A9. Docs (Chang)

- New `Docs/games.md`: the Games tab, the SDK contract, how a game is added (manifest git URL, catalog entry, Addressables group, tags), local development with a `file:` path, the question service and presets, save slots, entitlements and the dev unlock, the purchase follow-ups; row in `Docs/README.md`.
- `architecture.md` (MinigameState, Games tab, bindings, packages, the `.asmdef` exception), `learning-logic.md` (minigame answers count like lesson answers without a hint, no demonstrations, presets override the mark presentation, the new `SentenceSelectWords` fields), `save-and-auth.md` (`ProfileData.Games`, `Entitlements`, merge rules, debounced save), `ui-design-system.md` (five tabs, Games screen and card, question panel and blur), `content-pipeline.md` / `build-and-deploy.md` (the `Games` Addressables group and rebuilding it with a game version bump), `glossary.md`, `known-issues.md` (tests exist for the host rules).

---

## Part B — `DeMoZ/ChangGamesSdk`: the contract

Layout (package at the repo root):

```
ChangGamesSdk/
  package.json            com.kruchaang.games.sdk, 0.1.0, dependency com.unity.ugui
  README.md, CHANGELOG.md
  Runtime/                KruChaang.Games.Sdk.asmdef
  Testing/                KruChaang.Games.Sdk.Testing.asmdef (FakeGameHost and friends)
  Tests/Editor/           KruChaang.Games.Sdk.Tests.asmdef
  openspec/               own planning; first change seeded from this plan
```

Contract (`KruChaang.Games`):

| Type | Members |
|---|---|
| `SdkInfo` | `const int Major = 0`, `const int Minor = 1` |
| `MinigameDefinition : ScriptableObject` | `Id`, `TitleKey`, `TitleFallback`, `DescriptionKey`, `DescriptionFallback`, `Sprite Icon`, `TextAsset Localization`, `EntryAddress`, `RequiresPlayedWords` |
| `IMinigame` (on the entry prefab) | `Launch(IGameHost host, RectTransform root)`, `SetPaused(bool)`, `End()` |
| `IGameHost` | `Player`, `Save`, `Questions`, `Entitlements`, `Localization`, `Audio`, `Theme`, `RequestExit()`, `RequestSignIn()` (for a guest the host ends the game and does not relaunch it; for a signed-in player it does nothing) |
| `IPlayerContext` | `IsGuest`, `NativeLanguage`, `LearnLanguage` |
| `IGameSave` | `GameSaveSlot Load()` (never null; an empty slot when nothing is stored), `Store(GameSaveSlot)`, `Flush()` |
| `GameSaveSlot` | `int Version`, `long MergeRank`, `string Json` |
| `IQuestionService` | `QuestionAvailability GetAvailability(QuestionPreset)`, `IQuestionSession Open(QuestionPreset, RectTransform area)` (null for a preset that is not available) |
| `IQuestionSession` | `event Action<AnswerResult> Answered`, `event Action Closed`, `IsOpen`, `Close()` |
| `QuestionPreset` | `Kind` (`SelectWord`, `BuildSentence`), `Prompt` (`LearnWord`, `Translation`, `SoundOnly`), `Options`, `WordsToPlace`, `ExtraWords`, `ShowTransliteration`, `ShowTranslation` |
| `QuestionAvailability` | `State` (`Available`, `NeedsPlayedWords`, `NeedsPlayedSentences`, `Unsupported`), `MinWords` |
| `AnswerResult` | `IsCorrect`, `Kind` |
| `IEntitlements` | `Has`, `GetProduct`, `Purchase`, `event Changed` |
| `ProductInfo`, `PurchaseResult` | `Id`, `CanPurchase`, `NeedsSignIn`, `PriceText`; `Success`, `Cancelled`, `Failed`, `NotAvailable`, `NeedsSignIn` |
| `IGameLocalization` | `Get(key, fallback)`, `event Changed` |
| `LocalizationTable` | `static Parse(string csv)` (RFC 4180 quoting: commas, quotes, line breaks), `TryGet(key, languageName, out text)` with the English column as fallback, `Keys` |
| `IGameAudio` | `Muted`, `PlayOneShot(AudioClip, float)` |
| `IGameTheme` | `Font`, `BoldFont`, `Accent`, `Surface`, `Text`, `Positive`, `Negative` |

Testing assembly (`defineConstraints` `UNITY_EDITOR || KRUCHAANG_GAMES_FAKE_HOST`: it compiles in the Editor, and in a standalone player build only when that scripting define is set, e.g. MythArmy's dev and stress builds): `FakeGameHost` (all services in memory; `SignInRequested` event, `RequestSignIn()` turns a guest into a signed-in player and ends the game, nothing for a signed-in player), `FakePlayerContext` (settable `IsGuest`), `MemoryGameSave`, `FakeQuestionService` (a runtime-built uGUI panel in the given area with "Right" / "Wrong" buttons and the preset described in text; also scriptable from tests: `AnswerNext(bool)`), `FakeEntitlements` (`Grant`, `Revoke`, configurable `CanPurchase` and price, `NeedsSignIn` / `PurchaseResult.NeedsSignIn` while the player context is a guest), `FakeLocalization` (an optional `LocalizationTable` and language; returns the table text, else the fallback), `FakeAudio`, `FakeTheme` (TMP default font). Versioning: semver tags `vX.Y.Z`; a breaking change raises `Major` (`SdkInfo` exposes it for logs and docs). Compatibility is enforced at compile time, not at runtime: a project compiles exactly one SDK version, and each game package declares the SDK version it needs in its `package.json` dependency, so a mismatch fails package resolution or compilation in Chang instead of shipping a stale serialized version number.

---

## Part C — `DeMoZ/MythArmy`: the game

### C1. Repo layout and its own OpenSpec

```
MythArmy/                         Unity 6000.3.12f1, Built-in RP, portrait 1080×2160 reference
  Packages/manifest.json          games sdk git URL, test-framework, ugui, addressables (dev only)
  Packages/com.kruchaang.mytharmy/
    package.json                  0.1.0, depends on com.kruchaang.games.sdk 0.1.0
    Runtime/Core/                 MythArmy.Core.asmdef — battle world (ECS), systems, stats, horde, map,
                                  run/meta rules, achievements, save model (plain C#)
    Runtime/Game/                 MythArmy.Game.asmdef — MythArmyGame : IMinigame, RunController,
                                  views, renderer, paywall, camp (references Core + SDK)
    Runtime/Shaders/              MythArmyBatch.shader (unlit, atlas, vertex color)
    Content/                      atlas, materials, prefabs (MythArmyEntry), MythArmyDefinition.asset,
                                  MythArmyConfig.asset, Localization/MythArmy.csv (downloaded, never edited)
    Editor/                       MythArmy.Editor.asmdef — atlas packing, config validation,
                                  localization sheet download (MythArmyLocalizationSettings.asset)
    Tests/Editor/                 MythArmy.Core.Tests, MythArmy.Game.Tests (with SDK Testing)
  Assets/Dev/                     DevScene.unity + DevBootstrap (FakeGameHost), dev fonts
  Assets/Benchmarks/              StressScene.unity (caps at full, frame-time readout)
  Tools/Balance/myth_sim.js       the balance script (C5)
  Docs/                           README, architecture, balance, art style
  openspec/                       first change myth-army-mvp seeded from specs/myth-army + this Part C + tasks §10–§18, 20.2
```

Standalone: a standalone (non-Editor) player build of `DevScene` or `StressScene` sets the scripting define `KRUCHAANG_GAMES_FAKE_HOST` in Player Settings, so the SDK Testing assembly (the fake host) compiles into it. `DevScene` creates a `FakeGameHost` (with `FakeLocalization` over `MythArmy.csv` and a language picker), instantiates `MythArmyEntry` and calls `Launch`, so the whole game is playable and testable without Chang.

### C2. ECS: options and choice

What we need: up to ~3,000 moving bodies plus projectiles, 32 fixed steps per second, on WebGL (single-threaded) on a mid phone, inside Chang's Built-in RP uGUI app, deterministic and unit-tested.

Facts that decide it:
- **Entities Graphics** (the renderer of Unity ECS) does not support Web at all, and requires a Scriptable Render Pipeline (URP Forward+ or HDRP); the Built-in RP is not supported (Entities Graphics 1.3 "Requirements and compatibility"). Chang is Built-in RP, and the game renders inside Chang, so it would mean migrating Chang's whole UI and materials to URP first.
- **Burst on the web**: Burst-compiled jobs run on worker threads only from Unity 6.4 with Burst ≥ 1.8.26 and Web multithreading on, which needs `SharedArrayBuffer`, i.e. a cross-origin-isolated page (COOP/COEP headers). Chang is on 6000.3 with threads off; cross-origin isolation would also put at risk the Google sign-in popup (COOP), the CCD bundle downloads (COEP needs CORP/CORS headers on every cross-origin file) and the Telegram Mini App embedding. C# managed threads are not supported on the web in any version. So on our web build every job would run on the main thread, which removes the main gain of DOTS.
- **Entities on the web** (without its renderer) is not an officially supported target either; developers report subscene loading problems in WebGL builds and fall back to `Graphics.RenderMesh*` for drawing.
- The load itself is small for plain code: ~3,000 bodies × 32 steps/s ≈ 100k body updates per second, a few milliseconds per frame in IL2CPP-compiled C# with arrays and no allocations.

| Option | Verdict |
|---|---|
| Unity Entities + Burst + Entities Graphics | **Rejected**: no Web support for the renderer, needs URP, no worker threads on our web build, large package and a second programming model. |
| Unity Entities for simulation + own rendering | **Rejected**: Web not an official target, subscene/baking issues, Burst gives little single-threaded on the web, adds several packages to Chang's build. |
| Third-party C# ECS (LeoEcsLite, Morpeh, Arch) | Works under IL2CPP/WebGL, but generic component pools add indirection we do not need for two body types and a fixed set of systems; one more dependency in Chang's build. Keep as a fallback if the game grows many entity types. |
| **Custom data-oriented ECS (struct-of-arrays + systems) and one batched mesh** | **Chosen**: plain C#, every platform, deterministic, trivial to test, no packages, the fastest layout for this workload. |

Rendering options:

| Option | Verdict |
|---|---|
| uGUI `Image` per body (previous plan) | Rejected: canvas rebuild of thousands of images per frame. |
| `Graphics.RenderMeshInstanced` | Works on WebGL 2 with the Built-in RP and an instancing shader, but per-instance atlas rect and tint need property arrays and the batch size per draw is limited by the uniform buffer size on GLES/WebGL (many draws for 3,000). Kept behind the renderer interface as a later option. |
| **One dynamic quad mesh per frame (sprite batcher)** | **Chosen**: one atlas, one material, one draw call for all bodies (one more for the road, one for effects), back-to-front order is just vertex order, works on every graphics API. Cost: filling ~3,600 quads (~14k vertices) per frame with `Mesh.SetVertexBufferData` from a preallocated array. |

### C3. Battle core (MythArmy.Core)

**World.** `BattleWorld` holds two `BodyStore`s (Units, Enemies). A store is struct-of-arrays sized to its cap at creation: `int[] Id, Kind`; `float[] Pos, Hp, MaxHp, Cooldown, Pending, SlowTimer, SlowFactor, PoisonTimer, PoisonDps`; `bool[] Engaged`; `int Count`. Per-body stats that come from the kind (damage, speed, range, interval, armor, regen, base damage, attack profile) are in a `KindTable` (one row per unit tier with its level stats, one per enemy kind with its wave stats), so bodies only carry what changes. Removal is swap-remove; ids grow from 1 and are never reused within a battle. No allocations after creation. No randomness: the sideways offset and target spread come from an id hash.

**Lane.** 1D, as before: a body is a distance along the road (0 = the gate, `LaneLength` 100 = the school); the map only matters for drawing. Units walk from the school towards the gate, enemies the other way.

**Systems**, run in this order every fixed step (`FixedStep = 1/32 s`, accumulator capped at `MaxStepsPerFrame × FixedStep` = 0.25 s):

1. `SpawnSystem` — enemy entries of the horde at the wave rate (groups at `0, −0.8, −1.6…`) while under `MaxEnemies`; units of each unlocked tier at their rate at `LaneLength` while under `MaxUnits` and `MaxUnitsPerKind`.
2. `OrderSystem` — keeps an index array of each store sorted by position (enemies descending, units ascending; insertion sort, near O(n) because order barely changes between steps). Front = first index.
3. `EngageSystem` — a body is engaged when the opposing front is within its range.
4. `AttackSystem` — engaged bodies count down their cooldown and attack at ≤ 0 (cooldown += interval; not engaged → `max(0, cd − h)`). **Target spread**: the candidates are the opposing bodies within the attacker's range (a binary search on the sorted index); the target is candidate number `hash(id) % min(count, TargetSpread)`, so a crowd spreads its hits over the front instead of all hitting one body. Attack profiles (kind table, for both sides): single; `Pierce 2` (the target and the next one behind it, if in range); area (`SplashRadius`, at most `MaxTargets`, nearest to the target first); effects `Slow` (factor, seconds; a new hit refreshes), `Poison` (dps, seconds; the stronger dps kept); `Aura` (the War Drummer does not attack; an attacker with another living drummer within `AuraRange` deals × (1 + `AuraDamageBonus`), no stacking). Damage per hit = `max(MinHit, damage × aura − Armor)` into `Pending`.
5. `EffectSystem` — poison (`PoisonDps × h`, not reduced by armor), regeneration while not poisoned (up to max), timers.
6. `DamageSystem` — applies `Pending` after all attacks (simultaneous, order-independent), removes dead bodies and writes `Death` events.
7. `MoveSystem` — not engaged units: `pos = max(pos − speed·h, frontEnemyPos)`, removed at `pos ≤ 0`; not engaged enemies: `pos = min(pos + speed·(1 − slow)·h, frontUnitPos)`; an enemy at `pos ≥ LaneLength` is removed and `BaseHp −= BaseDamage`.
8. `ResultSystem` — `BaseHp ≤ 0` → `Fell`; horde empty and no enemy alive → `Cleared`.

**Events.** A ring buffer per step: `Attack(fromPos, toPos, kind)` for ranged attacks (projectiles), `Death(pos, kind, side)` (puffs), `BossKilled`. The renderer and the run logic read them; the core never depends on them.

**Answers and levels.** `ApplyAnswer(isCorrect)`: correct → `BaseHp = min(Max, BaseHp + CorrectAnswerHeal)`; wrong → `BaseHp −= WrongAnswerDamage` (can make the school fall). `SetUnit(tier, level, rank)` updates the kind row: rate at once, stats for the next spawns. Nothing changes once `Result != None`.

**Public read side** for views: the stores (read-only spans), `BaseHp`, `MaxBaseHp`, `EnemiesLeft`, `Result`, `Wave`, `TotalUnitsPerSecond`, the event buffer.

**Caps (defaults):** `MaxUnits 1500`, `MaxUnitsPerKind 400`, `MaxEnemies 1500`, `MaxProjectiles 600`, `MaxPuffs 300`. Budget on a mid phone in WebGL: simulation ≤ 3 ms and mesh fill ≤ 2 ms per frame at full caps, measured in `StressScene`.

### C4. Rendering (MythArmy.Game)

- `BattleRenderer` draws into a `RenderTexture` the size of the battle field rect (device pixels, capped at 1024 px high) through a `CommandBuffer` executed each frame (`SetRenderTarget`, clear, view-projection for the field, `DrawMesh` ×3), shown by a `RawImage` in the game's uGUI. No camera, no layers: nothing to configure in Chang's project settings, and the host's blur snapshot sees the field like any other UI.
- Meshes: the road (rebuilt only when the map changes: quads per segment + joints), bodies (one quad per body: atlas rect by kind, position = `map.PointAt(pos / LaneLength)` + sideways offset `hash(id)` → ±40 % of the road width, tint while slowed or poisoned, a small procedural walk bob from time + id), effects (projectiles flying 0.2 s from the `Attack` events; death puffs 0.3 s). Order: bodies bucketed by screen y into 64 buckets (counting sort, O(n)) so lower bodies draw on top; projectiles and puffs on top.
- Preallocated vertex arrays for the caps; `Mesh.SetVertexBufferData` with `MeshUpdateFlags.DontRecalculateBounds | DontValidateIndices`; fixed bounds. No GC allocations per frame (checked in the Profiler).
- `IBattleRenderer` so an instanced renderer can replace it later.

### C5. Stats, waves and the balance check

Names: battle levels are now **waves**; **level** only means a unit level.

Unit of level ℓ (0 = locked), `stars = ℓ / StarEvery`, permanent rank r:
- `rate = min(BaseRate × (1 + RateGrowth × (ℓ − 1)), MaxRate)` — only the level changes the rate
- `damage = Damage × (1 + StarDamageGrowth × stars) × RankMultiplier^r`, `hp = Hp × (1 + StarHpGrowth × stars) × RankMultiplier^r`

Enemy of wave n: `hp = Hp × (1 + HpGrowth)^(n − 1)`, `damage = Damage × (1 + DamageGrowth)^(n − 1)`; horde `BaseCount + CountPerWave × (n − 1)` bodies, rate `min(BaseRate + RatePerWave × (n − 1), MaxRate)` entries/s; interleaved by weight; the Yak boss last on every `BossEvery`-th wave.

Defaults (`MythArmyConfig`): Battle `LaneLength 100`, `BaseHp 200`, `WrongAnswerDamage 20`, `CorrectAnswerHeal 10`, `MinHit 1`, `TargetSpread 16`, caps of C3, `FixedStep 1/32`, `MaxStepsPerFrame 8`, `StarEvery 10`, `StarDamageGrowth 0.5`, `StarHpGrowth 0.5`, `RateGrowth 0.10`, `UnlockLevel 3`, `WaveBannerSeconds 1.5`.

| Tier | Unit | Thai | Kind | Base rate /s | Max rate /s | Damage | HP | Speed | Interval s | Range | Special |
|---|---|---|---|---|---|---|---|---|---|---|---|
| 1 | Guard | ทหารดาบโล่ | melee | 4 | 20 | 5 | 40 | 8 | 1.0 | 2 | sword and shield: the tank |
| 2 | Archer | นักธนู | ranged | 4 | 20 | 7 | 16 | 8 | 1.0 | 18 | — |
| 3 | Twin Blades | ดาบสองมือ | melee | 4 | 20 | 6 | 40 | 10 | 0.5 | 2 | berserker: fast hits |
| 4 | Spear Thrower | ทหารพุ่งหอก | ranged | 4 | 15 | 18 | 24 | 8 | 1.2 | 14 | `Pierce 2` |
| 5 | Net Caster | คนทอดแห | ranged | 4 | 15 | 10 | 26 | 8 | 1.5 | 12 | `SplashRadius 1.5`, `MaxTargets 6`, `Slow 0.5 / 2 s` |
| 6 | Blowgun Hunter | นักเป่าลูกดอก | ranged | 4 | 15 | 5 | 24 | 8 | 1.2 | 16 | `Poison 12 dps / 4 s` |
| 7 | War Drummer | มือกลองศึก | support | 4 | 10 | 0 | 80 | 8 | 1.0 | 15 | `AuraRange 15`, `AuraDamageBonus 0.4` |
| 8 | Rocketeer | ช่างบั้งไฟ | ranged | 4 | 10 | 32 | 26 | 8 | 2.5 | 22 | bang fai rocket: `SplashRadius 2`, `MaxTargets 8` |

| Enemy | Thai | From wave | Weight | HP | Damage | Speed | Interval s | Range | Base damage | Trait |
|---|---|---|---|---|---|---|---|---|---|---|
| Will-o'-wisp | ผีโขมด | 1 | 1.0 | 12 | 2 | 6 | 1.0 | 2 | 1 | `GroupSize 3` |
| Krasue | กระสือ | 3 | 0.6 | 20 | 3 | 11 | 1.0 | 2 | 1 | fast |
| Phi Pop | ผีปอบ | 5 | 0.4 | 45 | 4 | 5 | 1.0 | 2 | 1 | `Regen 4/s` |
| Pret | เปรต | 8 | 0.25 | 120 | 6 | 3.5 | 1.0 | 2 | 3 | slow, tough |
| Yak | ยักษ์ | boss | — | 4000 | 20 | 3 | 1.2 | 2.5 | 50 | `Armor 4`, `SplashRadius 2.5`, `MaxTargets 10` |

Waves: `BaseCount 240`, `CountPerWave 40`, `BaseRate 8`, `RatePerWave 0.6`, `MaxRate 30`, `HpGrowth 0.15`, `DamageGrowth 0.08`, `BossEvery 5`. Maps A, B, C of the previous plan (normalized polylines, gate at the top, school at the bottom center), wave n uses `Maps[(n − 1) % 3]`.

These are the previous per-body numbers with counts and rates ×10 for the crowd (HP and damage unchanged, base HP and answer effects ×10 to match), area attacks adapted to dense crowds, the boss given an area hit, and enemy growth raised so the run meets a wall that permanent progress moves.

**Balance check** (`myth_sim.js`, a JS port of these rules incl. target spread, caps, run and meta; a simulated player answers continuously, 5–16 s per question by tier, 1 s less after a correct answer because the next question comes at once; every 5th answer wrong unless said otherwise):

- Wave 1 is cleared by the Guard alone in ~30 s with no answer; ~280 bodies at peak.
- **First free run, "spread" player (easiest free row first), 80 % right:** the 100-level cap is reached after ~22 min, 123 answers (99 correct), at wave ~34; the run ends at wave 33–34; **239 points**. At 60 % right: cap after ~26 min and 148 answers, same waves.
- **Later runs** (spending all points on the cheapest ranks): run 2 → wave 36 (265 points), run 3 → 38, run 4 → 40, run 5 → 43, run 6 → 45; about +2–3 waves per restart; ranks 7 on every unit after ~2.4 h of play.
- **Words only (no sentences played):** cap after ~12 min at wave ~22, run ends at wave 26 (182 points); later runs 31, 35, 39 — slower, never stuck.
- **"Climb" player (only the hardest free row):** never reaches the cap; hits the strength wall at wave 36 after ~32 min and 84 correct answers.
- **Paid player (no cap), spread:** wave 49 after ~98 min and 502 correct answers; all caps hit (~3,000 bodies at peak).
- Free runs peak at ~1,800–2,200 bodies on screen.
- Guessing does not pay: 10 wrong answers in a row cost the whole base (−20 each from 200).

### C6. Run, permanent progress, achievements

**Run** (`RunState`, saved): `Wave` (current), `BestWaveInRun` (highest cleared), `UnitLevels[8]` (Guard starts at 1), `CorrectInRun`, `Streak`. Correct answer on a row → that unit +1 level (+ heal); wrong → base damage. Wave cleared → banner `Wave N cleared` for `WaveBannerSeconds`, next wave with full base HP and the next map, the question panel stays open. School fell → the open question session is closed, the battle stops, the Fell panel: **Try again** (same wave, full HP, levels kept) and **Start over (+N)**; when capped and not unlocked also **Unlock**. Leaving and coming back starts the saved `Wave` from its beginning (a battle in progress is not saved).

**Start over** (header button, any time, with a confirmation that shows the points): `points = floor(PointsWaveFactor × W^PointsWaveExponent + PointsPerLevel × L)`, where W = `BestWaveInRun` and L = unit levels gained by answers in the run (sum − 1). Defaults `PointsWaveFactor 1`, `PointsWaveExponent 1.5`, `PointsPerLevel 0.5` → W 10, L 40 → 51; W 25, L 99 → 174; W 34, L 99 → 247; W 50, L 300 → 503. The exponent rewards deeper runs, so restarting early does not pay. Then the run resets to wave 1, Guard 1, others 0; permanent progress stays.

**Permanent progress** (`MetaState`, saved): `Points`, `LifetimePoints`, `Ranks[8]`, `Achievements` (ids), `BestWaveEver`, `TotalCorrect`, `TotalSentenceCorrect`, `Restarts`, `BestStreak`. The **Camp** screen (header button; also shown right after Start over) lists the eight unit types with their rank and the next rank's cost; **Upgrade** spends points. Rank r → r + 1 costs `RankBaseCost + RankCostStep × r` (10, 15, 20…), up to `MaxRank 20`; each rank multiplies the unit's damage and HP by `RankMultiplier 1.25` (applies to the next spawns at once). A unit type can be ranked before it is unlocked in the run.

**Achievements** (each once, permanent points):

| Id | When | Points |
|---|---|---|
| `wave_1` | Clear wave 1 | 5 |
| `wave_10` | Clear wave 10 | 20 |
| `wave_25` | Clear wave 25 | 50 |
| `wave_50` | Clear wave 50 | 100 |
| `first_boss` | Defeat a Yak | 20 |
| `first_star` | A unit gets its first star | 10 |
| `full_army` | All 8 units unlocked in one run | 30 |
| `streak_20` | 20 correct answers in a row | 20 |
| `answers_100` | 100 correct answers in the game | 20 |
| `answers_500` | 500 correct answers in the game | 60 |
| `sentences_50` | 50 correct sentence answers | 40 |
| `first_restart` | Start over for the first time | 10 |

A toast shows the achievement and its points; the Camp screen lists all achievements with done / not done.

**Save model** (`MythArmySave` = `RunState` + `MetaState`, `Version 1`) as JSON in the host slot; `MergeRank = LifetimePoints × 1000 + sum of run unit levels`. Saved through `IGameSave.Store` after every answer and wave, `Flush` after Start over, rank upgrades and a purchase.

### C7. Paywall

- `RunLevelCap 100`: in the free version the sum of all unit levels in a run cannot pass 100 (the Guard's starting level counts; permanent ranks do not). Product `mytharmy.full` (`IEntitlements.Has`) removes the cap for good.
- The correct answer that reaches 100 still upgrades its unit; the game then closes the question session and shows the **paywall panel** once: title "Your army reached 100 levels", the price text from `GetProduct` (the provider's price; the dev provider shows `175 THB`) on **Unlock forever** (or a disabled **Coming soon** when `CanPurchase` is false; for a guest, `NeedsSignIn`, **Sign in to unlock** with a short line that the purchase is kept on the account; **Coming soon** wins over sign-in when both apply), **Start over (+N points)**, **Keep fighting** (closes; the battle goes on with the capped army).
- While capped, every row's Answer button shows a lock and opens the paywall instead of a question. Learning is not blocked elsewhere: lessons and repetition stay free.
- Guest: **Sign in to unlock** calls `IGameSave.Flush()` and then `IGameHost.RequestSignIn()`; no purchase is started. The host leaves the game for its sign-in; opening the game again loads the (kept or merged) slot, and the paywall shows **Unlock forever** at the next cap or from a capped row.
- `Purchase` → `Success`: the cap is removed at once, rows become available, toast `Unlocked`; `Cancelled` / `Failed`: the paywall stays with a short message; `NeedsSignIn` (the player became a guest meanwhile): the button switches to **Sign in to unlock**. `Entitlements.Changed` from another source (merge, restore) also removes the cap.
- No in-game currency anywhere; answers stay the only "payment" inside the game.

### C8. Screens and look

- Portrait, phone first, also a centered column on desktop. **Run screen**: header (Back, wave, enemies left, Start over, Camp), battle field (top half, `RawImage` of the renderer) with the base HP bar under it, the **Army** list (eight `UnitRowView`: icon with level badge, name + Thai name, question kind line, `★ N`, progress bar of 10, units/s, damage, rank pips, Answer button / lock / reason). The question panel is the host's, opened over the Army area (`IQuestionService.Open(preset, armyArea)`); the row's **close** button is the panel's ✕, so the player can switch rows at any time. Panels: Fell, Paywall, Start-over confirmation; screens: Camp (ranks + achievements).
- Tier presets (`MythArmyConfig.Presets`, same as the previous plan): 1 Guard Select Word, Thai word + sound, 4 translations; 2 Archer translation → 6 Thai words; 3 Twin Blades sound only → 6 translations; 4 Spear Thrower 2 places, 0 extra; 5 Net Caster 3 places, 2 extra; 6 Blowgun Hunter 3 places, 3 extra, no transliteration; 7 War Drummer 4 places, 3 extra, no transliteration; 8 Rocketeer sound only, 4 places, 4 extra, no translation. Row availability: tier N > 1 needs tier N−1 at `UnlockLevel` and `GetAvailability(preset) == Available`; the reason text comes from the availability.
- **Art: top-down and cartoony.** Bodies seen from above (a slight tilt allowed for readability), bold outlines, round shapes, team rims (warm for the army, cool and ghostly for enemies), readable at 16–24 px on a phone; 64 px atlas cells, projectiles 32 px. **No guts, no blood, no blood decals or splatter, no corpses**: a death is a small puff of smoke or a sparkle, a ghost fades into a wisp. Krasue is a floating head with a glowing ribbon, no organs. No religious objects (no spirit houses, no temple guardians). Thai old-soldier clothes (pha chong kraben, sash), no real-army insignia. The school hut (base) and the bamboo-grove gate in the same top-down style; the road on grass with a few props.
- UI screens are drawn in Chang's Penpot file (page "Myth Army") with the library colors and fonts, then built by hand as prefabs in MythArmy (no shared builder); fonts and colors at runtime from `IGameTheme`.
- Texts via `IGameLocalization` with English fallbacks in code; the keys are rows of Myth Army's own `MythArmy` sheet (A7, tasks.md 20.2), not of Chang's sheets.

### C9. Names (Myth Army direction)

Working title everywhere: **Myth Army**. Options for the final name:

| Name | Thai subtitle idea | Note |
|---|---|---|
| Myth Army | กองทัพตำนาน (kong thap tamnan, "army of legends") | short, says what it is |
| Kru Chaang's Myth Army | กองทัพตำนานครูช้าง | ties it to the app's mascot |
| Mythguard | ผู้พิทักษ์ตำนาน ("guardians of legends") | one word, defense feel |
| Myth March | เดินทัพตำนาน ("the legend march") | movement, the crowd on the road |
| Legends of the Night Road | ศึกตำนานผี ("battle of ghost legends") | leans on the folk-tale ghosts |

The Thai subtitles need a native speaker's check before release.

### C10. Tests (MythArmy)

- `MythArmy.Core.Tests`: stats, horde, map, every system of C3 with small test settings, caps, target spread, determinism, balance smoke tests on the defaults, run/meta (points formula, rank costs and effect, restart reset, cap), achievements, save model round trip.
- `MythArmy.Game.Tests` (with `FakeGameHost`): `RunController` — row states from availability, a correct answer upgrades and heals, wrong damages, the cap opens the paywall and blocks rows, purchase removes the cap, Start over converts to points, Fell closes the session, the save slot is stored.
- Manual: `DevScene` and `StressScene` in the Editor and a local WebGL build of the MythArmy project.

---

## Risks / Trade-offs

- [The game's code ships inside Chang's build; a fix needs an app release] → acceptable: Chang releases often on the web; the alternative (runtime code) is far riskier (A1).
- [Version skew: Chang's Addressables bundles built against another game version] → bump the tag, rebuild content and app in the same release; SDK compatibility is checked at compile time (the game package's SDK dependency version must match the one SDK version Chang compiles), so no runtime version field can go stale.
- [Git URL packages must resolve on every build machine] → both repos are public and consumed by HTTPS URLs, so no keys are needed.
- [Store rules on unlocks bought on another platform (iOS above all)] → the unlock is on the account and counts everywhere; each purchase follow-up re-checks the store rules and keeps an in-app product on iOS (A6).
- [A guest who signs in to an existing account from the paywall reboots the app] → the game flushes first and the merge keeps the better slot; the player reopens the game from the Games tab.
- [The host's blur snapshot also captures the live battle field] → only the Army area is cropped; the field above stays live.
- [Client-written entitlements can be faked] → fine for the dev unlock; real providers (follow-up) validate on a server and write protected data.
- [Free players at the cap may feel blocked] → lessons stay free, Start over gives points and a stronger next run, the price is low and one-time.
- [Exponential enemy growth makes walls steep] → permanent ranks are multiplicative too, so each restart moves the wall by a few waves; all numbers in the config.
- [3,000 bodies on a weak phone] → caps in the config, measured in `StressScene`; the renderer can drop projectiles and puffs first.
- [Front crowding looks like a blob] → target spread, sideways offsets, walk bob; it reads as a crowd brawl.
- [Moving sentence code out of `PagesState` could change lessons] → moved as is, checked by playing a Learn and a Repetition sentence lesson before and after.
- [Folk-tale ghosts may feel scary] → cartoony top-down drawings, no gore, no blood.
- [Three repos to keep in step] → small SDK, semver tags, a fake host so the game never needs Chang to run.

## Migration Plan

- No data migration (no production users); missing fields get defaults.
- Order: SDK `v0.1.0` → Chang host and MythArmy in parallel → MythArmy `v0.1.0` (its `MythArmy.csv` downloaded before the tag) → Chang integration → local WebGL → `dev` → `staging` → production (`Docs/build-and-deploy.md`), with Chang's `Lobby` rows downloaded before the release build. Production shows "coming soon" on the unlock until a purchase follow-up lands.
- Rollback: Cloudflare Pages rollback; the extra profile fields are ignored by an older client; removing the catalog entry hides the game.

## Owner answers (2026-12-04)

1. `DeMoZ/ChangGamesSdk` and `DeMoZ/MythArmy` are **public**; the agent creates them (done 2026-12-04), clones them to `~/Git/ChangGamesSdk` and `~/Git/MythArmy`, creates the MythArmy Unity project in batch mode and seeds both OpenSpecs (tasks.md §0).
2. An unlock bought on one platform counts on **all** platforms (entitlement on the account); store rules are a concern for the purchase follow-ups (A6).
3. The player **must sign in** before buying; for a guest the paywall's unlock leads to sign-in first (A3, A6, C7).
4. Prices are chosen later, leaning to the lowest price point of each store; 175 THB stays the intended web price; the price text comes from the provider (A6).
5. Ranks can be bought at any time (C6) — confirmed.
6. A run continues across sessions (saved wave, levels and progress; a battle in progress is not saved, C6) — confirmed.
7. Game texts go to a **separate localization sheet** owned by the game package (A7); host keys stay in Chang's sheets.

## Decisions made without the owner (please review)

1. **Architecture** (A1): games are UPM packages consumed by git URL with tags, plus a separate tiny SDK repo; no runtime code loading.
2. **Repo and package names**: `DeMoZ/ChangGamesSdk` (`com.kruchaang.games.sdk`, namespace `KruChaang.Games`) and `DeMoZ/MythArmy` (`com.kruchaang.mytharmy`, namespace `MythArmy`).
3. **The question panel lives in the host** (A5); the game sends presets and a screen area.
4. **ECS**: a custom struct-of-arrays world with fixed systems and one batched dynamic mesh into a render texture (C2–C4); no Unity Entities, no third-party ECS.
5. **Caps**: 1,500 units, 400 per kind, 1,500 enemies, 600 projectiles, 300 puffs.
6. **Crowd scale**: counts and rates ×10 of the previous plan; target spread 16.
7. **Waves** replace battle "levels"; a cleared wave goes on to the next wave automatically after a banner; the question panel stays open across waves.
8. **School fell** closes the open question and offers Try again / Start over (/ Unlock when capped).
9. **Correct answer → next question after a 0.5 s right state**, no Continue tap; a wrong answer still shows the right answer and waits for Continue.
10. **Points per restart** `floor(W^1.5 + 0.5 L)`; **ranks** cost `10 + 5r`, ×1.25 damage and HP each, max 20; ranks buyable any time in the Camp.
11. **Cap counts the Guard's starting level**; at the cap the Answer buttons open the paywall and the battle keeps running.
12. **Achievements**: the 12 of C6.
13. **Purchases**: dev unlock only in this change; release builds show "coming soon"; real providers in three follow-ups (A6); a guest gets **Sign in to unlock**, which leaves the game for the host's guest sign-in (A3, A6).
14. **Entitlement stored in the profile** (local + Cloud Save), merged as a union.
15. **Save slot merge** by `MergeRank` (lifetime points first).
16. **Game texts in the game's own `MythArmy` sheet**, downloaded into the package as `MythArmy.csv` and read through `IGameLocalization`; host texts stay in Chang's `Lobby` sheet; English fallbacks in the game code (owner decision, A7).
17. **Game UI built by hand** in MythArmy from Penpot designs; fonts and colors from the host theme.
18. **Rendering into a render texture with a command buffer**, no camera or layers.
19. **Game assets in a remote Addressables group of Chang**, downloaded on first open.
20. Unit order, enemy set, tier presets and the "no picture, no hint, no demonstration" rules are kept from the previous plan.

## Open Questions

- Final name (C9) and a native check of the Thai subtitle.
- Purchases: order of the follow-ups (web first? mobile first?).
- Is a 0.5 s "right" state before the next question fine, or should it be truly instant?
- Which tab position for Games (planned: before Profile)?
- Which Google spreadsheet holds the `MythArmy` sheet: a new tab in Chang's localization spreadsheet or a spreadsheet of its own (A7; the downloader takes either)?
