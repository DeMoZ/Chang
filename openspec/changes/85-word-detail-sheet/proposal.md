# Proposal

## Why

GitHub issue #85 (`[UI] Word detail sheet`, split from #82) covers the Penpot screen `Repeat - Word detail (new)`. Today the Repetition screen's "Recent answers" list displays played words and sentences as static, non-interactive rows, so learners cannot inspect a word's phonetics, full mastery meter, recent answer history, or replay its pronunciation from the Repeat tab.

## What Changes

- Make every row in the Repetition screen's "Recent answers" list tappable to open a bottom detail sheet over `MainUI`.
- Build a runtime `WordDetailSheetView` prefab via `DesignViewsBuilder` from the Penpot `WordDetailSheet` component (and `Repeat - Word detail (new)` scrim), wired into `MainUI` and `GameInstaller` (with `DesignViewsSceneSetup` updated).
- Add a `WordDetailSheetController` and `WordDetailSheetView` (Controller + View pattern) that display:
  - **For a word:** Thai word, phonetics, translation, mastery meter (`mark / 10`), up to the 7 most recent answer dots (correct/wrong), and audio playback buttons (`Sound` normal and, when a slow recording exists, `Sound Slow`).
  - **For a sentence:** Thai sentence text, translation, mastery meter (`mark / 10`), up to the 7 most recent answer dots, and sequential word-by-word audio playback via the `Sound` button (phonetics and `Sound Slow` hidden).
- Hide the Penpot `Tones` row because the `Word` data model does not yet contain tone metadata.
- Load audio clips on demand through `IResourcesManager`, play them via `PagesSoundController`, and cancel in-flight loads, stop audio, unregister listeners, and dispose every loaded `DisposableAsset` when the sheet closes (tapping the scrim/grabber, switching tabs, leaving the lobby, or disposing).
- Localize dynamic sheet labels (`Mastery {0} / {1}`, `Last {0} answers`) via `LocalizationService` with English fallbacks, and provide the rows to add to the `Lobby` Google Sheet (never editing `Assets/Resources/Localization/Lobby.csv` directly).
- Add EditMode tests for the generated view prefab and controller/view logic, and update `Docs/ui-design-system.md` and `Docs/architecture.md`.

### Out of Scope

- Opening the detail sheet from the Vocabulary/Sentences Books (book screens currently display lesson nodes only, not individual words) or from `PlayResultView`.
- Adding a word picture/illustration slot or `Sound Syllables` button to the sheet (not present in the current Penpot `WordDetailSheet` component).
- Tone badges (`Tones` row) and importing tone metadata from Google Sheets.
- Editing `Assets/Resources/Localization/*.csv` directly (Roman adds the provided rows in Google Sheets and downloads sheets).
- Penpot design edits or Unity asset re-imports from Penpot.

## Capabilities

### New Capabilities
- `word-detail-sheet`: Tappable Repeat "Recent answers" rows opening a bottom detail sheet for words and sentences with mastery progress, recent answer dots, on-demand audio playback, localized labels, and strict resource/handler cleanup on close.

### Modified Capabilities
<!-- None: no existing capability spec requirements change. -->

## Impact

- **UI Builder & Scene Wiring:** `Assets/Project/Scripts/Editor/DesignSystem/DesignViewsBuilder.cs`, `DesignViewsBuilder.Screens.cs`, `DesignViewsSceneSetup.cs`; generated prefabs `Assets/Project/UI/Views/WordDetailSheetView.prefab`, `Assets/Project/UI/Views/Items/LogItem.prefab`, `Assets/Project/UI/Views/MainUI.prefab`; `Assets/Project/Scenes/Game.unity`; `Assets/Project/Scripts/Game/Installers/GameInstaller.cs`.
- **Runtime UI & Controllers:** New `WordDetailSheetView` and `WordDetailSheetController` under `Assets/Project/Scripts/Game/MainTabs/RepetitionScreen/`; updates to `OverviewLogItem.cs`, `RepetitionView.cs`, `RepetitionController.cs`, `LobbyController.cs`, and `PagesSoundController.cs` (exposing `StopSound()`).
- **Tests:** New EditMode tests under `Assets/Project/Tests/EditMode/` (prefab wiring & `TmpFontFeaturesTests` compliance) and `Assets/Project/Scripts/Editor/Tests/` (controller lifecycle, audio load cancellation, and asset disposal).
- **Docs & Localization:** Updates to `Docs/ui-design-system.md` and `Docs/architecture.md`; two new `Lobby` localization keys provided for Google Sheets.
