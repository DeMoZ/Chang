using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Chang.Tests.EditMode
{
    public class DesignSystemSubMeshTests
    {
        private const string ProfileViewPrefabPath = "Assets/Project/UI/Views/ProfileView.prefab";
        private readonly List<GameObject> _created = new();

        [TearDown]
        public void TearDown()
        {
            for (var i = _created.Count - 1; i >= 0; i--)
            {
                if (_created[i] != null)
                {
                    Object.DestroyImmediate(_created[i]);
                }
            }

            _created.Clear();
        }

        private GameObject Track(GameObject go)
        {
            _created.Add(go);
            return go;
        }

        [Test]
        public void ProfileView_PolitenessCards_KeepMiddleDotSubMeshActiveAfterRepaint()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ProfileViewPrefabPath);
            Assert.IsNotNull(prefab, ProfileViewPrefabPath);

            var canvas = Track(new GameObject("TestCanvas", typeof(Canvas)));
            var root = Track(Object.Instantiate(prefab, canvas.transform));
            var profileView = FindComponent(root, "ProfileView");
            Assert.IsNotNull(profileView, "ProfileView component");

            var selectionProp = new SerializedObject(profileView).FindProperty("genderSelection");
            Assert.IsNotNull(selectionProp, "genderSelection property");
            var selection = selectionProp.objectReferenceValue as Component;
            Assert.IsNotNull(selection, "genderSelection component");

            var itemsProp = new SerializedObject(selection).FindProperty("_items");
            Assert.IsNotNull(itemsProp, "_items property");
            Assert.AreEqual(2, itemsProp.arraySize, "PolitenessCard items count");

            var male = itemsProp.GetArrayElementAtIndex(0).objectReferenceValue as Transform;
            var female = itemsProp.GetArrayElementAtIndex(1).objectReferenceValue as Transform;
            Assert.IsNotNull(male, "Male item");
            Assert.IsNotNull(female, "Female item");

            var maleThai = male.Find("Thai")?.GetComponent<TextMeshProUGUI>();
            var femaleThai = female.Find("Thai")?.GetComponent<TextMeshProUGUI>();
            Assert.IsNotNull(maleThai, "Male/Thai TextMeshProUGUI");
            Assert.IsNotNull(femaleThai, "Female/Thai TextMeshProUGUI");

            var selectedColor = maleThai.color;
            var normalColor = femaleThai.color;
            Assert.AreNotEqual(selectedColor, normalColor, "Selected and normal colors should differ");

            Invoke(selection, "Select", 0);

            Canvas.ForceUpdateCanvases();
            maleThai.ForceMeshUpdate(true, true);
            femaleThai.ForceMeshUpdate(true, true);

            var maleSubMeshes = maleThai.GetComponentsInChildren<TMP_SubMeshUI>(true);
            var femaleSubMeshes = femaleThai.GetComponentsInChildren<TMP_SubMeshUI>(true);
            AssertSubMeshesUsePromptSemiBold(maleSubMeshes, "Male/Thai");
            AssertSubMeshesUsePromptSemiBold(femaleSubMeshes, "Female/Thai");

            Invoke(selection, "Select", 0);
            AssertSubMeshesActive(maleSubMeshes, "Male/Thai after Select(0)");
            AssertSubMeshesActive(femaleSubMeshes, "Female/Thai after Select(0)");
            Assert.AreEqual(selectedColor, maleThai.color, "Male/Thai color after Select(0)");
            Assert.AreEqual(normalColor, femaleThai.color, "Female/Thai color after Select(0)");

            Invoke(selection, "Select", 1);
            AssertSubMeshesActive(maleSubMeshes, "Male/Thai after Select(1)");
            AssertSubMeshesActive(femaleSubMeshes, "Female/Thai after Select(1)");
            Assert.AreEqual(normalColor, maleThai.color, "Male/Thai color after Select(1)");
            Assert.AreEqual(selectedColor, femaleThai.color, "Female/Thai color after Select(1)");

            Invoke(selection, "Select", 0);
            AssertSubMeshesActive(maleSubMeshes, "Male/Thai after second Select(0)");
            AssertSubMeshesActive(femaleSubMeshes, "Female/Thai after second Select(0)");
            Assert.AreEqual(selectedColor, maleThai.color, "Male/Thai color after second Select(0)");
            Assert.AreEqual(normalColor, femaleThai.color, "Female/Thai color after second Select(0)");
        }

        [Test]
        public void DesignSelection_SubMeshPresentBeforeCapture_RemainsActiveAndUntouched()
        {
            var selectionType = Type.GetType("Chang.UI.DesignSystem.DesignSelection, Assembly-CSharp");
            Assert.IsNotNull(selectionType, "DesignSelection type");

            var host = Track(new GameObject("SelectionHost", typeof(RectTransform)));
            var item0 = Track(new GameObject("Item0", typeof(RectTransform)));
            item0.transform.SetParent(host.transform, false);
            var item1 = Track(new GameObject("Item1", typeof(RectTransform)));
            item1.transform.SetParent(host.transform, false);

            var label0Go = Track(new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI)));
            label0Go.transform.SetParent(item0.transform, false);
            var label0 = label0Go.GetComponent<TextMeshProUGUI>();
            label0.color = Color.red;

            var subMeshGo = Track(new GameObject("TMP SubMeshUI", typeof(RectTransform), typeof(TMP_SubMeshUI)));
            subMeshGo.transform.SetParent(label0Go.transform, false);
            var subMesh = subMeshGo.GetComponent<TMP_SubMeshUI>();
            subMesh.color = Color.white;

            var check = Track(new GameObject("Check", typeof(RectTransform)));
            check.transform.SetParent(item0.transform, false);

            var label1Go = Track(new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI)));
            label1Go.transform.SetParent(item1.transform, false);
            var label1 = label1Go.GetComponent<TextMeshProUGUI>();
            label1.color = Color.blue;

            var selection = host.AddComponent(selectionType);
            var so = new SerializedObject(selection);
            var itemsProp = so.FindProperty("_items");
            itemsProp.arraySize = 2;
            itemsProp.GetArrayElementAtIndex(0).objectReferenceValue = item0.GetComponent<RectTransform>();
            itemsProp.GetArrayElementAtIndex(1).objectReferenceValue = item1.GetComponent<RectTransform>();
            so.FindProperty("_designSelectedIndex").intValue = 0;
            so.FindProperty("_designNormalIndex").intValue = 1;
            so.ApplyModifiedPropertiesWithoutUndo();

            Invoke(selection, "Select", 0);
            Assert.IsTrue(subMeshGo.activeSelf, "TMP_SubMeshUI active after Select(0)");
            Assert.AreEqual(Color.white, subMesh.color, "TMP_SubMeshUI color after Select(0)");
            Assert.AreEqual(Color.red, label0.color, "label0 color after Select(0)");
            Assert.AreEqual(Color.blue, label1.color, "label1 color after Select(0)");
            Assert.IsTrue(check.activeSelf, "Check active after Select(0)");

            Invoke(selection, "Select", 1);
            Assert.IsTrue(subMeshGo.activeSelf, "TMP_SubMeshUI active after Select(1)");
            Assert.AreEqual(Color.white, subMesh.color, "TMP_SubMeshUI color after Select(1)");
            Assert.AreEqual(Color.blue, label0.color, "label0 color after Select(1)");
            Assert.AreEqual(Color.red, label1.color, "label1 color after Select(1)");
            Assert.IsFalse(check.activeSelf, "Check hidden after Select(1)");

            Invoke(selection, "Select", 0);
            Assert.IsTrue(subMeshGo.activeSelf, "TMP_SubMeshUI active after second Select(0)");
            Assert.AreEqual(Color.white, subMesh.color, "TMP_SubMeshUI color after second Select(0)");
            Assert.AreEqual(Color.red, label0.color, "label0 color after second Select(0)");
            Assert.AreEqual(Color.blue, label1.color, "label1 color after second Select(0)");
            Assert.IsTrue(check.activeSelf, "Check active again after second Select(0)");
        }

        [Test]
        public void DesignStates_FirstApplyAfterSubMeshCreated_KeepsSubMeshActive()
        {
            var statesType = Type.GetType("Chang.UI.DesignSystem.DesignStates, Assembly-CSharp");
            Assert.IsNotNull(statesType, "DesignStates type");

            var target = Track(new GameObject("Target", typeof(RectTransform)));
            var targetLabel = Track(new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI)));
            targetLabel.transform.SetParent(target.transform, false);
            var subMeshGo = Track(new GameObject("TMP SubMeshUI", typeof(RectTransform), typeof(TMP_SubMeshUI)));
            subMeshGo.transform.SetParent(targetLabel.transform, false);
            var extra = Track(new GameObject("Extra", typeof(RectTransform)));
            extra.transform.SetParent(target.transform, false);

            var statePrefab = Track(new GameObject("StatePrefab", typeof(RectTransform)));
            var stateLabel = Track(new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI)));
            stateLabel.transform.SetParent(statePrefab.transform, false);

            var states = target.AddComponent(statesType);
            var so = new SerializedObject(states);
            var listProp = so.FindProperty("_states");
            listProp.arraySize = 1;
            var element = listProp.GetArrayElementAtIndex(0);
            element.FindPropertyRelative("Name").stringValue = "Default";
            element.FindPropertyRelative("Prefab").objectReferenceValue = statePrefab;
            so.ApplyModifiedPropertiesWithoutUndo();

            Invoke(states, "Apply", "Default");
            Assert.IsTrue(subMeshGo.activeSelf, "TMP_SubMeshUI active after first Apply");
            Assert.IsFalse(extra.activeSelf, "Extra child deactivated after first Apply");
        }

        private static Component FindComponent(GameObject root, string typeName)
        {
            foreach (var c in root.GetComponents<MonoBehaviour>())
            {
                if (c != null && c.GetType().Name == typeName)
                {
                    return c;
                }
            }

            return null;
        }

        private static void Invoke(Component target, string methodName, object arg)
        {
            var method = target.GetType().GetMethod(methodName, BindingFlags.Public | BindingFlags.Instance);
            Assert.IsNotNull(method, $"{target.GetType().Name}.{methodName}");
            method.Invoke(target, new[] { arg });
        }

        private static void AssertSubMeshesUsePromptSemiBold(TMP_SubMeshUI[] subMeshes, string label)
        {
            Assert.IsNotEmpty(subMeshes, $"{label} should spawn TMP_SubMeshUI for middle dot");
            var hasPromptSemiBold = false;
            foreach (var subMesh in subMeshes)
            {
                Assert.IsTrue(subMesh.gameObject.activeSelf, $"{label} {subMesh.name} activeSelf");
                Assert.IsTrue(subMesh.gameObject.activeInHierarchy, $"{label} {subMesh.name} activeInHierarchy");
                if (subMesh.fontAsset != null && subMesh.fontAsset.name == "Prompt-SemiBold SDF")
                {
                    hasPromptSemiBold = true;
                }
            }

            Assert.IsTrue(hasPromptSemiBold, $"{label} should have TMP_SubMeshUI using Prompt-SemiBold SDF");
        }

        private static void AssertSubMeshesActive(TMP_SubMeshUI[] subMeshes, string context)
        {
            foreach (var subMesh in subMeshes)
            {
                Assert.IsTrue(subMesh.gameObject.activeSelf, $"{context}: {subMesh.name} activeSelf");
                Assert.IsTrue(subMesh.gameObject.activeInHierarchy, $"{context}: {subMesh.name} activeInHierarchy");
            }
        }
    }
}
