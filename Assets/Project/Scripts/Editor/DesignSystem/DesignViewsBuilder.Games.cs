using Chang.Games;
using Chang.UI;
using Chang.UI.DesignSystem;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Chang.Editor.DesignSystem
{
    public static partial class DesignViewsBuilder
    {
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

                var error = Child(list, "Error");
                var errorLayout = GetOrAdd<VerticalLayoutGroup>(error);
                errorLayout.spacing = 16f;
                errorLayout.childAlignment = TextAnchor.MiddleCenter;
                errorLayout.childControlWidth = errorLayout.childControlHeight = true;
                errorLayout.childForceExpandWidth = true;
                errorLayout.childForceExpandHeight = false;
                var errorText = CopyText(Child(error, "Text").gameObject, Q<TMP_Text>(Component("GameCard/Available"), "Texts|Description"));
                var retry = CardButton("Button/Primary", error, "Retry", "Games.Retry", "Retry");
                Hide(error);

                Scroll(root, content, TabBarClearance);

                var view = GetOrAdd<GamesView>(root);
                Set(view,
                    ("titleText", Q<TMP_Text>(root, "Content|Header|Titles|Title")),
                    ("cardContainer", list),
                    ("errorRoot", error.gameObject),
                    ("errorText", errorText),
                    ("retryButton", retry),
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
    }
}
