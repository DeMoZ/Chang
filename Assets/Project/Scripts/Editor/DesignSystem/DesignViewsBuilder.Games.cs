using System.Linq;
using Chang.Games;
using Chang.UI;
using Chang.UI.DesignSystem;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Chang.Editor.DesignSystem
{
    public static partial class DesignViewsBuilder
    {
        private const string FeedbackBarGroup = "QuestionFeedbackBar";

        private static GameObject BuildGames()
        {
            var card = BuildGameCardItem();
            return BuildVariant(Screen("Games - List"), $"{ViewsRoot}/GamesView.prefab", root =>
            {
                var content = (RectTransform)Q(root, "Content");
                Hide(root, "Chang DS / TabBar / Games");
                var list = Q(content, "List");
                HideAll(Children(list, "Chang DS / GameCard"));

                var layout = GetOrAdd<VerticalLayoutGroup>(list);
                layout.childControlWidth = layout.childControlHeight = true;
                layout.childForceExpandWidth = true;
                layout.childForceExpandHeight = false;

                Scroll(root, content, TabBarClearance);

                var view = GetOrAdd<GamesView>(root);
                Set(view,
                    ("titleText", Q<TMP_Text>(root, "Content|Header|Titles|Title")),
                    ("cardContainer", list),
                    ("cardPrefab", card));
            });
        }

        private static GameCardItem BuildGameCardItem()
        {
            var prefab = BuildVariant(Component("GameCard/Available"), $"{ItemsRoot}/GameCardItem.prefab", root =>
            {
                var le = GetOrAdd<LayoutElement>(root);
                le.minHeight = DesignSize(Component("GameCard/Available")).y;
                le.flexibleWidth = 1f;

                var icon = ContentImage(Q(root, "Icon"), "Art");
                var reason = Q(root, "Texts|Reason");
                var item = GetOrAdd<GameCardItem>(root);
                Set(item,
                    ("icon", icon),
                    ("title", Q<TMP_Text>(root, "Texts|Title")),
                    ("description", Q<TMP_Text>(root, "Texts|Description")),
                    ("button", ButtonOn(root.transform)),
                    ("lockedRoot", reason.gameObject),
                    ("lockedReason", Q<TMP_Text>(root, "Texts|Reason|Text")));
            });
            return prefab.GetComponent<GameCardItem>();
        }

        private static CToggle BuildEmptyPlace()
        {
            var slot = Component("SentenceSlot/Compact Empty");
            var size = DesignSize(slot);
            var prefab = BuildVariant(slot, $"{ItemsRoot}/EmptyPlaceToggleCompact.prefab", root =>
            {
                var le = GetOrAdd<LayoutElement>(root);
                le.minWidth = le.preferredWidth = size.x;
                le.minHeight = le.preferredHeight = size.y;
                Set(GetOrAdd<CToggle>(root), ("_toggle", ToggleOn(root.transform)));
            });
            return prefab.GetComponent<CToggle>();
        }

        private static GameObject BuildQuestionPanel()
        {
            var option = BuildToggle("OptionToggleCompact", "OptionCard", "Compact Default", true,
                new[] { "Compact Default", "Compact Selected", "Compact Correct", "Compact Wrong" },
                "Compact Default", "Compact Selected", "Compact Correct", "Compact Wrong", "Compact Default",
                word: "Thai", phonetics: "Phonetics");
            var chip = BuildToggle("ChipToggleCompact", "WordChip", "Compact Default", false,
                new[] { "Compact Default", "Compact Placed" },
                "Compact Default", "Compact Default", "Compact Default", "Compact Default", "Compact Placed",
                word: "Thai", phonetics: "Phonetics");
            var chipFixed = BuildToggle("ChipFixedToggleCompact", "WordChip", "Compact Default", false,
                new[] { "Compact Default", "Compact Fixed" },
                "Compact Default", "Compact Default", "Compact Default", "Compact Default", "Compact Fixed",
                word: "Thai", phonetics: "Phonetics");

            var emptyPlace = BuildEmptyPlace();

            return BuildPrefab($"{ViewsRoot}/QuestionPanelView.prefab", root =>
            {
                Stretch((RectTransform)root.transform);
                var canvasGroup = GetOrAdd<CanvasGroup>(root);

                var panel = Child(root.transform, "Panel", 0);
                Stretch(panel);

                var blur = Child(panel, "Blur", 0);
                Stretch(blur);
                var blurImage = GetOrAdd<RawImage>(blur);
                blurImage.raycastTarget = true;
                Hide(blur);

                var scrim = Child(panel, "Scrim", 1);
                Stretch(scrim);
                var scrimImage = GetOrAdd<Image>(scrim);
                var ink = PenpotDocument.ParseColor("#1d2140");
                scrimImage.color = new Color(ink.r, ink.g, ink.b, 0.35f);
                scrimImage.raycastTarget = true;
                Hide(scrim);

                var cardSize = DesignSize(Component("QuestionPanel/Word"));
                var card = Instance(Component("QuestionPanel/Word"), panel, "Card");
                AnchorBottom(card, cardSize.y, 0f);
                if (card.GetComponent<LayoutGroup>() != null)
                {
                    var fitter = GetOrAdd<ContentSizeFitter>(card);
                    fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
                    fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
                }

                var kind = Q<TMP_Text>(card.gameObject, "Header|Kind");
                var soundButton = Q(card, "Header|Chang DS / IconButton / Sound");
                var playStop = PlayStop(soundButton);
                var closeButton = ButtonOn(Q(card, "Header|Chang DS / IconButton / Close"));

                var prompt = Q(card, "Prompt");
                var promptText = GetOrAdd<ChangText>(prompt);
                Set(promptText,
                    ("_word", Q<TMP_Text>(prompt.gameObject, "Thai")),
                    ("_phonetic", Q<TMP_Text>(prompt.gameObject, "Phonetics")));

                var options = Q(card, "Options");
                HideAll(options.Cast<Transform>());
                var optionsGroup = GetOrAdd<ToggleGroup>(options);
                optionsGroup.allowSwitchOff = true;

                var translation = Q(card, "Translation");

                var sentence = Q(card, "Sentence");
                HideAll(sentence.Cast<Transform>());
                var sentenceGroup = GetOrAdd<ToggleGroup>(sentence);
                sentenceGroup.allowSwitchOff = true;

                var pool = Q(card, "Pool");
                HideAll(pool.Cast<Transform>());
                var poolGroup = GetOrAdd<ToggleGroup>(pool);
                poolGroup.allowSwitchOff = true;

                var check = Q(card, "Footer|Chang DS / Button / Primary");
                var checkLabel = Q(check, "Label");
                Localize(checkLabel, "Lesson.Check", "Check");

                var feedback = Q(card, "Footer|Chang DS / QuestionFeedbackBar / Correct");
                var answerTranslation = Q(feedback, "Texts|Answer|Translation");
                var continueButton = Q(feedback, "Chang DS / Button / Danger");
                var continueLabel = Q(continueButton, "Label");
                Hide(answerTranslation);
                Localize(continueLabel, "Lesson.Continue", "Continue");
                var feedbackStates = States(feedback.gameObject, FeedbackBarGroup, new[] { "Correct", "Wrong" }, "Correct",
                    codeVisibility: new[] { continueButton.gameObject, answerTranslation.gameObject });

                var loading = Child(card, "Loading");
                Stretch(loading);
                GetOrAdd<LayoutElement>(loading).ignoreLayout = true;
                var loadingText = loading.Cast<Transform>().FirstOrDefault(t => t.name == "Text");
                if (loadingText == null)
                {
                    var copy = Object.Instantiate(kind.gameObject, loading, false);
                    copy.name = "Text";
                    loadingText = copy.transform;
                }

                Stretch((RectTransform)loadingText);
                var loadingTmp = loadingText.GetComponent<TMP_Text>();
                loadingTmp.alignment = TextAlignmentOptions.Center;
                Hide(loading);

                var panelStates = States(card.gameObject, "QuestionPanel", new[] { "Word", "Sentence" }, "Word",
                    codeVisibility: new[]
                    {
                        prompt.gameObject, options.gameObject, translation.gameObject, sentence.gameObject,
                        soundButton.gameObject, check.gameObject, feedback.gameObject, loading.gameObject
                    });

                var view = GetOrAdd<QuestionPanelView>(root);
                Set(view,
                    ("_panel", panel),
                    ("_canvasGroup", canvasGroup),
                    ("_panelStates", panelStates),
                    ("_blurImage", blurImage),
                    ("_scrim", scrim.gameObject),
                    ("_kindText", kind),
                    ("_playStopButton", playStop),
                    ("_closeButton", closeButton),
                    ("_loadingRoot", loading.gameObject),
                    ("_loadingText", loadingTmp),
                    ("_selectWordRoot", options.gameObject),
                    ("_prompt", promptText),
                    ("_optionPrefab", option),
                    ("_optionsContent", options),
                    ("_optionsGroup", optionsGroup),
                    ("_sentenceRoot", sentence.gameObject),
                    ("_translationText", translation.GetComponent<TMP_Text>()),
                    ("_displayContent", sentence),
                    ("_mixContent", pool),
                    ("_displayChipPrefab", chipFixed),
                    ("_emptyPlacePrefab", emptyPlace),
                    ("_mixChipPrefab", chip),
                    ("_displayGroup", sentenceGroup),
                    ("_mixGroup", poolGroup),
                    ("_checkButton", check.GetComponent<Button>()),
                    ("_checkLabel", checkLabel.GetComponent<TMP_Text>()),
                    ("_feedbackRoot", feedback.gameObject),
                    ("_feedbackStates", feedbackStates),
                    ("_feedbackTitle", Q<TMP_Text>(feedback.gameObject, "Texts|Head")),
                    ("_feedbackAnswer", Q<TMP_Text>(feedback.gameObject, "Texts|Answer|Thai")),
                    ("_continueButton", continueButton.GetComponent<Button>()),
                    ("_continueLabel", continueLabel.GetComponent<TMP_Text>()));
            });
        }
    }
}
