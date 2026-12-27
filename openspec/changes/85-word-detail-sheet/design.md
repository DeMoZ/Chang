# Design

## Context

See `proposal.md` for motivation and scope (GitHub issue #85, Penpot screen `Repeat - Word detail (new)`).

Current codebase facts that shape the design:
- **Penpot assets already imported:**
  - `Assets/Project/UI/Components/WordDetailSheet/WordDetailSheet.prefab` contains `Grabber`, `Thai`, `Phonetics`, `Tones` (3 `ToneBadge` instances), `Translation`, `Stats` (`Mastery` → `Mastery 6 / 10` + `MasteryMeter` `seg1`..`seg10`; `Last` → `Last 7 answers` + `History` `h0`..`h6`), and `Actions` (`Chang DS / IconButton / Sound`, `Chang DS / IconButton / Sound Slow`).
  - `Assets/Project/UI/Screens/Repeat - Word detail (new).prefab` is a screen mockup where `Scrim` (`#1d2140` alpha `0.45`) sits inside `Content`'s `VerticalLayoutGroup`, and `Chang DS / WordDetailSheet` is top-anchored at `y = -823` over sample Repeat widgets.
  - All five TMP texts on `WordDetailSheet.prefab` already carry `m_ActiveFontFeatures: 6e72656b6b72616d6b6d6b6d` (`kern`, `mark`, `mkmk`), with `wrap=None` and `LayoutNoShrink` attached to `Thai`, `Translation`, `Mastery 6 / 10`, and `Last 7 answers`.
- **Architecture & DI (`Docs/architecture.md`):**
  - Screens follow Controller + View: plain C# controller bound `AsSingle` in `GameInstaller`, `MonoBehaviour` view placed in `Game.unity` and wired via `[SerializeField]` in `GameInstaller`.
  - `MainUI.prefab` hosts all four lobby tabs plus overlays (`MascotEditorView`) inside `SafeArea/Column` (`WidthLimiter`, max 600 design units).
  - `GameInstaller` already binds `PagesSoundController`, `WordPathHelper`, `GameBus`, and `ProfileService`, and `ProjectInstaller` binds `IResourcesManager` (`AddressablesAssetManager`).
- **Repetition list (`RepetitionController` / `RepetitionView` / `OverviewLogItem`):**
  - `RepetitionController.SetAsync` populates up to 30 `RepetitionLogItem` rows containing both `RepetitionKind.Word` and `RepetitionKind.Sentence` entries, sorted by descending `UtcTime`.
  - `RepetitionView.OnDisable` destroys all instantiated `OverviewLogItem` children in `logContainer`.
- **Audio & Addressables:**
  - `WordPathHelper` resolves `GetSoundPath(key)` and `GetSlowSoundPath(key)`; `IResourcesManager.IsAssetExists(path)` checks whether an optional slow recording exists; `IResourcesManager.LoadAssetAsync<AudioClip>(path, ct)` returns a `DisposableAsset<AudioClip>` whose `Dispose()` releases the Addressables handle.
  - `PagesSoundController.PlaySound(AudioClip)` notifies listeners registered under `clip.name` (`Word.Key`) and monitors completion; `PagesSoundController.PlaySoundsAsync(List<AudioClip>, CancellationToken)` plays sentence words gaplessly. `PagesSoundController.StopSound()` is currently `private`.

## Goals / Non-Goals

**Goals:**
- Keep the visual look tied to Penpot's `WordDetailSheet` component prefab so future Penpot re-imports propagate cleanly.
- Follow the `Controller + View` pattern and `GameInstaller` bindings from `Docs/architecture.md`.
- Guarantee zero leaked Addressables handles, audio listeners, button callbacks, or dangling async loads when closing, switching tabs, leaving the lobby, or rapidly tapping different rows.
- Support both phone (~375 px) and wide desktop WebGL viewports with responsive bottom anchoring and text wrapping.
- Keep EditMode tests (`TmpFontFeaturesTests`, `DynamicFontAssetTests`, plus new prefab/lifecycle tests) green.

**Non-Goals:**
- Changing Penpot files or re-importing Penpot JSON.
- Building a generic bottom-sheet framework or extending `PopupManager` (which lives in `Bootstrap` / `ProjectContext` and has no access to `GameBus` or `PagesSoundController`).
- Adding word pictures, `Sound Syllables`, tone badges, or book word lists.

## Decisions

### 1. Build `WordDetailSheetView.prefab` with `BuildPrefab` + nested `Component("WordDetailSheet/WordDetailSheet")` inside `MainUI`

- **Choice:** Add `BuildWordDetailSheet()` in `DesignViewsBuilder.Screens.cs` using `BuildPrefab($"{ViewsRoot}/WordDetailSheetView.prefab", ...)`:
  - Root stretched over `MainUI`'s canvas root (sibling after `SafeArea`, placed last so the dim scrim covers edge-to-edge including behind notches/home bars, above both `Tabs` and `TabBar`).
  - Full-canvas `Scrim` child (`Blocker(root.transform, "Scrim", 0)`) tinted with the scrim color from `Screen("Repeat - Word detail (new)")` (`#1d2140`, alpha `0.45`) and wired with a `Button` (`Transition.None`) to close on tap.
  - Stretched `SafeArea` (`SafeArea.SafeArea`) → centered `Column` (`WidthLimiter`) holding `Instance(Component("WordDetailSheet/WordDetailSheet"), column, "Sheet")`, anchored to the bottom (`anchorMin=(0,0)`, `anchorMax=(1,0)`, `pivot=(0.5,0)`, `anchoredPosition=Vector2.zero`) with a vertical `ContentSizeFitter` (`verticalFit = PreferredSize`).
  - Inside `Sheet`:
    - Keep `Sheet`'s `#bg` `raycastTarget = true` so taps inside the sheet do not pass through to `Scrim`.
    - Hide `Tones` (`Hide(sheet, "Tones")`).
    - Wire `Grabber` as a close button (`ButtonOn(grabber)` with `Transition.None`) so tapping it also dismisses the sheet.
    - Configure `Thai`, `Phonetics`, and `Translation` for wrapping: disable `LayoutNoShrink`, set `textWrappingMode = TextWrappingModes.Normal`, `alignment = TextAlignmentOptions.Center`, and `LayoutElement` `minWidth = -1`, `preferredWidth = -1`, `flexibleWidth = 1f` (clearing the sample `minWidth = 153` / `preferredWidth = 153` baked onto `Phonetics`). Do not modify `fontFeatures` so `TmpFontFeaturesTests` sees zero `m_ActiveFontFeatures` prefab overrides.
    - Wire `Stats|Mastery|Mastery 6 / 10` (`masteryText`), `Stats|Mastery|MasteryMeter|seg1..seg10` (`meterSegments`, reading `meterOnColor` from `seg1` and `meterOffColor` from `seg10`), `Stats|Last` (`historyRoot`), `Stats|Last|Last 7 answers` (`historyText`), `Stats|Last|History|h0..h6` (`historyDots`, reading `historyCorrectColor` from `h0` `#14916b` and `historyWrongColor` from `h2` `#e04f4a`).
    - Wire `Actions|Chang DS / IconButton / Sound` (`playBtn`, via `PlayStop(...)`) and `Actions|Chang DS / IconButton / Sound Slow` (`playSlowBtn`, via `PlayStop(...)`).
    - Keep `WordDetailSheetView` hidden by default inside `MainUI.prefab` (just like `MascotEditorView`).
- **Why over alternatives:**
  - *Alternative A (`BuildVariant(Screen("Repeat - Word detail (new)"))`):* The screen prefab puts `Scrim` inside `Content`'s `VerticalLayoutGroup`, anchors the sheet to the top at `y = -823` (breaks on non-1080 aspect ratios), and drags in dead hidden copies of `DueCard`, `LogItem`, `Header`, and `StatusBar`.
  - *Alternative B (`PopupManager` in `Bootstrap.unity`):* `PopupManager` lives in `ProjectContext` and builds generic dialog cards from `IPopupElement`; it cannot inject `GameBus` or `PagesSoundController` cleanly and does not use `WidthLimiter` bottom-sheet layout.
  - Using `BuildPrefab` + `Instance(Component("WordDetailSheet/WordDetailSheet"))` mirrors `BuildOverlay()` and `BuildPopup()`, preserves live Penpot component inheritance, gives full-viewport scrim dimming on desktop WebGL, and avoids dead mockup children.

### 2. Controller + View wiring in `GameInstaller`, `DesignViewsSceneSetup`, `RepetitionController`, and `LobbyController`

- **Choice:**
  - Create `WordDetailSheetView` and `WordDetailSheetController` in `Assets/Project/Scripts/Game/MainTabs/RepetitionScreen/` (namespace `Chang`), next to `RepetitionController` / `RepetitionView`.
  - Add `[SerializeField] private WordDetailSheetView wordDetailSheetScreen;` to `GameInstaller`, bind `Container.BindInstance(wordDetailSheetScreen).AsSingle();` and `Container.BindInterfacesAndSelfTo<WordDetailSheetController>().AsSingle();`.
  - Update `DesignViewsSceneSetup.SetupGame()` to wire `wordDetailSheetScreen` from `main.GetComponentInChildren<WordDetailSheetView>(true)` (identical to `mascotEditorScreen`).
  - Extend `RepetitionLogItem` to carry `string Key` and `RepetitionKind Kind`.
  - Update `DesignViewsBuilder.BuildLogItem()` to add `ButtonOn(root.transform)` with `button.transition = Selectable.Transition.None` (matching `BuildSectionHeader`) and wire `button` on `OverviewLogItem`. `OverviewLogItem` exposes an optional `Action onClick` callback on `Set`, clears previous listeners before adding, and removes all listeners in `OnDestroy`.
  - `RepetitionView.Init(...)` adds an `Action<RepetitionLogItem> onItemClick` callback (or dedicated setter), wiring each instantiated `OverviewLogItem` to invoke `onItemClick(item)`.
  - `RepetitionController` injects `WordDetailSheetController` and calls `_wordDetailSheetController.OpenWord(item.Key)` or `_wordDetailSheetController.OpenSentence(item.Key)` on row click.
  - `RepetitionController.SetViewActive(false)` (called on tab switch by `LobbyController`) and `LobbyController.Exit()` (called when leaving lobby for a lesson) ensure `_wordDetailSheetController.Close()` is called so the sheet never stays open across tabs or scenes.
- **Why over alternatives:**
  - Matches `ProfileController` → `MascotEditorController` exactly: zero new buses or global events needed, straightforward Zenject injection, and explicit lifecycle control.

### 3. On-demand audio loading, playback, and strict disposal on close

- **Choice:**
  - Make `PagesSoundController.StopSound()` `public` (currently `private` on `PagesSoundController.cs:174`), dispose `_cancellationTokenSource` when cancelling/recreating, and clear `_audioSource.clip = null` (after notifying the listener for `_audioSource.clip.name`) and `_sequenceAudioSource.clip = null` (when present) so the `AudioSource` holds no reference to an `AudioClip` before `DisposableAsset<AudioClip>.Dispose()` releases its Addressables handle.
  - `WordDetailSheetController` injects `WordDetailSheetView`, `GameBus`, `ProfileService`, `IResourcesManager`, `WordPathHelper`, and `PagesSoundController`.
  - State owned per open session:
    - `CancellationTokenSource _openCts`: created in `OpenWord`/`OpenSentence`, cancelled and disposed in `Close()`.
    - `CancellationTokenSource _sentenceSoundCts`: created when playing a sentence sequence, cancelled and disposed on stop or `Close()`.
    - `List<IDisposableAsset> _loadedAssets`: collects every `DisposableAsset<AudioClip>` returned by `IResourcesManager.LoadAssetAsync<AudioClip>`.
    - `AudioClip _normalClip`, `AudioClip _slowClip`, `List<AudioClip> _sentenceClips` (references into `_loadedAssets`, nulled in `Close()`).
    - `string _registeredSoundKey` + `Action<bool> _soundListener`: registered on `PagesSoundController` for word playback and explicitly unregistered via `PagesSoundController.UnregisterListener(_registeredSoundKey, _soundListener)` in `Close()`.
  - **Opening a word (`OpenWord(string wordKey)`):**
    1. Call `Close()` first to guarantee clean slate if already open.
    2. Look up `Word` in `_gameBus.Words` and `VocabularyQuestLog` in `_profileService.VocabularyProgress.Log` (guard missing entries with a warning log and return).
    3. Immediately render text, phonetics, translation, mastery meter (`mark / MARK_MAX`), and up to 7 history dots from `log.Log`.
    4. Resolve `normalPath = _wordPathHelper.GetSoundPath(string.IsNullOrEmpty(word.SoundKey) ? word.WordKey : word.SoundKey)` and `slowPath = _wordPathHelper.GetSlowSoundPath(word.WordKey)`. Check `hasNormal = !string.IsNullOrEmpty(normalPath) && _resourcesManager.IsAssetExists(normalPath)` and `hasSlow = !string.IsNullOrEmpty(slowPath) && _resourcesManager.IsAssetExists(slowPath)`. Show the buttons for existing assets (initially non-interactable while loading, or trigger load immediately and enable on completion) so there is no layout jump and taps while loading do nothing.
    5. Start `LoadWordAudioAsync(word, hasNormal, hasSlow, _openCts.Token)`:
       - Load existing clips via `IResourcesManager.LoadAssetAsync<AudioClip>` in parallel (`UniTask.WhenAll`).
       - If `ct.IsCancellationRequested` after `await`, immediately dispose any returned `DisposableAsset<AudioClip>` and return without touching UI or registering listeners.
       - Store non-empty `DisposableAsset<AudioClip>` handles in `_loadedAssets`, register `_pagesSoundController.RegisterListener(word.Key, OnWordSoundStateChanged)`, and enable the loaded sound buttons (hiding any button whose load returned null/empty).
  - **Opening a sentence (`OpenSentence(string sentenceKey)`):**
    1. Call `Close()` first.
    2. Look up `Sentence` in `_gameBus.Sentences` and `SentenceQuestLog` in `_profileService.SentencesProgress.Log`.
    3. Build Thai text (`string.Join("", sentence.SentenceWords.Select(w => _gameBus.Words[w.WordKey].LearnWord))`) and translation (`sentence.GetTranslation(_gameBus.Words)`), hide phonetics and `Sound Slow`, render mastery and up to 7 history dots.
    4. Deduplicate distinct `WordKey` paths from `sentence.SentenceWords` that exist via `IsAssetExists`, load them in parallel with `LoadAssetAsync<AudioClip>`, guard cancellation (disposing returned assets if cancelled), store handles in `_loadedAssets`, assemble `_sentenceClips` in sentence word order, and enable the `Sound` button (or hide it if no clips loaded).
    5. Tapping `Sound` toggles sentence playback via `_pagesSoundController.PlaySoundsAsync(_sentenceClips, _sentenceSoundCts.Token)` (mirroring `SentenceSelectWordState.OnClickPlaySound`).
  - **Closing (`Close()` and `Dispose()`):**
    1. Cancel and dispose `_openCts` and `_sentenceSoundCts`.
    2. Call `_pagesSoundController.StopSound()`.
    3. If `_registeredSoundKey != null`, call `_pagesSoundController.UnregisterListener(_registeredSoundKey, _soundListener)` and clear `_registeredSoundKey`.
    4. Dispose every `IDisposableAsset` in `_loadedAssets` and clear `_loadedAssets`.
    5. Null `_normalClip`, `_slowClip`, `_sentenceClips`.
    6. Reset button play icons and callbacks, and hide `_view.gameObject`.
- **Why over alternatives:**
  - *Alternative: reuse `PagesContentProvider`:* `PagesContentProvider` requires a full `List<Word>`, downloads image sprites + native sounds + syllable sounds we do not use, and takes `PopupManager` for progress. Calling `IResourcesManager.LoadAssetAsync<AudioClip>` directly loads only the 1–2 clips (or sentence word clips) actually needed and gives explicit per-handle disposal.

### 4. Mastery & recent answer history display rules

- **Mastery:** Format `LocalizationService.Localize("Lobby.WordDetail.Mastery", "Mastery {0} / {1}")` with `(log.Mark, ProjectConstants.MARK_MAX)`. Light the first `Math.Clamp(log.Mark, 0, meterSegments.Length)` segments with `meterOnColor` and the rest with `meterOffColor` (matching `ResultItem.SetMeter`).
- **History dots:** `ProjectConstants.LOG_LIMIT` is `10`, while Penpot's `WordDetailSheet` `History` row has `7` dots (`h0`..`h6`).
  - Take the last `count = Math.Min(log.Log.Count, historyDots.Length)` entries from `log.Log` in chronological order (oldest → newest left-to-right).
  - If `count == 0`, hide `historyRoot`.
  - Otherwise show `historyRoot`, format `LocalizationService.Localize("Lobby.WordDetail.LastAnswers", "Last {0} answers")` with `count`, activate `h0..h(count-1)` tinted with `historyCorrectColor` (`IsCorrect == true`) or `historyWrongColor` (`IsCorrect == false`), and hide `h(count)..h6`.
  - Keeping the displayed count equal to the visible dot count ensures the label (`Last 5 answers`, `Last 7 answers`) always matches the dots shown.

### 5. Localization (Google Sheets rows — never edit `Lobby.csv` directly)

Add two keys to the `Lobby` Google Sheet (in `LocalizationService.Localize` calls with English fallbacks so the UI works immediately even before Download Sheets is run):

| Key | English | Russian | German | French | ChineseSimplified | ChineseTraditional | Malay | Indonesian | Korean | Japanese | Lao | Vietnamese |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| `Lobby.WordDetail.Mastery` | `Mastery {0} / {1}` | `Освоение {0} / {1}` | `Beherrschung {0} / {1}` | `Maîtrise {0} / {1}` | `掌握度 {0} / {1}` | `掌握度 {0} / {1}` | `Penguasaan {0} / {1}` | `Penguasaan {0} / {1}` | `숙련도 {0} / {1}` | `習熟度 {0} / {1}` | `ຄວາມຊຳນານ {0} / {1}` | `Mức thành thạo {0} / {1}` |
| `Lobby.WordDetail.LastAnswers` | `Last {0} answers` | `Последние ответы: {0}` | `Letzte {0} Antworten` | `{0} dernières réponses` | `最近 {0} 次回答` | `最近 {0} 次回答` | `{0} jawapan terkini` | `{0} jawaban terbaru` | `최근 답변 {0}개` | `最近の回答 {0}件` | `ຄຳຕອບລ່າສຸດ {0}` | `{0} câu trả lời gần đây` |

CSV-ready lines for pasting into the `Lobby` sheet:
```csv
Lobby.WordDetail.Mastery,Mastery {0} / {1},Освоение {0} / {1},Beherrschung {0} / {1},Maîtrise {0} / {1},掌握度 {0} / {1},掌握度 {0} / {1},Penguasaan {0} / {1},Penguasaan {0} / {1},숙련도 {0} / {1},習熟度 {0} / {1},ຄວາມຊຳນານ {0} / {1},Mức thành thạo {0} / {1}
Lobby.WordDetail.LastAnswers,Last {0} answers,Последние ответы: {0},Letzte {0} Antworten,{0} dernières réponses,最近 {0} 次回答,最近 {0} 次回答,{0} jawapan terkini,{0} jawaban terbaru,최근 답변 {0}개,最近の回答 {0}件,ຄຳຕອບລ່າສຸດ {0},{0} câu trả lời gần đây
```

Note: after Roman adds these rows in Google Sheets and clicks **Download Sheets**, run `python3 Tools/Fonts/subset_fallbacks.py` (and `--check`) if any new CJK/Hangul glyph (`次`, `件`, `最`, `近`, etc.) is introduced so `LanguageFontCoverageTests` stays green.

### 6. EditMode test placement and documentation updates

- **EditMode tests:**
  - `Assets/Project/Tests/EditMode/WordDetailSheetViewPrefabTests.cs` (`Chang.Tests.EditMode` asmdef): inspects `WordDetailSheetView.prefab`, `MainUI.prefab`, and `Items/LogItem.prefab` through `SerializedObject` (matching `LoginViewPrefabTests.cs`, since `Assembly-CSharp` has no asmdef).
  - `Assets/Project/Scripts/Editor/Tests/WordDetailSheetControllerTests.cs` (`Assembly-CSharp-Editor`, matching `AndroidKeystorePasswordTests.cs`): directly references `WordDetailSheetController`, `WordDetailSheetView`, `PagesSoundController`, and a fake `IResourcesManager` to test word/sentence open, mastery and 7-dot history capping, audio load cancellation on early close, listener unregistration, and `DisposableAsset` release without reflection boilerplate.
- **`Docs/ui-design-system.md`:**
  - Remove "Word detail sheet (#85)" from the **Not connected yet** bullet list.
  - Add a row for **Repeat → Word detail sheet** in **Screen data**.
  - Mention the new `WordDetailSheetViewPrefabTests` / `WordDetailSheetControllerTests` in the **Tests** section.
- **`Docs/architecture.md`:**
  - Add `WordDetailSheetController` / `WordDetailSheetView` to the UI screens table.

## Risks / Trade-offs

- **[Race between Addressables load and quick close/re-open]** → Every `Open*` creates a fresh `_openCts` after calling `Close()`, and the async loader checks `ct.IsCancellationRequested` immediately after `await` to dispose any returned `DisposableAsset<AudioClip>` before touching fields or UI.
- **[`AudioClip.name` mismatch for slow vs normal sound]** → Both normal and slow clips share the filename `<Word.Key>.mp3`, so `PagesSoundController` notifies listeners keyed by `word.Key`. Track `_playingBtn` (same pattern as `DemonstrationWordView`) and reset the previous button's icon when switching between normal and slow playback.
- **[Missing Addressables clip in WebGL CCD or Editor]** → Guard every path with `_resourcesManager.IsAssetExists` and handle `DisposableAsset.Empty()` / null `Item` gracefully by hiding/disabling the corresponding sound button rather than throwing.
- **[`TmpFontFeaturesTests` failure from prefab overrides]** → Never assign `tmp.fontFeatures` in `DesignViewsBuilder` on `WordDetailSheet` texts (the source component prefab already has `kern`, `mark`, `mkmk`); verify with `TmpFontFeaturesTests` in EditMode.
- **[New CJK/Hangul glyphs in `Lobby.WordDetail.LastAnswers`]** → Until Roman downloads updated sheets, `Lobby.csv` is unchanged; once updated, re-running `Tools/Fonts/subset_fallbacks.py` and `LanguageFontCoverageTests` catches any missing fallback glyphs immediately.
