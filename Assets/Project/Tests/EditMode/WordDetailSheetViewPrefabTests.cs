using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Chang.Tests.EditMode
{
    public class WordDetailSheetViewPrefabTests
    {
        private const string SheetPrefabPath = "Assets/Project/UI/Views/WordDetailSheetView.prefab";
        private const string MainUiPrefabPath = "Assets/Project/UI/Views/MainUI.prefab";
        private const string LogItemPrefabPath = "Assets/Project/UI/Views/Items/LogItem.prefab";

        private GameObject _sheetRoot;
        private Component _sheetView;

        [SetUp]
        public void SetUp()
        {
            _sheetRoot = AssetDatabase.LoadAssetAtPath<GameObject>(SheetPrefabPath);
            Assert.IsNotNull(_sheetRoot, SheetPrefabPath);
            _sheetView = _sheetRoot.GetComponents<MonoBehaviour>()
                .Single(c => c != null && c.GetType().Name == "WordDetailSheetView");
        }

        private SerializedObject ViewSo() => new SerializedObject(_sheetView);

        private T Field<T>(string name) where T : Object
        {
            var property = ViewSo().FindProperty(name);
            Assert.IsNotNull(property, name);
            return property.objectReferenceValue as T;
        }

        [Test]
        public void WordDetailSheetView_AllSerializedFieldsAreAssigned()
        {
            string[] objectFields =
            {
                "thaiText", "phoneticsText", "translationText", "masteryText",
                "historyRoot", "historyText", "playBtn", "playSlowBtn",
                "scrimCloseBtn", "grabberCloseBtn"
            };
            foreach (string field in objectFields)
            {
                Assert.IsNotNull(Field<Object>(field), field);
            }

            var so = ViewSo();
            var segments = so.FindProperty("meterSegments");
            Assert.IsNotNull(segments);
            Assert.AreEqual(10, segments.arraySize);
            for (int i = 0; i < segments.arraySize; i++)
            {
                Assert.IsNotNull(segments.GetArrayElementAtIndex(i).objectReferenceValue, $"meterSegments[{i}]");
            }

            var dots = so.FindProperty("historyDots");
            Assert.IsNotNull(dots);
            Assert.AreEqual(7, dots.arraySize);
            for (int i = 0; i < dots.arraySize; i++)
            {
                Assert.IsNotNull(dots.GetArrayElementAtIndex(i).objectReferenceValue, $"historyDots[{i}]");
            }
        }

        [Test]
        public void WordDetailSheetView_TonesHiddenAndBgBlocksRaycasts()
        {
            Transform sheet = _sheetRoot.transform.Find("SafeArea/Column/Sheet");
            Assert.IsNotNull(sheet, "SafeArea/Column/Sheet");

            Transform tones = sheet.Find("Tones");
            Assert.IsNotNull(tones, "Tones");
            Assert.IsFalse(tones.gameObject.activeSelf, "Tones must be hidden");

            Transform bg = sheet.Find("#bg");
            Assert.IsNotNull(bg, "#bg");
            var graphic = bg.GetComponent<Graphic>();
            Assert.IsNotNull(graphic);
            Assert.IsTrue(graphic.raycastTarget, "Sheet #bg must block raycasts");

            var fitter = sheet.GetComponent<ContentSizeFitter>();
            Assert.IsNotNull(fitter);
            Assert.AreEqual(ContentSizeFitter.FitMode.PreferredSize, fitter.verticalFit);
        }

        [TestCase("thaiText")]
        [TestCase("phoneticsText")]
        [TestCase("translationText")]
        public void WordDetailSheetView_TextFieldsWrapWithoutBakedWidth(string fieldName)
        {
            var tmp = Field<TMP_Text>(fieldName);
            Assert.IsNotNull(tmp);
            Assert.AreEqual(TextWrappingModes.Normal, tmp.textWrappingMode);
            Assert.AreEqual(TextAlignmentOptions.Center, tmp.alignment);

            var le = tmp.GetComponent<LayoutElement>();
            Assert.IsNotNull(le);
            Assert.AreEqual(-1f, le.minWidth);
            Assert.AreEqual(-1f, le.preferredWidth);
            Assert.Greater(le.flexibleWidth, 0f);
        }

        [TestCase("scrimCloseBtn")]
        [TestCase("grabberCloseBtn")]
        public void WordDetailSheetView_CloseButtonsAreActive(string fieldName)
        {
            var button = Field<Button>(fieldName);
            Assert.IsNotNull(button);
            Assert.IsTrue(button.enabled);
            Assert.IsTrue(button.interactable);
            Assert.IsTrue(button.gameObject.activeInHierarchy || button.gameObject.activeSelf);
            Assert.IsNotNull(button.targetGraphic, $"{fieldName}.targetGraphic must be assigned");
            Assert.IsTrue(button.targetGraphic.raycastTarget, $"{fieldName}.targetGraphic.raycastTarget must be true");
        }

        [Test]
        public void MainUi_ContainsHiddenWordDetailSheetLastUnderRoot()
        {
            var mainUi = AssetDatabase.LoadAssetAtPath<GameObject>(MainUiPrefabPath);
            Assert.IsNotNull(mainUi, MainUiPrefabPath);

            Transform nested = mainUi.transform.Find("WordDetailSheetView");
            Assert.IsNotNull(nested, "WordDetailSheetView must be a direct child of MainUI root");
            Assert.IsFalse(nested.gameObject.activeSelf, "WordDetailSheetView must start hidden");
            Assert.AreEqual(mainUi.transform.childCount - 1, nested.GetSiblingIndex(), "WordDetailSheetView must be the last sibling");
        }

        [Test]
        public void LogItem_HasActiveClickableButton()
        {
            var logItem = AssetDatabase.LoadAssetAtPath<GameObject>(LogItemPrefabPath);
            Assert.IsNotNull(logItem, LogItemPrefabPath);

            var itemComponent = logItem.GetComponents<MonoBehaviour>()
                .Single(c => c != null && c.GetType().Name == "OverviewLogItem");
            var button = new SerializedObject(itemComponent).FindProperty("button").objectReferenceValue as Button;
            Assert.IsNotNull(button, "OverviewLogItem.button must be wired");
            Assert.IsTrue(button.enabled);
            Assert.IsTrue(button.interactable);
            Assert.AreEqual(Selectable.Transition.None, button.transition);
        }
    }
}
