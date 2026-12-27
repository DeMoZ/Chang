using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Chang.Tests.EditMode
{
    public class LoginViewPrefabTests
    {
        private const string PrefabPath = "Assets/Project/UI/Views/LoginView.prefab";

        private GameObject _root;
        private Component _view;

        [SetUp]
        public void SetUp()
        {
            _root = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.IsNotNull(_root, PrefabPath);
            _view = _root.GetComponents<MonoBehaviour>().Single(c => c != null && c.GetType().Name == "LogInView");
        }

        private T Field<T>(string name) where T : Object
        {
            var property = new SerializedObject(_view).FindProperty(name);
            Assert.IsNotNull(property, name);
            return property.objectReferenceValue as T;
        }

        [TestCase("_logoutContent", "_closeBtn")]
        [TestCase("_logoutContent", "_logOutBtn")]
        [TestCase("_logoutContent", "_deleteBtn")]
        [TestCase("_confirmContent", "_notSureBtn")]
        [TestCase("_confirmContent", "_sureBtn")]
        public void AccountButton_IsActiveInsideItsCard(string cardField, string buttonField)
        {
            var card = Field<GameObject>(cardField);
            var button = Field<Button>(buttonField);
            Assert.IsNotNull(card, cardField);
            Assert.IsNotNull(button, buttonField);
            Assert.IsTrue(button.enabled, $"{buttonField} is disabled");
            Assert.IsTrue(button.interactable, $"{buttonField} is not interactable");
            Assert.IsTrue(button.transform.IsChildOf(card.transform), $"{buttonField} is outside {cardField}");

            for (var t = button.transform; t != card.transform; t = t.parent)
                Assert.IsTrue(t.gameObject.activeSelf, $"{buttonField}: {t.name} is hidden");
        }

        [Test]
        public void CloseButton_IsTheCardsVisibleClose()
        {
            var card = Field<GameObject>("_logoutContent");
            var closeBtn = Field<Button>("_closeBtn");
            Assert.IsNotNull(card);
            Assert.IsNotNull(closeBtn);

            var visible = card.GetComponentsInChildren<Button>(true)
                .Where(b => b.name == "Close" && IsVisibleIn(b.transform, card.transform))
                .ToArray();

            Assert.AreEqual(1, visible.Length, "visible Close buttons in the card");
            Assert.AreSame(visible[0], closeBtn);
        }

        [Test]
        public void ConfirmStatusLabel_IsWiredHiddenWrappingBeforeButtonsWithErrorColor()
        {
            var confirm = Field<GameObject>("_confirmContent");
            var confirmStatus = Field<TMP_Text>("_confirmStatusLbl");
            Assert.IsNotNull(confirm);
            Assert.IsNotNull(confirmStatus);
            Assert.AreSame(confirm.transform, confirmStatus.transform.parent);
            Assert.IsFalse(confirmStatus.gameObject.activeSelf);
            Assert.AreEqual(TextWrappingModes.Normal, confirmStatus.textWrappingMode);

            var layoutElement = confirmStatus.GetComponent<LayoutElement>();
            Assert.IsNotNull(layoutElement);
            Assert.Greater(layoutElement.flexibleWidth, 0f);

            var buttons = confirm.transform.Find("Buttons");
            Assert.IsNotNull(buttons);
            Assert.AreEqual(buttons.GetSiblingIndex() - 1, confirmStatus.transform.GetSiblingIndex());

            ColorUtility.TryParseHtmlString("#e04f4a", out var expectedColor);
            Assert.AreEqual(expectedColor.r, confirmStatus.color.r, 0.01f);
            Assert.AreEqual(expectedColor.g, confirmStatus.color.g, 0.01f);
            Assert.AreEqual(expectedColor.b, confirmStatus.color.b, 0.01f);
        }

        [Test]
        public void ConfirmContent_HasVerticalPreferredSizeFitter()
        {
            var confirm = Field<GameObject>("_confirmContent");
            Assert.IsNotNull(confirm);

            var fitter = confirm.GetComponent<ContentSizeFitter>();
            Assert.IsNotNull(fitter);
            Assert.AreEqual(ContentSizeFitter.FitMode.PreferredSize, fitter.verticalFit);
        }

        [Test]
        public void AccountContent_HasVerticalPreferredSizeFitter()
        {
            var account = Field<GameObject>("_logoutContent");
            Assert.IsNotNull(account);

            var fitter = account.GetComponent<ContentSizeFitter>();
            Assert.IsNotNull(fitter);
            Assert.AreEqual(ContentSizeFitter.FitMode.PreferredSize, fitter.verticalFit);
        }

        [Test]
        public void IdentitiesPanel_IsWiredWithHiddenStatusAndConflictCard()
        {
            var panel = _root.GetComponents<MonoBehaviour>().SingleOrDefault(c => c != null && c.GetType().Name == "AccountIdentitiesPanel");
            Assert.IsNotNull(panel, "AccountIdentitiesPanel component missing on LoginView prefab");

            var account = Field<GameObject>("_logoutContent");
            var so = new SerializedObject(panel);
            var accountCard = so.FindProperty("_accountCard").objectReferenceValue as GameObject;
            var openDeleteBtn = so.FindProperty("_openDeleteButton").objectReferenceValue as Button;
            var closeConfirmBtn = so.FindProperty("_closeConfirmButton").objectReferenceValue as Button;
            var sectionRoot = so.FindProperty("_sectionRoot").objectReferenceValue as GameObject;
            var statusLbl = so.FindProperty("_statusLabel").objectReferenceValue as TMP_Text;
            var conflictCard = so.FindProperty("_conflictCard").objectReferenceValue as GameObject;
            var stayBtn = so.FindProperty("_stayButton").objectReferenceValue as Button;
            var switchBtn = so.FindProperty("_switchButton").objectReferenceValue as Button;
            var rows = so.FindProperty("_rows");

            Assert.AreSame(account, accountCard);
            Assert.IsNotNull(openDeleteBtn);
            Assert.IsNotNull(closeConfirmBtn);
            Assert.IsNotNull(sectionRoot);
            Assert.IsNotNull(statusLbl);
            Assert.IsFalse(statusLbl.gameObject.activeSelf);
            Assert.IsNotNull(conflictCard);
            Assert.IsFalse(conflictCard.activeSelf);
            Assert.IsNotNull(stayBtn);
            Assert.IsNotNull(switchBtn);
            Assert.IsTrue(stayBtn.enabled && stayBtn.interactable);
            Assert.IsTrue(switchBtn.enabled && switchBtn.interactable);
            Assert.IsTrue(stayBtn.transform.IsChildOf(conflictCard.transform));
            Assert.IsTrue(switchBtn.transform.IsChildOf(conflictCard.transform));
            Assert.IsTrue(IsVisibleIn(stayBtn.transform, conflictCard.transform));
            Assert.IsTrue(IsVisibleIn(switchBtn.transform, conflictCard.transform));

            Assert.GreaterOrEqual(rows.arraySize, 2);
            for (var i = 0; i < rows.arraySize; i++)
            {
                var row = rows.GetArrayElementAtIndex(i);
                var rowObj = row.FindPropertyRelative("RowObject").objectReferenceValue as GameObject;
                var linkBtn = row.FindPropertyRelative("LinkButton").objectReferenceValue as Button;
                var unlinkBtn = row.FindPropertyRelative("UnlinkButton").objectReferenceValue as Button;

                Assert.IsNotNull(rowObj, $"row {i} RowObject");
                Assert.IsNotNull(linkBtn, $"row {i} LinkButton");
                Assert.IsNotNull(unlinkBtn, $"row {i} UnlinkButton");
                Assert.IsTrue(rowObj.transform.IsChildOf(account.transform), $"row {i} outside Account");
                Assert.IsTrue(linkBtn.enabled && linkBtn.interactable, $"row {i} LinkButton interactable");
                Assert.IsTrue(unlinkBtn.enabled && unlinkBtn.interactable, $"row {i} UnlinkButton interactable");
                Assert.IsTrue(linkBtn.transform.IsChildOf(rowObj.transform), $"row {i} LinkButton inside row");
                Assert.IsTrue(unlinkBtn.transform.IsChildOf(rowObj.transform), $"row {i} UnlinkButton inside row");
            }

            var conflictFitter = conflictCard.GetComponent<ContentSizeFitter>();
            Assert.IsNotNull(conflictFitter);
            Assert.AreEqual(ContentSizeFitter.FitMode.PreferredSize, conflictFitter.verticalFit);
        }

        private static bool IsVisibleIn(Transform t, Transform card)
        {
            for (; t != card; t = t.parent)
                if (!t.gameObject.activeSelf)
                    return false;
            return true;
        }
    }
}
