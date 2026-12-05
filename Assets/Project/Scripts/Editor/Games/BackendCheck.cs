using Chang.Services.Backend;
using UnityEditor;
using Zenject;
using Debug = DMZ.DebugSystem.DMZLogger;

namespace Chang.Editor.Games
{
    public static class BackendCheck
    {
        [MenuItem("Chang/Games/Check backend")]
        private static async void Check()
        {
            if (!EditorApplication.isPlaying)
            {
                Debug.Log($"[{nameof(BackendCheck)}] [{nameof(Check)}] Check backend needs Play mode");
                return;
            }

            var client = ProjectContext.Instance.Container.Resolve<BackendClient>();
            var result = await client.GetMeAsync();
            if (result.IsSuccess)
            {
                Debug.Log($"[{nameof(BackendCheck)}] [{nameof(Check)}] Backend /v1/me: playerId {result.Data.PlayerId}, env {result.Data.Env}, provider {result.Data.SignInProvider}");
            }
            else
            {
                Debug.LogError($"[{nameof(BackendCheck)}] [{nameof(Check)}] Backend /v1/me failed: {result.StatusCode} {result.Error?.Code} {result.Error?.Message}");
            }
        }
    }
}
