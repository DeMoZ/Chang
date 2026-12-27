using System;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using AOT;
using Newtonsoft.Json;

namespace Chang.Services.Auth
{
    public static class GoogleWebSignIn
    {
        private const int StatusSuccess = 0;
        private const int StatusCanceled = 1;

        private delegate void ResultCallback(int status, string value);

        private static TaskCompletionSource<ExternalAuthCredential> _tcs;

        private sealed class WebCredentialPayload
        {
            [JsonProperty("idToken")] public string IdToken { get; set; }
            [JsonProperty("nonce")] public string Nonce { get; set; }
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern void ChangGoogleSignIn_Start(string clientId, ResultCallback callback);
#else
        private static void ChangGoogleSignIn_Start(string clientId, ResultCallback callback)
        {
            callback(2, "the jslib works only in a WebGL player");
        }
#endif

        public static Task<ExternalAuthCredential> RequestCredentialAsync(string clientId)
        {
            _tcs?.TrySetResult(null);
            var tcs = new TaskCompletionSource<ExternalAuthCredential>(TaskCreationOptions.RunContinuationsAsynchronously);
            _tcs = tcs;
            ChangGoogleSignIn_Start(clientId, OnResult);
            return tcs.Task;
        }

        public static ExternalAuthCredential ParseCredentialPayload(string payload, string providerId = GoogleSignInProvider.ProviderId)
        {
            if (string.IsNullOrWhiteSpace(payload))
            {
                return null;
            }

            string trimmed = payload.Trim();
            if (trimmed.StartsWith("{"))
            {
                try
                {
                    var parsed = JsonConvert.DeserializeObject<WebCredentialPayload>(trimmed);
                    if (parsed == null || string.IsNullOrEmpty(parsed.IdToken))
                    {
                        return null;
                    }

                    return new ExternalAuthCredential(providerId, parsed.IdToken, string.IsNullOrEmpty(parsed.Nonce) ? null : parsed.Nonce);
                }
                catch (JsonException)
                {
                    return null;
                }
            }

            return new ExternalAuthCredential(providerId, trimmed, null);
        }

        [MonoPInvokeCallback(typeof(ResultCallback))]
        private static void OnResult(int status, string value)
        {
            var tcs = _tcs;
            _tcs = null;
            if (tcs == null)
            {
                return;
            }

            switch (status)
            {
                case StatusSuccess:
                    ExternalAuthCredential credential = ParseCredentialPayload(value);
                    if (credential != null)
                    {
                        tcs.TrySetResult(credential);
                    }
                    else
                    {
                        tcs.TrySetException(new GoogleSignInException("invalid credential payload"));
                    }
                    break;
                case StatusCanceled:
                    tcs.TrySetResult(null);
                    break;
                default:
                    tcs.TrySetException(new GoogleSignInException(value));
                    break;
            }
        }
    }
}
