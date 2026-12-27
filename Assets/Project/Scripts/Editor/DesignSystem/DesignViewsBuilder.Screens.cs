using System.Collections.Generic;
using System.Linq;
using Chang.Mascot;
using Chang.GameBook;
using Chang.Sentences;
using Chang.UI;
using Chang.UI.DesignSystem;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Chang.Editor.DesignSystem
{
    public static partial class DesignViewsBuilder
    {
        // Section header colors of "Words · Book", used in turn for the sections.
        private static readonly string[] SectionColors = { "#2f3c9e", "#14916b", "#d9487a", "#b87a0e", "#3a73d6", "#8b57d1", "#0e8a8a" };

        // ---- main screen with tabs ------------------------------------------------------------------------

        private static void BuildMainUi(Items items)
        {
            var vocabulary = BuildBook<BookVocabularyView>("Words - Book", "BookVocabularyView", items, "Lobby.Tab.Words", null);
            var sentences = BuildBook<BookSentencesView>("Sentences - Book", "BookSentencesView", items, "Lobby.Tab.Sentences", "Content|Preview");
            var repetition = BuildRepetition(items);
            var profile = BuildProfile();
            var mascotEditor = BuildMascotEditor();
            var wordDetailSheet = BuildWordDetailSheet();

            BuildPrefab($"{ViewsRoot}/MainUI.prefab", root =>
            {
                var content = CanvasRoot(root, out var column);

                var tabs = Child(content, "Tabs", 0);
                Stretch(tabs);
                foreach (var tabView in new[] { vocabulary, sentences, repetition, profile })
                {
                    Stretch(Instance(tabView, tabs, tabView.name));
                }

                var tabBar = Instance(Component("TabBar/Words"), content, "TabBar");
                AnchorBottom(tabBar, DesignSize(Component("TabBar/Words")).y, 0f);

                // Full screen over the tabs and the tab bar, opened from the profile.
                var editor = Instance(mascotEditor, content, mascotEditor.name);
                Stretch(editor);
                editor.SetAsLastSibling();
                Hide(editor);

                var sheet = Instance(wordDetailSheet, root.transform, wordDetailSheet.name);
                Stretch(sheet);
                sheet.SetAsLastSibling();
                Hide(sheet);
                var group = GetOrAdd<ToggleGroup>(tabBar);
                group.allowSwitchOff = false;
                var states = States(tabBar.gameObject, "TabBar", new[] { "Words", "Sentences", "Repeat", "Profile" }, "Words");

                TabToggle Tab(string name, string key)
                {
                    var t = Q(tabBar, $"Tab / {name}");
                    var toggle = ToggleOn(t);
                    toggle.group = group;
                    var label = Q(t, "Label");
                    Localize(label, key);
                    FitWidth(label, DesignSize(Component("TabBar/Words")).x / 4f - 12f);
                    var tabToggle = GetOrAdd<TabToggle>(t);
                    Set(tabToggle, ("_toggle", toggle), ("_word", label.GetComponent<TMP_Text>()));
                    return tabToggle;
                }

                var view = GetOrAdd<MainUiView>(root);
                Set(view,
                    ("content", column),
                    ("toggleGroup", group),
                    ("vocabularyToggle", Tab("Words", "Lobby.Tab.Words")),
                    ("sentencesToggle", Tab("Sentences", "Lobby.Tab.Sentences")),
                    ("repetitionToggle", Tab("Repeat", "Lobby.Tab.Repeat")),
                    ("profileToggle", Tab("Profile", "Lobby.Tab.Profile")),
                    ("tabBarStates", states));
            });
        }

        /// <summary>
        /// Canvas (540×1080 design units, expanded to fit any screen), background, safe area and a centered column
        /// of limited width for landscape screens. Returns the column content.
        /// </summary>
        private static RectTransform CanvasRoot(GameObject root, out RectTransform column)
        {
            var canvas = GetOrAdd<Canvas>(root);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.TexCoord2 |
                                              AdditionalCanvasShaderChannels.TexCoord3;
            ConfigureScaler(GetOrAdd<CanvasScaler>(root));
            GetOrAdd<GraphicRaycaster>(root);

            var background = Child(root.transform, "Background", 0);
            Stretch(background);
            var bgImage = GetOrAdd<Image>(background);
            bgImage.color = PenpotDocument.ParseColor("#fbf6ec");
            bgImage.raycastTarget = false;

            var safeArea = Child(root.transform, "SafeArea", 1);
            Stretch(safeArea);
            GetOrAdd<SafeArea.SafeArea>(safeArea);

            column = Child(safeArea, "Column", 0);
            GetOrAdd<WidthLimiter>(column);
            return column;
        }

        public static void ConfigureScaler(CanvasScaler scaler)
        {
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(540f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        }

        /// <summary>A vocabulary or sentences book: the design screen made scrollable, sections created by the view.</summary>
        private static GameObject BuildBook<TView>(string screen, string name, Items items, string titleKey, string extraToHide) where TView : BookView
        {
            return BuildVariant(Screen(screen), $"{ViewsRoot}/{name}.prefab", root =>
            {
                var content = (RectTransform)Q(root, "Content");
                Hide(root, $"Chang DS / TabBar / {(typeof(TView) == typeof(BookSentencesView) ? "Sentences" : "Words")}");
                HideAll(content.Cast<Transform>().Where(t => t.name.StartsWith("Chang DS") || t.name.StartsWith("Section ·")));
                Hide(root, "Content|Header|StreakChip");
                if (extraToHide != null)
                {
                    Hide(root, extraToHide);
                }

                Localize(Q(root, "Content|Header|Titles|Title"), titleKey);
                var scroll = Scroll(root, content, TabBarClearance);

                var sectionsColors = new Gradient();
                sectionsColors.SetKeys(
                    SectionColors.Select((hex, i) => new GradientColorKey(PenpotDocument.ParseColor(hex), i / (float)(SectionColors.Length - 1))).ToArray(),
                    new[] { new GradientAlphaKey(1f, 0f) });
                var markColors = new Gradient();
                markColors.SetKeys(new[]
                {
                    new GradientColorKey(PenpotDocument.ParseColor("#e04f4a"), 0f),
                    new GradientColorKey(PenpotDocument.ParseColor("#e3a21a"), 0.5f),
                    new GradientColorKey(PenpotDocument.ParseColor("#14916b"), 1f)
                }, new[] { new GradientAlphaKey(1f, 0f) });

                var view = GetOrAdd<TView>(root);
                Set(view,
                    ("scrollRect", scroll),
                    ("sectionBlockPrefab", items.SectionBlock),
                    ("rowPrefab", items.Row),
                    ("sectionPrefab", items.Section),
                    ("upLessonPrefab", items.Lesson),
                    ("downLessonPrefab", items.Lesson),
                    ("content", content),
                    ("sectionsColors", sectionsColors),
                    ("lessonMarkColors", markColors),
                    ("lessonPathOffsets", LessonPathOffsets));
            });
        }

        private static GameObject BuildRepetition(Items items)
        {
            return BuildVariant(Screen("Repeat"), $"{ViewsRoot}/RepetitionView.prefab", root =>
            {
                var content = (RectTransform)Q(root, "Content");
                Hide(root, "Chang DS / TabBar / Repeat");
                HideAll(Children(content, "Chang DS / LogItem"));
                var stats = Q(root, "Content|Stats");
                Show(stats);
                var dueCard = Q(root, "Content|Chang DS / DueCard");
                Show(Q(dueCard, "Title"));
                Show(Q(dueCard, "Next"));

                Localize(Q(root, "Content|Header|Titles|Title"), "Lobby.Repetition.Title");
                Localize(Q(root, "Content|Recent answers"), "Lobby.Repetition.RecentAnswers");
                Localize(Q(stats, "Chang DS / StatTile / Words|Label"), "Lobby.Repetition.Words");
                Localize(Q(stats, "Chang DS / StatTile / Sentences|Label"), "Lobby.Repetition.Sentences");
                // The value is the answers kept in the logs (the recent ones of every key), not the questions.
                Localize(Q(stats, "Chang DS / StatTile / Questions|Label"), "Lobby.Repetition.Answers", "Answers");
                Localize(Q(dueCard, "Caption"), "Lobby.Repetition.ReadyToReview");
                Localize(Q(dueCard, "Start|Label"), "Lobby.Repetition.ReviewNow");

                var log = Child(content, "Log");
                var logLayout = GetOrAdd<VerticalLayoutGroup>(log);
                logLayout.childControlWidth = logLayout.childControlHeight = true;
                logLayout.childForceExpandWidth = true;
                logLayout.childForceExpandHeight = false;
                logLayout.spacing = 12f;
                var logElement = GetOrAdd<LayoutElement>(log);
                logElement.flexibleWidth = 1f;

                Scroll(root, content, TabBarClearance);

                var segmented = Q(root, "Content|Chang DS / Segmented / Repeat mode");
                var segments = new[] { "Words", "Sentences", "Mixed" }.Select(n => (RectTransform)Q(segmented, n)).ToList();
                foreach (var segment in segments)
                {
                    ButtonOn(segment);
                }

                Localize(Q(segments[0], "Words"), "Lobby.Repetition.Words");
                Localize(Q(segments[1], "Sentences"), "Lobby.Repetition.Sentences");
                Localize(Q(segments[2], "Mixed"), "Lobby.Repetition.Mixed");

                var selection = GetOrAdd<DesignSelection>(segmented);
                Set(selection, ("_items", Objects(segments)), ("_designSelectedIndex", 0), ("_designNormalIndex", 1));

                var review = ButtonOn(Q(root, "Content|Chang DS / DueCard|Start"));

                var view = GetOrAdd<RepetitionView>(root);
                Set(view,
                    ("questions", null),
                    ("words", null),
                    ("sentences", null),
                    ("logContainer", log),
                    ("overviewLogItemPrefab", items.LogItem),
                    ("repeatWordsBtn", null),
                    ("repeatSentencesBtn", null),
                    ("repeatMixedBtn", null),
                    ("modeSelection", selection),
                    ("reviewBtn", review),
                    ("wordsValue", Q<TMP_Text>(stats.gameObject, "Chang DS / StatTile / Words|Value")),
                    ("sentencesValue", Q<TMP_Text>(stats.gameObject, "Chang DS / StatTile / Sentences|Value")),
                    ("questionsValue", Q<TMP_Text>(stats.gameObject, "Chang DS / StatTile / Questions|Value")),
                    ("dueTitle", Q<TMP_Text>(dueCard.gameObject, "Title")),
                    ("nextDueText", Q<TMP_Text>(dueCard.gameObject, "Next|Next")),
                    ("nextDueRoot", Q(dueCard, "Next").gameObject));
            });
        }

        private static GameObject BuildProfile()
        {
            return BuildVariant(Screen("Profile"), $"{ViewsRoot}/ProfileView.prefab", root =>
            {
                var content = (RectTransform)Q(root, "Content");
                Hide(root, "Chang DS / TabBar / Profile");
                // No data for streak and daily goal yet.
                Hide(root, "Content|Cards");
                var editMascot = Q(root, "Content|Hero|Avatar|EditMascot");
                editMascot.gameObject.SetActive(true);
                var avatar = MascotPicture(Q(root, "Content|Hero|Avatar|Circle|Mascot / Chang"), MascotFraming.Face);
                var rows = Q(root, "Content|Rows");
                var nameRows = Children(rows, "Chang DS / ProfileRow / Name").ToList();
                // The first "Name" row of the design is "My mascot", the second one is the name.
                var mascotRow = nameRows[0];
                mascotRow.gameObject.SetActive(true);
                var nameRow = nameRows[1];
                var languageRow = Q(rows, "Chang DS / ProfileRow / Language");
                Scroll(root, content, TabBarClearance);

                var logout = Q(root, "Content|Chang DS / Button / Ghost");
                Localize(Q(logout, "Label"), "Lobby.Profile.LogOut");
                Localize(Q(mascotRow, "Label"), "Lobby.Profile.MyMascot");
                Localize(Q(mascotRow, "Value"), "Lobby.Profile.Customize");
                Localize(Q(nameRow, "Label"), "Lobby.Profile.Name");
                Localize(Q(languageRow, "Label"), "Lobby.Profile.InterfaceLanguage");

                var card = Q(root, "Content|Chang DS / PolitenessCard");
                var options = Q(card, "Options");
                Localize(Q(card, "Caption"), "Lobby.Profile.SpeakingAs");
                Localize(Q(card, "Hint"), "Lobby.Profile.PolitenessHint");
                var selection = GetOrAdd<DesignSelection>(card);
                Set(selection, ("_items", Objects(new[] { (RectTransform)Q(options, "Male"), (RectTransform)Q(options, "Female") })),
                    ("_designSelectedIndex", 0), ("_designNormalIndex", 1));

                var nameText = Q(root, "Content|Hero|Name").Cast<Transform>().First().GetComponent<TMP_Text>();

                var view = GetOrAdd<ProfileView>(root);
                Set(view,
                    ("logoutBtn", logout.GetComponent<Button>()),
                    ("userNameText", Q<TMP_Text>(nameRow.gameObject, "Value")),
                    ("userNameTitle", nameText),
                    ("userIdText", null),
                    ("changeNameBtn", ButtonOn(nameRow)),
                    ("genderText", null),
                    ("changeGenderBtn", ButtonOn(card)),
                    ("languageText", Q<TMP_Text>(languageRow.gameObject, "Value")),
                    ("changeLanguageBtn", ButtonOn(languageRow)),
                    ("genderSelection", selection),
                    ("mascotImage", avatar),
                    ("editMascotBtns", Objects(new[] { ButtonOn(editMascot), ButtonOn(mascotRow) })));
            });
        }

        /// <summary>The mascot editor, built from the design screen of its Hat tab (every tab looks the same, only the grid differs).</summary>
        private static GameObject BuildMascotEditor()
        {
            return BuildVariant(Screen("Profile - Mascot - Hat"), $"{ViewsRoot}/MascotEditorView.prefab", root =>
            {
                foreach (var part in new[] { "Top", "Preview", "Tabs", "Caption", "Grid" })
                {
                    RemoveStatusBarOffset((RectTransform)Q(root, part));
                }

                // The mascot name is not editable yet.
                Hide(root, "Preview|Name|icon / edit");
                var preview = MascotPicture(Q(root, "Preview|Mascot"), MascotFraming.Full);

                // Tabs in the order of MascotPart; the design draws the Hat tab selected.
                var tabs = Q(root, "Tabs");
                var tabItems = new[] { "head", "ears", "eyes", "tusks", "tuskColor", "mark", "blush", "blushColor", "hat" }
                    .Select(n => (RectTransform)Q(tabs, $"Tab / {n}"))
                    .ToList();
                var stroke = Q(tabItems[0], PenpotUiBuilder.StrokeName);
                foreach (var tab in tabItems)
                {
                    // The selected tab is drawn without the outline, it needs one when it is not selected.
                    if (tab.Find(PenpotUiBuilder.StrokeName) == null)
                    {
                        var copy = Object.Instantiate(stroke.gameObject, tab, false);
                        copy.name = PenpotUiBuilder.StrokeName;
                        copy.transform.SetSiblingIndex(stroke.GetSiblingIndex());
                        copy.SetActive(false);
                    }

                    ButtonOn(tab);
                }

                var partSelection = GetOrAdd<DesignSelection>(tabs);
                Set(partSelection, ("_items", Objects(tabItems)), ("_designSelectedIndex", tabItems.Count - 1), ("_designNormalIndex", 0));
                var partsScroll = GetOrAdd<HorizontalDragScroll>(tabs);

                // Option tiles; the design draws the second one selected, only it has the check mark.
                var grid = Q(root, "Grid");
                var options = Children(grid, "Option ").OrderBy(t => int.Parse(t.name.Substring("Option ".Length))).Cast<RectTransform>().ToList();
                var check = Q(options[1], "Check");
                var images = new List<MascotImage>();
                foreach (var option in options)
                {
                    ButtonOn(option);
                    if (option.Find("Check") == null)
                    {
                        // Hidden like on the tile drawn as normal; DesignSelection shows it on the selected tile.
                        var copy = Object.Instantiate(check.gameObject, option, false);
                        copy.name = "Check";
                        copy.SetActive(false);
                    }

                    images.Add(MascotPicture(Q(option, "Mascot"), MascotFraming.Face));
                }

                var optionSelection = GetOrAdd<DesignSelection>(grid);
                Set(optionSelection, ("_items", Objects(options)), ("_designSelectedIndex", 1), ("_designNormalIndex", 0));

                // Taps must not reach the profile under the editor.
                Q<Graphic>(root, PenpotUiBuilder.BackgroundName).raycastTarget = true;

                var view = GetOrAdd<MascotEditorView>(root);
                Set(view,
                    ("backBtn", Q<Button>(root, "Top|Chang DS / IconButton / Back")),
                    ("randomBtn", ButtonOn(Q(root, "Top|Random"))),
                    ("saveBtn", Q<Button>(root, "Chang DS / Button / Primary")),
                    ("preview", preview),
                    ("partSelection", partSelection),
                    ("partsScroll", partsScroll),
                    ("partText", Q<TMP_Text>(root, "Caption|Hat · หมวก")),
                    ("optionText", Q<TMP_Text>(root, "Caption|2 / 20 · Ngob · Thailand")),
                    ("optionSelection", optionSelection),
                    ("optionImages", Objects(images)));
            });
        }

        private static GameObject BuildWordDetailSheet()
        {
            return BuildPrefab($"{ViewsRoot}/WordDetailSheetView.prefab", root =>
            {
                var scrim = Blocker(root.transform, "Scrim", 0);
                scrim.color = Q<Graphic>(Screen("Repeat - Word detail (new)"), "Content|Scrim").color;
                var scrimBtn = ButtonOn(scrim.transform);
                scrimBtn.transition = Selectable.Transition.None;

                var safeArea = Child(root.transform, "SafeArea", 1);
                Stretch(safeArea);
                GetOrAdd<SafeArea.SafeArea>(safeArea);

                var column = Child(safeArea, "Column", 0);
                GetOrAdd<WidthLimiter>(column);

                var sheet = Instance(Component("WordDetailSheet/WordDetailSheet"), column, "Sheet");
                sheet.anchorMin = new Vector2(0f, 0f);
                sheet.anchorMax = new Vector2(1f, 0f);
                sheet.pivot = new Vector2(0.5f, 0f);
                sheet.anchoredPosition = Vector2.zero;
                sheet.sizeDelta = new Vector2(0f, sheet.sizeDelta.y);

                var fitter = GetOrAdd<ContentSizeFitter>(sheet);
                fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
                fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

                Q<Graphic>(sheet.gameObject, PenpotUiBuilder.BackgroundName).raycastTarget = true;
                Hide(sheet, "Tones");

                var grabber = Q(sheet, "Grabber");
                var grabberGraphic = grabber.GetComponent<Graphic>();
                var grabberBtn = ButtonOn(grabber);
                grabberBtn.transition = Selectable.Transition.None;
                if (grabberGraphic != null)
                {
                    grabberGraphic.raycastTarget = true;
                    grabberGraphic.raycastPadding = new Vector4(-40f, -16f, -40f, -16f);
                    grabberBtn.targetGraphic = grabberGraphic;
                }

                var thai = Q(sheet, "Thai");
                var phonetics = Q(sheet, "Phonetics");
                var translation = Q(sheet, "Translation");
                ConfigureSheetWrapText(thai);
                ConfigureSheetWrapText(phonetics);
                ConfigureSheetWrapText(translation);

                var meter = Q(sheet, "Stats|Mastery|MasteryMeter");
                var segments = meter.Cast<Transform>()
                    .Where(t => t.name.StartsWith("seg"))
                    .OrderBy(t => int.Parse(t.name.Substring(3)))
                    .Select(t => (t.Find(PenpotUiBuilder.BackgroundName) ?? t).GetComponent<Graphic>())
                    .ToList();

                var historyRoot = Q(sheet, "Stats|Last");
                var history = Q(historyRoot, "History");
                var dots = history.Cast<Transform>()
                    .Where(t => t.name.StartsWith("h"))
                    .OrderBy(t => int.Parse(t.name.Substring(1)))
                    .Select(t => (t.Find(PenpotUiBuilder.BackgroundName) ?? t).GetComponent<Graphic>())
                    .ToList();

                var view = GetOrAdd<WordDetailSheetView>(root);
                Set(view,
                    ("thaiText", thai.GetComponent<TMP_Text>()),
                    ("phoneticsText", phonetics.GetComponent<TMP_Text>()),
                    ("translationText", translation.GetComponent<TMP_Text>()),
                    ("masteryText", Q<TMP_Text>(sheet.gameObject, "Stats|Mastery|Mastery 6 / 10")),
                    ("meterSegments", Objects(segments)),
                    ("meterOnColor", segments[0].color),
                    ("meterOffColor", segments[segments.Count - 1].color),
                    ("historyRoot", historyRoot.gameObject),
                    ("historyText", Q<TMP_Text>(historyRoot.gameObject, "Last 7 answers")),
                    ("historyDots", Objects(dots)),
                    ("historyCorrectColor", dots[0].color),
                    ("historyWrongColor", dots[2].color),
                    ("playBtn", PlayStop(Q(sheet, "Actions|Chang DS / IconButton / Sound"))),
                    ("playSlowBtn", PlayStop(Q(sheet, "Actions|Chang DS / IconButton / Sound Slow"))),
                    ("scrimCloseBtn", scrimBtn),
                    ("grabberCloseBtn", grabberBtn));
            });
        }

        private static void ConfigureSheetWrapText(Transform text)
        {
            var noShrink = text.GetComponent<LayoutNoShrink>();
            if (noShrink != null)
            {
                noShrink.enabled = false;
            }

            var tmp = text.GetComponent<TMP_Text>();
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.alignment = TextAlignmentOptions.Center;

            var le = GetOrAdd<LayoutElement>(text);
            le.minWidth = -1f;
            le.preferredWidth = -1f;
            le.flexibleWidth = 1f;
        }

        /// <summary>A runtime-rendered mascot in place of the design's mascot picture (the frame keeps its size, its SVG sprite is hidden).</summary>
        private static MascotImage MascotPicture(Transform frame, MascotFraming framing)
        {
            Hide(Q(frame, PenpotUiBuilder.ImageName));
            var rt = Child(frame, "MascotImage");
            Stretch(rt);
            GetOrAdd<LayoutElement>(rt).ignoreLayout = true;
            var image = GetOrAdd<RawImage>(rt);
            image.raycastTarget = false;
            var mascot = GetOrAdd<MascotImage>(rt);
            Set(mascot, ("framing", (int)framing));
            return mascot;
        }

        // ---- lesson ---------------------------------------------------------------------------------------

        /// <summary>Top bar, Check button and the feedback sheet over the lesson pages.</summary>
        private static void BuildOverlay()
        {
            BuildPrefab($"{ViewsRoot}/GameOverlay.prefab", root =>
            {
                Stretch((RectTransform)root.transform);
                var column = Child(root.transform, "Column", 0);
                GetOrAdd<WidthLimiter>(column);

                var topBar = Instance(Component("LessonTopBar/LessonTopBar"), column, "TopBar");
                topBar.SetSiblingIndex(0);
                AnchorTop(topBar, DesignSize(Component("LessonTopBar/LessonTopBar")).y, 8f);
                var progress = FillBar(Q(topBar, "Progress"));

                var check = Instance(Component("Button/Primary"), column, "Check");
                AnchorBottom(check, 64f, 24f, 440f);
                Localize(Q(check, "Label"), "Lesson.Check", "Check");

                var blocker = Blocker(column, "Blocker");
                blocker.transform.SetSiblingIndex(check.GetSiblingIndex() + 1);

                var sheet = Instance(Component("FeedbackSheet/Wrong"), column, "Feedback");
                AnchorBottom(sheet, DesignSize(Component("FeedbackSheet/Wrong")).y, 0f);
                var title = Q<TMP_Text>(sheet.gameObject, "Head|Title");
                var states = States(sheet.gameObject, "FeedbackSheet", new[] { "Correct", "Wrong" }, "Correct", stateTexts: new[] { title });
                Localize(Q(sheet, "Chang DS / Button / Success|Label"), "Lesson.Continue", "Continue");
                Localize(Q(sheet, "Chang DS / Button / Danger|Label"), "Lesson.Continue", "Continue");
                var continueView = GetOrAdd<PagesContinueView>(sheet);
                Set(continueView,
                    ("_continueBtn", Q<Button>(sheet.gameObject, "Chang DS / Button / Success")),
                    ("_wrongContinueBtn", Q<Button>(sheet.gameObject, "Chang DS / Button / Danger")),
                    ("_info", Q<TMP_Text>(sheet.gameObject, "Answer|Meaning")),
                    ("_infoTitle", Q<TMP_Text>(sheet.gameObject, "Answer|Thai")),
                    ("_background", null),
                    ("_states", states));

                // Everything is shown by the lesson states; nothing is visible in the lobby.
                foreach (var hidden in new[] { topBar, check, (RectTransform)blocker.transform, sheet })
                {
                    Hide(hidden);
                }

                var view = GetOrAdd<GameOverlayView>(root);
                Set(view,
                    ("_topBar", topBar.gameObject),
                    ("_blocker", blocker.gameObject),
                    ("_returnBtn", Q<Button>(topBar.gameObject, "Chang DS / IconButton / Close")),
                    ("_hintBtn", Q<Button>(topBar.gameObject, "Chang DS / IconButton / Hint")),
                    ("_progress", progress),
                    ("_checkBtn", check.GetComponent<Button>()),
                    ("_continue", continueView));
            });
        }

        /// <summary>Lesson page: the design screen without the parts the overlay shows (top bar, Check button).</summary>
        private static GameObject BuildPage(string screen, string name, System.Action<GameObject, RectTransform> build)
        {
            return BuildVariant(Screen(screen), $"{ViewsRoot}/{name}.prefab", root =>
            {
                foreach (Transform t in root.transform)
                {
                    if (t.name.StartsWith("Chang DS / LessonTopBar") || t.name.StartsWith("Chang DS / Button /"))
                    {
                        Hide(t);
                    }
                }

                var content = (RectTransform)Q(root, "Content");
                RemoveStatusBarOffset(content);
                build(root, content);
            });
        }

        private static void BuildPages(Items items)
        {
            BuildPage("Lesson - New word", "DemonstrationWordView", (root, content) =>
            {
                var card = Q(content, "Chang DS / WordCard");
                SingleLine(Q(card, "Phonetics"));
                Localize(Q(content, "Tag|New word · คำใหม่"), "Lesson.NewWord");
                var questionWord = GetOrAdd<ChangText>(card);
                Set(questionWord, ("_word", Q<TMP_Text>(card.gameObject, "Thai")), ("_phonetic", Q<TMP_Text>(card.gameObject, "Phonetics")));

                var actions = Q(card, "Actions");
                var group = GetOrAdd<ToggleGroup>(actions);
                group.allowSwitchOff = true;

                var reveal = Q(actions, "Reveal");
                var revealToggle = ToggleOn(reveal);
                revealToggle.graphic = Highlight(reveal, PenpotDocument.ParseColor("#e6e8f8"), 28f);
                var translation = GetOrAdd<CToggle>(reveal);
                Set(translation, ("_toggle", revealToggle), ("_word", Q<TMP_Text>(reveal.gameObject, "Translation")), ("_phonetics", null));

                var view = GetOrAdd<DemonstrationWordView>(root);
                Set(view,
                    ("_questionImage", ContentImage(Q(card, "Image"), "Illustration")),
                    ("_questionWord", questionWord),
                    ("_mixWordPrefab", items.Option),
                    ("_mixWordContent", actions),
                    ("_toggleGroup", group),
                    ("_playStopBtn", PlayStop(Q(actions, "Chang DS / IconButton / Sound"))),
                    ("_playSlowBtn", PlayStop(Q(actions, "Chang DS / IconButton / Sound Slow"))),
                    ("_playSyllablesBtn", PlayStop(Q(actions, "Chang DS / IconButton / Sound Syllables"))),
                    ("_translationToggle", translation));
            });

            BuildPage("Lesson - Select word", "SelectWordView", (root, content) =>
            {
                var prompt = Q(content, "Prompt");
                var questionWord = GetOrAdd<ChangText>(prompt);
                Set(questionWord, ("_word", Q<TMP_Text>(prompt.gameObject, "Title")), ("_phonetic", Q<TMP_Text>(prompt.gameObject, "Phonetics")));

                var options = Q(content, "Options");
                HideAll(options.Cast<Transform>());
                var group = GetOrAdd<ToggleGroup>(options);
                group.allowSwitchOff = true;

                // The design has no sound buttons on this page; they play the question word, right of the picture:
                // Sound (72) on top, Sound Syllables (56) under it, centered on the same column.
                var picture = Q(prompt, "Picture");
                var questionImage = ContentImage(picture, "Illustration");
                var sound = SideButton(picture, "IconButton/Sound", "Sound", new Vector2(16f, 40f));
                var syllables = SideButton(picture, "IconButton/Sound Syllables", "Sound Syllables", new Vector2(24f, -38f));

                var view = GetOrAdd<SelectWordView>(root);
                Set(view,
                    ("_questionImage", questionImage),
                    ("_questionWord", questionWord),
                    ("_mixWordPrefab", items.Option),
                    ("_mixWordContent", options),
                    ("_toggleGroup", group),
                    ("_playStopBtn", PlayStop(sound)),
                    ("_playSyllablesBtn", PlayStop(syllables)));
            });

            BuildPage("Lesson - Match pairs", "MatchWordsView", (root, content) =>
            {
                var columns = Q(content, "Columns");
                var left = Q(columns, "Thai");
                var right = Q(columns, "Translation");
                HideAll(left.Cast<Transform>());
                HideAll(right.Cast<Transform>());
                var leftGroup = GetOrAdd<ToggleGroup>(left);
                leftGroup.allowSwitchOff = true;
                var rightGroup = GetOrAdd<ToggleGroup>(right);
                rightGroup.allowSwitchOff = true;

                // The design has no button on this page; the view shows Continue when all pairs are matched.
                var continueButton = Instance(Component("Button/Primary"), root.transform, "Continue");
                AnchorBottom(continueButton, 64f, 24f, 440f);
                Localize(Q(continueButton, "Label"), "Lesson.Continue", "Continue");
                Localize(Q(content, "Match the pairs"), "Lesson.MatchPairs");

                var view = GetOrAdd<MatchWordsView>(root);
                Set(view,
                    ("_matchWordPrefab", items.Match),
                    ("_leftWordsContent", left),
                    ("_rightWordsContent", right),
                    ("_leftTogglesGroup", leftGroup),
                    ("_rightTogglesGroup", rightGroup),
                    ("_continuteBtn", continueButton.GetComponent<Button>()));
            });

            BuildPage("Lesson - Build sentence", "SentenceSelectWordView", (root, content) =>
            {
                var card = Q(content, "Card");
                var sentence = Q(content, "Sentence");
                var pool = Q(content, "Pool");
                HideAll(sentence.Cast<Transform>());
                HideAll(pool.Cast<Transform>());
                var sentenceGroup = GetOrAdd<ToggleGroup>(sentence);
                sentenceGroup.allowSwitchOff = true;
                var poolGroup = GetOrAdd<ToggleGroup>(pool);
                poolGroup.allowSwitchOff = true;

                var translation = card.Cast<Transform>().First(t => t.GetComponent<TMP_Text>() != null);
                Localize(Q(content, "Translate the sentence"), "Lesson.TranslateSentence");
                Localize(Q(content, "Tap the words"), "Lesson.TapWords");

                var view = GetOrAdd<SentenceSelectWordView>(root);
                Set(view,
                    ("_questionImage", ContentImage(Q(card, "Pic"), "Illustration")),
                    ("_translation", translation.GetComponent<TMP_Text>()),
                    ("_displaySequenceContent", sentence),
                    ("_mixSequenceContent", pool),
                    ("_displayWordPrefab", items.ChipFixed),
                    ("_mixWordPrefab", items.Chip),
                    ("_displayTogglesGroup", sentenceGroup),
                    ("_mixTogglesGroup", poolGroup),
                    ("_playStopBtn", PlayStop(Q(card, "Chang DS / IconButton / Sound"))));
            });

            BuildVariant(Screen("Lesson - Complete"), $"{ViewsRoot}/PlayResultView.prefab", root =>
            {
                var content = (RectTransform)Q(root, "Content");
                RemoveStatusBarOffset(content);
                var stats = Q(content, "Stats");
                Show(stats);
                var title = Q(content, "Lesson 4 complete");
                Show(title);
                Localize(title, "Lesson.Complete", "Lesson complete");
                // The design labels the tiles Words, Mastery and Accuracy.
                Localize(Q(stats, "Chang DS / StatTile / Words|Label"), "Lobby.Repetition.Words");
                Localize(Q(stats, "Chang DS / StatTile / Sentences|Label"), "Lesson.Mastery");
                Localize(Q(stats, "Chang DS / StatTile / Questions|Label"), "Lesson.Accuracy");
                var list = Q(content, "List");
                HideAll(list.Cast<Transform>());
                Scroll(root, content, 120f);

                var continueButton = root.transform.Cast<Transform>().First(t => t.name.StartsWith("Chang DS / Button /"));
                Localize(Q(continueButton, "Label"), "Lesson.Continue", "Continue");
                var view = GetOrAdd<PlayResultView>(root);
                Set(view,
                    ("_contentParent", list),
                    ("_itemPrefab", items.ResultRow),
                    ("_continuteBtn", continueButton.GetComponent<Button>()),
                    ("_wordsValue", Q<TMP_Text>(stats.gameObject, "Chang DS / StatTile / Words|Value")),
                    ("_masteryValue", Q<TMP_Text>(stats.gameObject, "Chang DS / StatTile / Sentences|Value")),
                    ("_accuracyValue", Q<TMP_Text>(stats.gameObject, "Chang DS / StatTile / Questions|Value")));
            });
        }

        /// <summary>An icon button placed right of a picture, outside its layout; position: left edge and vertical center offsets.</summary>
        private static RectTransform SideButton(Transform picture, string component, string name, Vector2 position)
        {
            var button = Instance(Component(component), picture, name);
            button.anchorMin = button.anchorMax = new Vector2(1f, 0.5f);
            button.pivot = new Vector2(0f, 0.5f);
            button.anchoredPosition = position;
            GetOrAdd<LayoutElement>(button).ignoreLayout = true;
            button.SetAsLastSibling();
            return button;
        }

        private static PlayStopButton PlayStop(Transform iconButton)
        {
            var playStop = GetOrAdd<PlayStopButton>(iconButton);
            var icon = iconButton.Cast<Transform>().FirstOrDefault(t => t.name.StartsWith("icon /") && t.gameObject.activeSelf);
            Set(playStop, ("button", iconButton.GetComponent<Button>()), ("playObject", icon != null ? icon.gameObject : null), ("stopObject", null));
            return playStop;
        }

        private static void Hide(Transform root, string path) => Hide(Q(root, path));

        /// <summary>One-line text that shrinks (down from its design size) to fit the given width: long words and translations.</summary>
        private static void FitWidth(Transform text, float width)
        {
            var tmp = text.GetComponent<TMP_Text>();
            // Auto-size rewrites the current size, so the design size is read from the generated prefab.
            var source = UnityEditor.PrefabUtility.GetCorrespondingObjectFromSource(tmp);
            var designSize = source != null && !source.enableAutoSizing ? source.fontSize : tmp.fontSizeMax;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMax = designSize;
            tmp.fontSizeMin = Mathf.Min(14f, designSize);
            // With wrapping on and the height of one line, a word that is too wide makes TMP shrink the size.
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.overflowMode = TextOverflowModes.Overflow;
            tmp.alignment = TextAlignmentOptions.Center;
            var le = GetOrAdd<LayoutElement>(text);
            le.minWidth = le.preferredWidth = width;
            le.minHeight = le.preferredHeight = Mathf.Ceil(designSize * 1.3f);
            var noShrink = text.GetComponent<LayoutNoShrink>();
            if (noShrink != null)
            {
                noShrink.enabled = false;
            }
        }

        /// <summary>A design text with a fixed width that should grow with its content instead of wrapping.</summary>
        private static void SingleLine(Transform text)
        {
            text.GetComponent<TMP_Text>().textWrappingMode = TextWrappingModes.NoWrap;
            var le = GetOrAdd<LayoutElement>(text);
            le.minWidth = le.preferredWidth = -1f;
            GetOrAdd<LayoutNoShrink>(text);
        }

        /// <summary>A rounded overlay behind the content of a toggle, shown while it is on.</summary>
        private static Graphic Highlight(Transform target, Color color, float radius)
        {
            var on = Child(target, "On", 1);
            Stretch(on);
            GetOrAdd<LayoutElement>(on).ignoreLayout = true;
            var image = GetOrAdd<UnityEngine.UI.ProceduralImage.ProceduralImage>(on);
            GetOrAdd<FreeModifier>(on).Radius = Vector4.one * radius;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        // ---- loading ----------------------------------------------------------------------------------------

        private static void BuildLoading()
        {
            BuildVariant(Screen("Loading"), $"{ViewsRoot}/LoadingScreen.prefab", root =>
            {
                var progress = Q(root, "Progress");
                // A fixed fact in English: no localization for it yet.
                Hide(progress, "Tip");
                var bar = Q(progress, "Bar");
                var fillBar = GetOrAdd<LoadingFillBar>(bar);
                Set(fillBar, ("_fill", (RectTransform)Q(bar, "Value")));
                var percent = progress.Cast<Transform>().First(t => t.GetComponent<TMP_Text>() != null);
                var blocker = Blocker(root.transform, "Blocker", 0);

                var view = GetOrAdd<LoadingUiView>(root);
                Set(view,
                    ("background", Q(root, PenpotUiBuilder.BackgroundName).gameObject),
                    ("blocker", blocker.gameObject),
                    ("percents", percent.GetComponent<TMP_Text>()),
                    ("bytes", null),
                    ("progressSlider", fillBar),
                    ("loadingAnimation", Q(root, "Brand|Mascot / Chang").gameObject));
            });
        }
    }
}
