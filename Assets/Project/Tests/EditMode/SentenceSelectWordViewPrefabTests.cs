using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Chang.Tests.EditMode
{
    public class SentenceSelectWordViewPrefabTests
    {
        private const string ViewPrefabPath = "Assets/Project/UI/Views/SentenceSelectWordView.prefab";
        private const string OptionPrefabPath = "Assets/Project/UI/Views/Items/SentenceOptionToggle.prefab";

        private GameObject _viewRoot;
        private Component _view;
        private GameObject _optionRoot;
        private Component _optionToggle;

        [SetUp]
        public void SetUp()
        {
            _viewRoot = AssetDatabase.LoadAssetAtPath<GameObject>(ViewPrefabPath);
            Assert.IsNotNull(_viewRoot, ViewPrefabPath);
            _view = _viewRoot.GetComponents<MonoBehaviour>().Single(c => c != null && c.GetType().Name == "SentenceSelectWordView");

            _optionRoot = AssetDatabase.LoadAssetAtPath<GameObject>(OptionPrefabPath);
            Assert.IsNotNull(_optionRoot, OptionPrefabPath);
            _optionToggle = _optionRoot.GetComponents<MonoBehaviour>().Single(c => c != null && c.GetType().Name == "CToggle");
        }

        private T Field<T>(Component target, string name) where T : Object
        {
            var property = new SerializedObject(target).FindProperty(name);
            Assert.IsNotNull(property, name);
            return property.objectReferenceValue as T;
        }

        [Test]
        public void SentenceSelectWordView_AllFieldsAreWired()
        {
            Assert.IsNotNull(Field<Image>(_view, "_questionImage"));
            Assert.IsNotNull(Field<TMP_Text>(_view, "_translation"));
            Assert.IsNotNull(Field<GameObject>(_view, "_thaiPromptRoot"));
            Assert.IsNotNull(Field<TMP_Text>(_view, "_thaiPromptText"));
            Assert.IsNotNull(Field<TMP_Text>(_view, "_thaiPromptPhonetics"));
            Assert.IsNotNull(Field<Transform>(_view, "_displaySequenceContent"));
            Assert.IsNotNull(Field<GameObject>(_view, "_tapWordsLabel"));
            Assert.IsNotNull(Field<Transform>(_view, "_mixSequenceContent"));
            Assert.IsNotNull(Field<Transform>(_view, "_translationOptionsContent"));
            Assert.IsNotNull(Field<Component>(_view, "_displayWordPrefab"));
            Assert.IsNotNull(Field<Component>(_view, "_mixWordPrefab"));
            Assert.IsNotNull(Field<Component>(_view, "_translationOptionPrefab"));
            Assert.IsNotNull(Field<ToggleGroup>(_view, "_displayTogglesGroup"));
            Assert.IsNotNull(Field<ToggleGroup>(_view, "_mixTogglesGroup"));
            Assert.IsNotNull(Field<ToggleGroup>(_view, "_translationOptionsGroup"));
            Assert.IsNotNull(Field<Component>(_view, "_playStopBtn"));
        }

        [Test]
        public void ThaiPrompt_IsHiddenWithWrappingThaiAndPhoneticsTexts()
        {
            var promptRoot = Field<GameObject>(_view, "_thaiPromptRoot");
            var thaiText = Field<TMP_Text>(_view, "_thaiPromptText");
            var phoneticsText = Field<TMP_Text>(_view, "_thaiPromptPhonetics");

            Assert.IsFalse(promptRoot.activeSelf);
            Assert.IsNotNull(promptRoot.GetComponent<VerticalLayoutGroup>());
            var cardLe = promptRoot.transform.parent.GetComponent<LayoutElement>();
            Assert.IsNotNull(cardLe);
            Assert.GreaterOrEqual(cardLe.minHeight, 120f);
            Assert.Less(cardLe.preferredHeight, 0f);
            var promptLe = promptRoot.GetComponent<LayoutElement>();
            Assert.IsNotNull(promptLe);
            Assert.AreEqual(0f, promptLe.minWidth, 0.01f);
            Assert.AreEqual(0f, promptLe.preferredWidth, 0.01f);
            Assert.Greater(promptLe.flexibleWidth, 0f);
            Assert.IsTrue(thaiText.transform.IsChildOf(promptRoot.transform));
            Assert.IsTrue(phoneticsText.transform.IsChildOf(promptRoot.transform));
            Assert.AreEqual(TextWrappingModes.Normal, thaiText.textWrappingMode);
            Assert.AreEqual(TextWrappingModes.Normal, phoneticsText.textWrappingMode);
            Assert.GreaterOrEqual(thaiText.fontSizeMin, 18f);
            Assert.GreaterOrEqual(phoneticsText.fontSize, 18f);
        }

        [Test]
        public void TranslationOptions_IsHiddenVerticalListWithToggleGroup()
        {
            var optionsContent = Field<Transform>(_view, "_translationOptionsContent");
            var group = Field<ToggleGroup>(_view, "_translationOptionsGroup");
            var optionPrefab = Field<Component>(_view, "_translationOptionPrefab");

            Assert.IsFalse(optionsContent.gameObject.activeSelf);
            var layout = optionsContent.GetComponent<VerticalLayoutGroup>();
            Assert.IsNotNull(layout);
            Assert.IsTrue(layout.childControlWidth);
            Assert.IsTrue(layout.childForceExpandWidth);
            Assert.IsTrue(layout.childControlHeight);
            Assert.IsFalse(layout.childForceExpandHeight);
            Assert.AreEqual(12f, layout.spacing, 0.01f);

            Assert.AreSame(optionsContent.GetComponent<ToggleGroup>(), group);
            Assert.IsTrue(group.allowSwitchOff);
            Assert.AreEqual(OptionPrefabPath, AssetDatabase.GetAssetPath(optionPrefab.gameObject));
        }

        [Test]
        public void SentenceOptionToggle_IsFullWidthWrappingWithMinFontSize18()
        {
            var le = _optionRoot.GetComponent<LayoutElement>();
            Assert.IsNotNull(le);
            Assert.Greater(le.flexibleWidth, 0f);

            var wordText = Field<TMP_Text>(_optionToggle, "_word");
            Assert.IsNotNull(wordText);
            Assert.AreEqual(TextWrappingModes.Normal, wordText.textWrappingMode);
            Assert.IsTrue(wordText.enableAutoSizing);
            Assert.GreaterOrEqual(wordText.fontSizeMin, 18f);
            Assert.LessOrEqual(wordText.fontSizeMax, 26f);

            var noShrink = wordText.GetComponents<MonoBehaviour>().FirstOrDefault(c => c != null && c.GetType().Name == "LayoutNoShrink");
            if (noShrink != null)
            {
                Assert.IsFalse(noShrink.enabled);
            }

            var states = Field<Component>(_optionToggle, "_states");
            Assert.IsNotNull(states);
        }
    }
}
