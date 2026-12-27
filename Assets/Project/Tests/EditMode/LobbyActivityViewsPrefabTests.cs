using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Chang.Tests.EditMode
{
    public class LobbyActivityViewsPrefabTests
    {
        private const string BookVocabularyPrefabPath = "Assets/Project/UI/Views/BookVocabularyView.prefab";
        private const string BookSentencesPrefabPath = "Assets/Project/UI/Views/BookSentencesView.prefab";
        private const string ProfilePrefabPath = "Assets/Project/UI/Views/ProfileView.prefab";

        private static T Field<T>(Component target, string name) where T : Object
        {
            var property = new SerializedObject(target).FindProperty(name);
            Assert.IsNotNull(property, $"{target.GetType().Name}.{name}");
            return property.objectReferenceValue as T;
        }

        private static Component FindBehaviour(GameObject root, string typeName) =>
            root.GetComponents<MonoBehaviour>().Single(c => c != null && c.GetType().Name == typeName);

        private static string GetLocalizationKey(Transform t)
        {
            var loc = t.GetComponents<MonoBehaviour>().SingleOrDefault(c => c != null && c.GetType().Name == "LocalizedTMPText");
            Assert.IsNotNull(loc, $"LocalizedTMPText missing on {t.name}");
            return new SerializedObject(loc).FindProperty("_localizationKey").stringValue;
        }

        [TestCase(BookVocabularyPrefabPath, "BookVocabularyView")]
        [TestCase(BookSentencesPrefabPath, "BookSentencesView")]
        public void BookView_StreakChip_IsVisibleNonInteractiveAndWired(string prefabPath, string viewTypeName)
        {
            var root = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            Assert.IsNotNull(root, prefabPath);
            var view = FindBehaviour(root, viewTypeName);

            var chip = root.transform.Find("Content/Header/StreakChip");
            Assert.IsNotNull(chip, $"{prefabPath}: StreakChip missing");
            Assert.IsTrue(chip.gameObject.activeSelf, $"{prefabPath}: StreakChip should be active");
            Assert.IsNull(chip.GetComponent<Button>(), $"{prefabPath}: StreakChip should not have a Button");

            var streakText = Field<TMP_Text>(view, "streakText");
            Assert.IsNotNull(streakText, $"{prefabPath}: streakText not wired");
            Assert.IsTrue(streakText.transform.IsChildOf(chip), $"{prefabPath}: streakText outside StreakChip");
        }

        [Test]
        public void BookSentencesView_PhraseOfTheDayCard_IsVisibleLocalizedAndWired()
        {
            var root = AssetDatabase.LoadAssetAtPath<GameObject>(BookSentencesPrefabPath);
            Assert.IsNotNull(root, BookSentencesPrefabPath);
            var view = FindBehaviour(root, "BookSentencesView");

            var preview = root.transform.Find("Content/Preview");
            Assert.IsNotNull(preview, "Content/Preview missing");
            Assert.IsTrue(preview.gameObject.activeSelf, "Content/Preview should be active");

            var cardRoot = Field<GameObject>(view, "phraseCardRoot");
            var learnText = Field<TMP_Text>(view, "phraseLearnText");
            var phoneticsText = Field<TMP_Text>(view, "phrasePhoneticsText");
            var translationText = Field<TMP_Text>(view, "phraseTranslationText");

            Assert.AreSame(preview.gameObject, cardRoot);
            Assert.IsNotNull(learnText);
            Assert.IsNotNull(phoneticsText);
            Assert.IsNotNull(translationText);

            var texts = preview.Cast<Transform>()
                .Select(t => t.GetComponent<TMP_Text>())
                .Where(t => t != null)
                .ToList();
            Assert.GreaterOrEqual(texts.Count, 4);
            Assert.AreEqual("Lobby.Sentences.PhraseOfTheDay", GetLocalizationKey(texts[0].transform));
            Assert.AreSame(texts[1], learnText);
            Assert.AreSame(texts[2], phoneticsText);
            Assert.AreSame(texts[3], translationText);

            foreach (var dynamicText in new[] { learnText, phoneticsText, translationText })
            {
                Assert.AreEqual(TextWrappingModes.Normal, dynamicText.textWrappingMode, dynamicText.name);
                var noShrink = dynamicText.GetComponents<MonoBehaviour>().FirstOrDefault(c => c != null && c.GetType().Name == "LayoutNoShrink");
                if (noShrink != null)
                {
                    Assert.IsFalse(((Behaviour)noShrink).enabled, $"{dynamicText.name} LayoutNoShrink should be disabled");
                }

                var le = dynamicText.GetComponent<LayoutElement>();
                if (le != null)
                {
                    Assert.Less(le.minWidth, 0f, $"{dynamicText.name} LayoutElement.minWidth should be cleared");
                    Assert.Less(le.preferredWidth, 0f, $"{dynamicText.name} LayoutElement.preferredWidth should be cleared");
                }
            }
        }

        [Test]
        public void ProfileView_ActivityCards_AreVisibleLocalizedFittedAndWired()
        {
            var root = AssetDatabase.LoadAssetAtPath<GameObject>(ProfilePrefabPath);
            Assert.IsNotNull(root, ProfilePrefabPath);
            var view = FindBehaviour(root, "ProfileView");

            var cards = root.transform.Find("Content/Cards");
            Assert.IsNotNull(cards, "Content/Cards missing");
            Assert.IsTrue(cards.gameObject.activeSelf, "Content/Cards should be active");

            var streakCard = cards.Cast<Transform>().SingleOrDefault(t => t.name == "Chang DS / StreakCard");
            var dailyGoal = cards.Cast<Transform>().SingleOrDefault(t => t.name == "Chang DS / DailyGoal");
            Assert.IsNotNull(streakCard);
            Assert.IsNotNull(dailyGoal);

            var streakValueText = Field<TMP_Text>(view, "streakValueText");
            var dailyGoalValueText = Field<TMP_Text>(view, "dailyGoalValueText");
            var dailyGoalBar = Field<Component>(view, "dailyGoalBar");

            Assert.IsNotNull(streakValueText);
            Assert.IsNotNull(dailyGoalValueText);
            Assert.IsNotNull(dailyGoalBar);
            Assert.IsTrue(streakValueText.transform.IsChildOf(streakCard));
            Assert.IsTrue(dailyGoalValueText.transform.IsChildOf(dailyGoal));
            Assert.IsTrue(dailyGoalBar.transform.IsChildOf(dailyGoal));

            var streakLabel = streakCard.Find("Label");
            var dailyGoalLabel = dailyGoal.Find("Label");
            Assert.AreEqual("Lobby.Profile.DayStreak", GetLocalizationKey(streakLabel));
            Assert.AreEqual("Lobby.Profile.DailyGoal", GetLocalizationKey(dailyGoalLabel));

            var streakLabelTmp = streakLabel.GetComponent<TMP_Text>();
            Assert.IsTrue(streakLabelTmp.enableAutoSizing);
            Assert.AreEqual(TextAlignmentOptions.Left, streakLabelTmp.alignment);
            Assert.LessOrEqual(streakLabelTmp.fontSizeMin, 11f);
            var dailyGoalLabelTmp = dailyGoalLabel.GetComponent<TMP_Text>();
            Assert.IsTrue(dailyGoalLabelTmp.enableAutoSizing);
            Assert.AreEqual(TextAlignmentOptions.Left, dailyGoalLabelTmp.alignment);
            Assert.IsTrue(dailyGoalValueText.enableAutoSizing);
            Assert.AreEqual(TextAlignmentOptions.Left, dailyGoalValueText.alignment);
        }
    }
}
