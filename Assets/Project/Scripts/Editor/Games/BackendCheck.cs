using Chang.Services.Backend;
using UnityEditor;
using UnityEngine;
using Zenject;

namespace Chang.Editor.Games
{
    public static class BackendCheck
    {
        [MenuItem("Chang/Games/Check backend")]
        private static async void Check()
        {
            if (!EditorApplication.isPlaying)
            {
                Debug.Log("Check backend needs Play mode");
                return;
            }

            var client = ProjectContext.Instance.Container.Resolve<BackendClient>();
            var result = await client.GetMeAsync();
            if (result.IsSuccess)
            {
                Debug.Log($"Backend /v1/me: playerId {result.Data.PlayerId}, env {result.Data.Env}, provider {result.Data.SignInProvider}");
            }
            else
            {
                Debug.LogError($"Backend /v1/me failed: {result.StatusCode} {result.Error?.Code} {result.Error?.Message}");
            }
        }
    }
}
