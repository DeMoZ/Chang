using System.Threading.Tasks;
using UnityEngine;

namespace Chang.Services.Auth
{
    internal static class GoogleAndroidSignIn
    {
        private const string BridgeClass = "com.roman.kolychev.chang.googlesignin.GoogleSignInBridge";

        public static Task<ExternalAuthCredential> RequestCredentialAsync(string clientId)
        {
            var tcs = new TaskCompletionSource<ExternalAuthCredential>(TaskCreationOptions.RunContinuationsAsynchronously);

            try
            {
                using var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
                using var bridge = new AndroidJavaClass(BridgeClass);
                bridge.CallStatic("signIn", activity, clientId, new Callback(tcs));
            }
            catch (System.Exception e)
            {
                tcs.TrySetException(e);
            }

            return tcs.Task;
        }

        private class Callback : AndroidJavaProxy
        {
            private readonly TaskCompletionSource<ExternalAuthCredential> _tcs;

            public Callback(TaskCompletionSource<ExternalAuthCredential> tcs) : base(BridgeClass + "$Callback")
            {
                _tcs = tcs;
            }

            // ReSharper disable InconsistentNaming: called from Java
            public void onSuccess(string idToken) =>
                _tcs.TrySetResult(string.IsNullOrEmpty(idToken) ? null : new ExternalAuthCredential(GoogleSignInProvider.ProviderId, idToken, null));

            public void onCanceled() => _tcs.TrySetResult(null);

            public void onError(string message) => _tcs.TrySetException(new GoogleSignInException(message));
            // ReSharper restore InconsistentNaming
        }
    }
}
