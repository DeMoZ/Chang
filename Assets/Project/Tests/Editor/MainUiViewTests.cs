using System.Collections.Generic;
using System.Reflection;
using Chang;
using Chang.UI;
using Chang.UI.DesignSystem;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public class MainUiViewTests
{
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

    private static GameObject InstantiateInactive()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Project/UI/Views/MainUI.prefab");
        Assert.IsNotNull(prefab);
        var parent = new GameObject("InactiveParent");
        parent.SetActive(false);
        try
        {
            var instance = Object.Instantiate(prefab, parent.transform);
            instance.SetActive(false);
            instance.transform.SetParent(null, false);
            return instance;
        }
        finally
        {
            Object.DestroyImmediate(parent);
        }
    }

    private static Toggle GetToggle(MainUiView view, string fieldName)
    {
        var tabToggle = (TabToggle)typeof(MainUiView).GetField(fieldName, PrivateInstance).GetValue(view);
        return (Toggle)typeof(TabToggle).GetField("_toggle", PrivateInstance).GetValue(tabToggle);
    }

    private static ToggleGroup GetToggleGroup(MainUiView view)
    {
        return (ToggleGroup)typeof(MainUiView).GetField("toggleGroup", PrivateInstance).GetValue(view);
    }

    private static string GetTabBarState(MainUiView view)
    {
        return ((DesignStates)typeof(MainUiView).GetField("tabBarStates", PrivateInstance).GetValue(view)).Current;
    }

    private static void InvokeOnEnable(MainUiView view)
    {
        typeof(MainUiView).GetMethod("OnEnable", PrivateInstance).Invoke(view, null);
    }

    private static void AssertOnlyOn(MainUiView view, string expectedField)
    {
        string[] fields = { "vocabularyToggle", "sentencesToggle", "repetitionToggle", "gamesToggle", "profileToggle" };
        foreach (string field in fields)
        {
            bool expected = field == expectedField;
            Assert.AreEqual(expected, GetToggle(view, field).isOn, $"{field}.isOn");
        }
    }

    [Test]
    public void Enter_GamesTab_SuppressesStrayCallbacksAndSelectsOnlyGames()
    {
        var instance = InstantiateInactive();
        try
        {
            var view = instance.GetComponent<MainUiView>();
            var events = new List<(bool, MainTabType)>();
            view.Init((isOn, tab) => events.Add((isOn, tab)));
            InvokeOnEnable(view);

            view.Enter(MainTabType.Games);

            Assert.IsEmpty(events);
            AssertOnlyOn(view, "gamesToggle");
            Assert.AreEqual("Games", GetTabBarState(view));

            GetToggleGroup(view).EnsureValidState();

            Assert.IsEmpty(events);
            AssertOnlyOn(view, "gamesToggle");
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
    }

    [Test]
    public void Enter_SwitchingTabWhileInactive_SelectsNewTabWithoutStrayCallbacks()
    {
        var instance = InstantiateInactive();
        try
        {
            var view = instance.GetComponent<MainUiView>();
            var events = new List<(bool, MainTabType)>();
            view.Init((isOn, tab) => events.Add((isOn, tab)));
            InvokeOnEnable(view);

            view.Enter(MainTabType.Games);
            instance.SetActive(false);
            events.Clear();

            view.Enter(MainTabType.Vocabulary);

            Assert.IsEmpty(events);
            AssertOnlyOn(view, "vocabularyToggle");
            Assert.AreEqual("Words", GetTabBarState(view));

            GetToggleGroup(view).EnsureValidState();

            Assert.IsEmpty(events);
            AssertOnlyOn(view, "vocabularyToggle");
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
    }

    [Test]
    public void EnableToggleType_AfterEnter_RaisesTabChanged()
    {
        var instance = InstantiateInactive();
        try
        {
            var view = instance.GetComponent<MainUiView>();
            var events = new List<(bool, MainTabType)>();
            view.Init((isOn, tab) => events.Add((isOn, tab)));
            InvokeOnEnable(view);

            view.Enter(MainTabType.Games);
            view.EnableToggleType(MainTabType.Profile);

            CollectionAssert.Contains(events, (true, MainTabType.Profile));
            AssertOnlyOn(view, "profileToggle");
            Assert.AreEqual("Profile", GetTabBarState(view));
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
    }

    [Test]
    public void Enter_MultipleTogglesOnWhileInactive_SuppressesCallbackAndSelectsOnlyGames()
    {
        var instance = InstantiateInactive();
        try
        {
            var view = instance.GetComponent<MainUiView>();
            var events = new List<(bool, MainTabType)>();
            view.Init((isOn, tab) => events.Add((isOn, tab)));
            InvokeOnEnable(view);
            GetToggle(view, "vocabularyToggle").SetIsOnWithoutNotify(true);
            GetToggle(view, "gamesToggle").SetIsOnWithoutNotify(true);

            view.Enter(MainTabType.Games);

            Assert.IsEmpty(events);
            AssertOnlyOn(view, "gamesToggle");
            Assert.AreEqual("Games", GetTabBarState(view));
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
    }

    [Test]
    public void ShowTab_WhileInactive_ClearsPreviousToggle()
    {
        var instance = InstantiateInactive();
        try
        {
            var view = instance.GetComponent<MainUiView>();
            view.ShowTab(MainTabType.Games);
            view.ShowTab(MainTabType.Vocabulary);

            AssertOnlyOn(view, "vocabularyToggle");
            Assert.AreEqual("Words", GetTabBarState(view));
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
    }
}
