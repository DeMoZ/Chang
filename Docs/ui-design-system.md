# UI design system (Penpot redesign)

The redesigned UI is generated from the Penpot file **"New File 1"**, pages `Redesign · Foundations`, `Redesign · Components`, `Redesign · Screens` and `Redesign · Mascot`.
Penpot is the source of truth for the look. Unity gets prefabs that keep Penpot's component structure, so a change in one place reaches every screen that uses it.

> Status: **step 3 of 3** — every screen, the login included, runs on the new UI; the data the design shows is connected except the parts in [Not connected yet](#not-connected-yet).
> The old UI prefabs stay in `Assets/Project/Prefabs` but are not in the scenes any more.

## Where things are

| What | Path |
|---|---|
| Theme (color and font tokens, editor-only) | `Assets/Project/UI/DesignTheme.asset` |
| Component prefabs | `Assets/Project/UI/Components/<Group>/<Name>.prefab` |
| Screen prefabs | `Assets/Project/UI/Screens/*.prefab` |
| Mascot presets | `Assets/Project/UI/Mascot/*.prefab` |
| Vector art (SVG → sprite) | `Assets/Project/UI/Vectors/{Icons,Art,Mascot,Strokes}` |
| Preview scene, every screen under a 540×1080 canvas | `Assets/Project/UI/DesignPreview.unity` |
| TMP fonts (Prompt, Noto Sans Thai Looped, Charmonman) | `Assets/Project/Fonts/Resources/Fonts & Materials` |
| Views: generated screens/components with the game's View scripts | `Assets/Project/UI/Views` (items in `Views/Items`, popup parts in `Views/Popup`) |
| Runtime scripts | `Assets/Project/Scripts/UI/DesignSystem` |
| Importer and views builder | `Assets/Project/Scripts/Editor/DesignSystem` |

## How the "constructor" works

Three layers, from smallest to biggest:

1. **Tokens.** `DesignTheme` holds named colors (the Penpot library: *Ink*, *Royal indigo*, *Rice paper*…, plus *White* and the tone colors) and fonts per family/weight (`Prompt/SemiBold`, `NotoSansThaiLooped/Medium`…).
   Graphics reference a token through `ThemeColor` (token + alpha); texts reference a font through `ThemeFont`.
   Change a token in the theme asset and every element using it updates in the Editor.
   The theme is editor-only: the resolved color and font are baked into the `Graphic`/`TMP_Text` of the prefab, so at runtime the theme is not loaded and not included in the build. `ThemeColor`/`ThemeFont` stay on the objects only as token markers.
2. **Components.** Every Penpot main component is a prefab. Within a group (`Button`, `IconButton`, `OptionCard`, `LessonNode`, `TabBar`…) the first component is the **base** and the others are **prefab variants** of it: `Button/Secondary`, `Ghost`, `Success`, `Danger` and `Primary Disabled` are variants of `Button/Primary`. A variant overrides what differs: colors, texts, sizes, extra layers (added objects) and missing layers (disabled objects).
   A component used inside another component is a **nested prefab** (e.g. `IconButton/Hint` inside `LessonTopBar`).
3. **Screens.** Screens contain nested instances of the components with overrides (texts, colors, visibility), just like instances in Penpot.

So editing `Button/Primary` (radius, height, label font) changes all buttons on all screens; editing a variant changes only that variant.

```mermaid
flowchart LR
    Theme[DesignTheme tokens] --> Base[Button/Primary]
    Base --> V1[Button/Success variant]
    Base --> V2[Button/Danger variant]
    IB[IconButton/Hint] --> TB[LessonTopBar]
    Base --> S1[Screen: Lesson · Select word]
    TB --> S1
    V1 --> S2[Screen: Lesson · Select — correct]
```

### Type scale

The design board is 540 units wide; a 6–6.1″ phone is about 393 pt wide, so 1 pt ≈ 1.37 design units.
Text sizes follow Apple HIG / Material minimums converted to design units:

| Role | Design units | ≈ pt on a 6″ phone |
|---|---|---|
| Caption, badge (smallest allowed) | 18 | 13 |
| Secondary text, labels | 20–21 | 15 |
| Phonetics, list rows | 22–23 | 16–17 |
| Body | 24 | 17.5 |
| Buttons, card titles | 26–28 | 19–20 |
| Screen titles | 30–38 | 22–28 |
| Large Thai words | 40–58 | 29–42 |

Don't use text smaller than 18 units. The lobby (section headers, lesson nodes, tab labels) is larger on purpose.

### Mapping Penpot → uGUI

| Penpot | Unity |
|---|---|
| Board with flex layout | `HorizontalLayoutGroup` / `VerticalLayoutGroup` (wrap → `FlowLayoutGroup`); `space-between` → `#spacer` children |
| Fixed / fill / auto sizing of a layout child | `LayoutElement` min/preferred size, flexible size, or the content's own size |
| Fill, radius | `#bg` child with `ProceduralImage` + `FreeModifier` |
| Drop shadow | `#shadow` child: blurred `ProceduralImage` (`FalloffDistance`) |
| Stroke | `#stroke` child: `ProceduralImage` with `BorderWidth`; dashed strokes are SVG sprites |
| Linear gradient | `Gradient2` effect |
| Text | `TextMeshProUGUI` + `ThemeFont` + `ThemeColor`; mixed styles become rich text tags; single-line texts in layouts get `LayoutNoShrink` so overflowing rows don't squeeze them |
| Icon, illustration, mascot (paths) | SVG file imported as a textured sprite; one-color icons are white and tinted by `ThemeColor` |
| Component instance | Nested prefab instance |

Children named `#…` are generated helpers. `DesignNode` keeps the Penpot shape id on every generated object.

Direct children of a screen are anchored to the nearest edge (top, bottom or stretched) so the 540×1080 design adapts to other aspect ratios. The phone `StatusBar` mock-up from the design is imported disabled.

## Updating the design

The Penpot file is downloaded as JSON through the Penpot API with a **personal access token**, no browser session is needed.

1. Once: create a token in Penpot (your avatar → **Your account → Access tokens → Generate new token**) and save it with **Chang → Design System → Set Penpot Access Token…**. It is kept in `Design/penpot-token.txt`, which git ignores (or set the `PENPOT_ACCESS_TOKEN` environment variable). When the token expires, the download asks for a new one.
2. **Chang → Design System → Download and Import from Penpot** downloads the file into `Design/chang-penpot.json` and imports it. **Download from Penpot** only downloads; **Re-import last Penpot JSON** imports the downloaded file again.
3. **Chang → Design System → Build Views**.

From the terminal (the same token): `python3 Tools/Penpot/download.py`. `Design/*.json` is git-ignored: the export is ~20–35 MB and can always be taken again from Penpot. A download that is not a valid file export (an error, an expired token) never replaces the last good JSON.

The import updates prefabs in place: objects are matched by `DesignNode` id, so components and children added by hand (scripts, extra objects) survive, and shapes removed from the design are removed (or disabled inside nested prefabs). The preview scene is regenerated every time — don't put anything in it.

Rules for the Penpot file that keep the import clean:

- Reuse elements as **components**, not copies. Copies become separate objects; only components give the shared prefab. For example, the tab item inside `TabBar` and the chevron buttons inside `SectionHeader` are plain frames now.
- Keep variants of one component in one group (`Chang DS / Button / …`) with the same layer structure, so they become prefab variants.
- Use library colors. Other colors stay raw values and are not themeable.
- Name icons `icon / <name>`: they get stable file names in `Vectors/Icons`.

## Views: the game logic on the design

Generated prefabs (`Components`, `Screens`) are never edited by hand. The game uses **views**: prefab variants of them in `Assets/Project/UI/Views` with the existing View scripts (`BookVocabularyView`, `SelectWordView`, `CToggle`, `GameBookItem`…) attached and wired. A design re-import changes the look of the views; their scripts and references stay.

The views are built by **Chang → Design System → Build Views** (`DesignViewsBuilder`). It is repeatable: run it again after a re-import, or after changing the builder. Things the builder does to a design screen:

- hides the parts that the game draws elsewhere (the tab bar is one for all tabs in `MainUI`, the lesson top bar and Check button are in `GameOverlay`) and the sample content of lists;
- makes long screens scrollable (`ScrollRect` on the screen, content grows with `ContentSizeFitter`);
- puts runtime content in place of design placeholders (a sprite `Image` over the sample illustration);
- adds `Button`/`Toggle` to the design frames the user taps;
- hides parts that have no data yet (see below).

**Use Views In Scenes** (`DesignViewsSceneSetup`) put the views into `Game.unity` and `Bootstrap.unity` and rewired `GameInstaller` and `PopupManager`. It was a one-time step; the scenes reference the view prefabs, so rebuilding the views needs no scene changes. **Use Login View In Bootstrap** did the same for the login (`ProjectInstaller` finds the `LogInView` in the scene).

The import disables (does not delete) a nested component copy that the design moved or removed, and the builder's `Q` paths find hidden objects too. A builder path must therefore follow the design's current hierarchy: the Account card's Close moved from `Header` to the card root, and the view kept wiring the hidden copy, so the visible X did nothing (#136).

### Screen data

| Where | Shows | Source |
|---|---|---|
| Lesson top bar | progress | lesson questions answered correctly ÷ lesson questions (`PagesState`); demonstrations and the generated match words don't count |
| Section header | `62% · 6 lessons`, bar | mean lesson progress of the section (the book controllers) |
| Section header | title, Thai title | localization keys `Section.<Key>` and `Section.<Key>.Learn`; without them the raw key is shown and the Thai title is hidden |
| Lesson complete | Words · Mastery · Accuracy | from the lesson log: played word keys; mean mark of the played keys after the lesson ÷ max mark; correct answers ÷ answers |
| Repeat | Words · Sentences · Answers | played words and sentences; answers kept in their logs (the last `LOG_LIMIT` of each key, so not the all-time total) |
| Repeat due card | `18 words · 4 sentences`, `next batch in 4 h` | `RepetitionService.GetSummary`: due keys, time until the next not-due key becomes due (hidden when every key is due) |
| Streak chip (`Words` / `Sentences` header) | active streak count (always shown, including `0`, non-interactive) | `DailyActivityService.GetCurrentStreak` (`ProfileData.StreakDays` / `LastLessonLocalDate`, local calendar date) |
| Phrase of the day (`Sentences` preview card) | localized caption, Thai phrase, phonetics, localized translation | `PhraseOfTheDayService.GetPhraseOfTheDay` (FNV-1a-sorted deterministic daily pick, `SentenceGenderHelper` gender variant, base replaceable word) |
| Profile `StreakCard` & `DailyGoal` | streak count + localized `day streak`, localized `Daily goal`, `{completed} / 3 lessons`, fill bar | `DailyActivityService` (`DAILY_GOAL_LESSONS = 3`, clamped progress bar) |

### Login

`LoginView` (built by `BuildLogin`) carries `LogInView` of the `DMZ.Legacy.LoginScreen` submodule. The design draws only the first step (sign in with a name / continue as a guest); the signed-in panel is the design's `AccountCard / Default` (title and ✕ in the top row, Delete account and Log out below, so ✕ is never over Delete) with `AccountCard / Confirm` for the deletion (`Confirm` includes a vertical `ContentSizeFitter` and a hidden wrapping `ConfirmStatusLbl` between `Body` and `Buttons` for delete errors); the name and password form is a card made of the design components: the Dialog card, TextField, the Segmented control (Log in / Sign up, painted after the toggles by `ToggleSelection`) and buttons. Server status messages are localized via `LocalizationService` through the formatter passed to `LogInView.Init` (with English fallbacks until added to `Lobby`), while input validation hints stay in the submodule.

### Texts

Design texts are localized with `LocalizedTMPText` and keys in the `Lobby` sheet (`Lobby.*`, `Lesson.*`, `Login.*`, `Section.*`). A key that is not in the sheet yet shows the English text from the builder or the design, so new keys can be added to the sheet later.

### Element states come from the design

Penpot draws element states as component variants. `DesignStates` switches an element between them at runtime: each state references its variant prefab and `Apply(state)` copies the look (colors, sprites, borders, opacity, visibility) from it. So a state changed in Penpot changes the game after a re-import, without code.

| Element | States (variants) | Switched by |
|---|---|---|
| Answer option (`Items/OptionToggle`) | OptionCard Default, Selected, Correct, Wrong | `CToggle` |
| Match tile (`Items/MatchToggle`) | MatchTile Default, Selected, Matched, Wrong | `CToggle` |
| Sentence chips (`Items/ChipToggle`, `ChipFixedToggle`) | WordChip Default, Placed / Fixed | `CToggle` |
| Lesson in the book (`Items/LessonItem`) | LessonNode New, Score 0…100pct | `GameBookItem.SetProgress` (mark sum of the lesson) |
| Section header (`Items/SectionHeader`) | SectionHeader Expanded, Collapsed | the chevron; collapsing hides the lessons |
| Tab bar (`MainUI`) | TabBar Words, Sentences, Repeat, Profile | `MainUiView` |
| Feedback sheet (`GameOverlay`) | FeedbackSheet Correct, Wrong | `PagesContinueView` |
| Result row (`Items/ResultRow`) | ResultRow Up, Down | `ResultItem` |

Groups without variants (Repeat mode segments, politeness options, mascot editor tabs and tiles) use `DesignSelection`: it takes the look of the item drawn as selected and of an item drawn as normal and paints the selection.
Helper layers (`#bg`, `#stroke`…) are matched by name and content layers by order, and a layer the look doesn't have is hidden — so the selected tab loses its outline and only the selected tile shows the check mark.
`DesignSelection` and `DesignStates` ignore runtime-generated `TMP_SubMeshUI` children so fallback glyphs (for example `·` in Thai text or Cyrillic in `Prompt` labels) remain visible across repaints.

### Mascot

The mascot is drawn at runtime, not from the imported SVG sprites, because the player combines 9 parts × 20 options (`Scripts/Game/Mascot`):

- `MascotLook` (in `ProfileData`) is an option index per part (`MascotPart`: head colour, ears, eyes, tusks, tusk colour, forehead mark, blush, blush colour, hat).
- `MascotCatalog` holds the option names and colors; `MascotSvg` is a C# port of the generator the Penpot page "Redesign · Mascot" was drawn with, so the game draws exactly the design's options.
- `MascotRenderer` turns the SVG into a texture with Unity's built-in vector graphics module (tessellation → antialiased render texture → `Texture2D`, ~10–20 ms per picture). `MascotImage` shows it on a `RawImage` at the pixel size of its rect and renders again only when the look or the size changes, at most 3 pictures per frame.

To change the options, change the generator in Penpot and `MascotSvg`/`MascotCatalog` together.

**Mascot editor** (`MascotEditorController` / `MascotEditorView`) is built from the screen "Profile · Mascot — Hat" (the other tab screens only show other grids) and lives in `MainUI` over the tabs. The profile opens it with the pencil on the avatar or the "My mascot" row. Tabs switch the part (the row swipes sideways, `HorizontalDragScroll`), the grid shows 20 options of the part (color parts as swatches), the preview follows every change, Random rolls a full combination. Save writes the look to the profile (`ProfileService.SaveProfileDataAsync`), Back drops the changes. The profile header shows the saved mascot.

### Screen size

The new canvases are 540×1080 design units in *Expand* mode: the whole design always fits, a taller phone gets more height. On wide screens (landscape, tablets, WebGL) `WidthLimiter` keeps the column centered and at most 600 units wide.

### Not connected yet

The design shows these, the game has no data or logic for them yet (step 3). They are hidden or left static in the views:

- Word detail sheet (#85), dialogues (#88), alphabet (#89).
- The "Chang" chip in the mascot editor is static: the mascot is the player, it has no own name. Texts of the mascot editor are English · Thai from the design, without localization keys.
- The lesson number on the result screen ("Lesson complete" is shown).

## Tests

EditMode tests live in `Assets/Project/Tests/EditMode` (`Chang.Tests.EditMode`). The game code has no asmdef, so the tests read the generated view prefabs through `SerializedObject`. Run them with `unity test <project> --mode EditMode` or in Window → General → Test Runner. `LoginViewPrefabTests` checks the account-view buttons and delete-confirmation error label/layout after a rebuild; `LobbyActivityViewsPrefabTests` checks the Words/Sentences streak chip, Sentences Phrase of the day card, and Profile streak/daily goal cards after a rebuild; `LoginViewStatusTests` checks `LogInView` status routing, clearing, and response formatting in EditMode. `DynamicFontAssetTests` checks that the dynamic font assets are committed fully cleared and that the removed `PromptLightThai` font is not referenced (see [Fonts](#fonts)). `DesignSystemSubMeshTests` checks that `DesignSelection` and `DesignStates` keep runtime `TMP_SubMeshUI` fallback children active across repaints. `TmpFontFeaturesTests` checks that `TMP Settings.asset` and all TMP text components in prefabs and scenes enable `kern`, `mark`, and `mkmk` with no unintended `m_ActiveFontFeatures` overrides, and that `PenpotUiBuilder.EnsureFontFeatures` preserves them (see [Active font features](#active-font-features)). `LanguageFontCoverageTests` checks that every enabled language name and every enabled localization CSV column is covered by the configured TMP font and global fallback chain, and that no global fallback font contains Cyrillic.

## Fonts

Prompt (UI text), Noto Sans Thai Looped (Thai text, falls back to Prompt for Latin) and Charmonman (decor) are under the SIL Open Font License; the license files are next to the TTFs in `Assets/Project/Fonts`.

### Dynamic font assets

The TMP font assets in `Assets/Project/Fonts/Resources/Fonts & Materials` and TMP's `LiberationSans SDF - Fallback` are **dynamic**: TMP rasterizes a glyph from the TTF the first time a text uses it, in the Editor and in builds. They are committed **fully cleared** (no glyphs, no font feature records, a 1x1 atlas), see [#155](https://github.com/DeMoZ/Chang/issues/155).

- `DynamicFontAssetCleaner` (`Assets/Project/Scripts/Editor/Build/`) clears every dynamic font asset under `Assets/` that has **Clear Dynamic Data On Build** on, font feature tables included, when the Editor quits and before every player build, and saves only the assets that changed. TMP's own clearing keeps the font feature tables, which grow with whatever a session renders; that made every Editor session rewrite the fonts.
- While the Editor runs, the font files can show as modified (for example after **File > Save Project**); the next quit writes them back. Don't commit font assets from a running Editor: `DynamicFontAssetTests` fails when a dynamic font asset is committed with data.
- Thai vowel and tone marks are positioned with font features that TMP reads from the TTF for each glyph it adds. Keep **Get Font Features at Runtime** (TMP Settings) and **Get Font Features** (each font asset) on.
- None of the project fonts has Cyrillic. Russian text falls back to TMP's default font `LiberationSans SDF` and its dynamic `LiberationSans SDF - Fallback`.
- A new dynamic font asset needs **Clear Dynamic Data On Build** on; commit it after opening and quitting the Editor once.
- The old `PromptLightThai SDF` (Prompt Light, `Assets/Project/Fonts/Prompt/Thai/`) was removed in #155. The older prefabs in `Assets/Project/Prefabs/` that used it now use `Prompt-Regular SDF` with its own material; the design system has no Light weight.

### Active font features

`Assets/TextMesh Pro/Resources/TMP Settings.asset` and all serialized TextMesh Pro text components enable `kern`, `mark`, and `mkmk` (`m_ActiveFontFeatures: 6e72656b6b72616d6b6d6b6d`, with `liga` kept off) so Thai tone marks lift above upper vowels instead of overlapping them. `PenpotUiBuilder.EnsureFontFeatures` and `DesignViewsBuilder` preserve these features on regeneration without adding spurious prefab overrides, including on texts under inactive parents such as `StatusBar`.

### Fallback fonts (CJK and Lao)

`Assets/TextMesh Pro/Resources/TMP Settings.asset` lists five global dynamic fallback font assets in `m_fallbackFontAssets` (order: SC → TC → JP → KR → Lao), backed by SIL Open Font License Noto Sans TTFs in `Assets/Project/Fonts/Fallback/` (`OFL.txt` included alongside them):

- `NotoSansSC-Fallback SDF.asset` (`NotoSansSC-Regular-Subset.ttf`, 548 code points / 567 glyphs, 147,264 B raw / 95,344 B Brotli)
- `NotoSansTC-Fallback SDF.asset` (`NotoSansTC-Regular-Subset.ttf`, 209 code points / 210 glyphs, 79,228 B raw / 50,479 B Brotli)
- `NotoSansJP-Fallback SDF.asset` (`NotoSansJP-Regular-Subset.ttf`, 256 code points / 537 glyphs, 161,512 B raw / 79,789 B Brotli)
- `NotoSansKR-Fallback SDF.asset` (`NotoSansKR-Regular-Subset.ttf`, 380 code points / 381 glyphs, 58,348 B raw / 29,188 B Brotli)
- `NotoSansLao-Fallback SDF.asset` (`NotoSansLao-Regular.ttf`, full static Regular instanced `wdth=100,wght=400`, 421 code points / 464 glyphs, 48,264 B raw / 24,128 B Brotli)

Key rules and measured impact:

- **Script ownership:** the four CJK subsets exclude every code point already covered by `Prompt`, `NotoSansThaiLooped`, and `LiberationSans`, and are mutually disjoint. All five fallback TTFs contain zero Cyrillic (`U+0400`–`U+04FF`), so Russian continues to resolve to `LiberationSans SDF - Fallback`. `LanguageFontCoverageTests.GlobalFallbackFonts_DoNotOverlapCyrillic` enforces this.
- **Dynamic clearing (#155):** all five SDF assets are dynamic, have **Clear Dynamic Data On Build**, **Multi Atlas Textures**, and **Get Font Features** enabled, are committed fully cleared (1×1 atlas, empty tables), and are listed in `DynamicFontAssetTests.KnownFonts` (15 assets total).
- **WebGL size impact:** measured Development `.data` grew from `13,761,210 B` to `14,118,938 B` (**+357,728 B / +349.3 KB uncompressed**; the five TTFs total `494,616 B` raw and `278,928 B` / ~272 KB Brotli standalone). The exact Release `.data.br` delta will be confirmed during the `dev.kruchaang.win` check. All five dynamic SDF assets ship at `1.9 kb` each in the build report.
- **Regenerating subsets:** after downloading updated sheets from Google Sheets or changing enabled languages in `LanguagesConfig.asset`, run `python3 Tools/Fonts/subset_fallbacks.py` (uses `hb-subset`), verify with `python3 Tools/Fonts/subset_fallbacks.py --check`, and run `LanguageFontCoverageTests` in EditMode. No SDF asset recreation is needed as long as the TTF GUIDs stay unchanged.
- **Disabled Hindi (`हिन्दी`):** kept `Enabled: 0` and excluded from standard TMP fallback fonts because Devanagari requires Indic complex text shaping (reordering left-side vowel `ि` U+093F and forming the `न्द` conjunct via Unity 6's HarfBuzz-based Advanced Text Generator).
