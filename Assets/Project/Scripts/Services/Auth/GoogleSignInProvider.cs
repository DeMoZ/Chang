using System.Threading.Tasks;
using UnityEngine;

namespace Chang.Services.Auth
{
    public class GoogleSignInProvider : IBackendAuthProvider
    {
        public const string ProviderId = "google";

        private readonly string _clientId;

        public GoogleSignInProvider(GoogleSignInConfig config)
        {
            _clientId = config != null ? config.WebClientId : null;
        }

        public string Id => ProviderId;

        public bool IsSupported => IsPlatformSupported && !string.IsNullOrEmpty(_clientId);

        private static bool IsPlatformSupported =>
#if UNITY_EDITOR
            false;
#elif UNITY_WEBGL || UNITY_ANDROID
            true;
#else
            false;
#endif

        public Task<ExternalAuthCredential> RequestCredentialAsync()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return GoogleWebSignIn.RequestCredentialAsync(_clientId);
#elif UNITY_ANDROID && !UNITY_EDITOR
            return GoogleAndroidSignIn.RequestCredentialAsync(_clientId);
#else
            Debug.LogWarning($"[{nameof(GoogleSignInProvider)}] Google sign-in is not supported on {Application.platform}");
            return Task.FromException<ExternalAuthCredential>(new GoogleSignInException("not supported on this platform"));
#endif
        }
    }

    public class GoogleSignInException : System.Exception
    {
        public GoogleSignInException(string message) : base($"Google sign-in failed: {message}")
        {
        }
    }
}
