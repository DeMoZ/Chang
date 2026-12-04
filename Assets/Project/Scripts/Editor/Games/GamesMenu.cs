using Chang.Games;
using UnityEditor;
using UnityEngine;
using Zenject;

namespace Chang.Editor.Games
{
    public static class GamesMenu
    {
        private const string ProductId = "mytharmy.full";
        private const string GrantPath = "Chang/Games/Grant mytharmy.full";
        private const string RevokePath = "Chang/Games/Revoke mytharmy.full";

        [MenuItem(GrantPath)]
        private static void Grant() => Resolve()?.Grant(ProductId, EntitlementService.DevSource);

        [MenuItem(RevokePath)]
        private static void Revoke() => Resolve()?.Revoke(ProductId);

        [MenuItem(GrantPath, true)]
        [MenuItem(RevokePath, true)]
        private static bool IsPlaying() => Application.isPlaying;

        private static EntitlementService Resolve()
        {
            SceneContext context = Object.FindFirstObjectByType<SceneContext>();
            return context != null && context.Container != null ? context.Container.TryResolve<EntitlementService>() : null;
        }
    }
}
