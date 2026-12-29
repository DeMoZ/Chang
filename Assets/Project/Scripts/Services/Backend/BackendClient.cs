using System;
using System.Globalization;
using System.Text;
using System.Threading;
using Chang.Resources;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json;
using Unity.Services.Authentication;
using UnityEngine.Networking;
using Zenject;
using Debug = DMZ.DebugSystem.DMZLogger;

namespace Chang.Services.Backend
{
    public class BackendError
    {
        [JsonProperty("code")] public string Code;
        [JsonProperty("message")] public string Message;
    }

    public class BackendMe
    {
        [JsonProperty("playerId")] public string PlayerId;
        [JsonProperty("env")] public string Env;
        [JsonProperty("signInProvider")] public string SignInProvider;
    }

    public class BackendResult<T>
    {
        public bool IsSuccess;
        public long StatusCode;
        public T Data;
        public BackendError Error;
    }

    public class BackendClient
    {
        private const int MaxRetries = 3;
        private const float DefaultBackoffSeconds = 1f;
        private const float MaxRetryAfterSeconds = 30f;
        private const int TimeoutSeconds = 15;

        private readonly AuthorizationService _authorizationService;

        protected BackendClient()
        {
        }

        [Inject]
        public BackendClient(AuthorizationService authorizationService)
        {
            _authorizationService = authorizationService;
        }

        public UniTask<BackendResult<BackendMe>> GetMeAsync(CancellationToken ct = default) => GetAsync<BackendMe>("/v1/me", ct: ct);

        public UniTask<BackendResult<T>> GetAsync<T>(string path, bool authorized = true, CancellationToken ct = default) =>
            SendAsync<T>(UnityWebRequest.kHttpVerbGET, path, null, authorized, ct);

        public UniTask<BackendResult<T>> PutAsync<T>(string path, object body, CancellationToken ct = default) =>
            SendAsync<T>(UnityWebRequest.kHttpVerbPUT, path, body, ct: ct);

        public UniTask<BackendResult<T>> PostAsync<T>(string path, object body, CancellationToken ct = default) =>
            SendAsync<T>(UnityWebRequest.kHttpVerbPOST, path, body, ct: ct);

        public UniTask<BackendResult<T>> DeleteAsync<T>(string path, CancellationToken ct = default) =>
            SendAsync<T>(UnityWebRequest.kHttpVerbDELETE, path, null, ct: ct);

        public virtual async UniTask<BackendResult<T>> SendAsync<T>(string method, string path, object body, bool authorized = true, CancellationToken ct = default)
        {
            string url = $"{AppEnvironment.BackendUrl}{path}";
            byte[] payload = body != null ? Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(body)) : null;

            for (int attempt = 0; ; attempt++)
            {
                using var request = new UnityWebRequest(url, method)
                {
                    downloadHandler = new DownloadHandlerBuffer(),
                    timeout = TimeoutSeconds,
                };

                if (payload != null)
                {
                    request.uploadHandler = new UploadHandlerRaw(payload) { contentType = "application/json" };
                }

                request.SetRequestHeader("Accept", "application/json");
                if (authorized)
                {
                    string token = AuthenticationService.Instance.AccessToken;
                    if (!string.IsNullOrEmpty(token))
                    {
                        request.SetRequestHeader("Authorization", $"Bearer {token}");
                    }
                }

                try
                {
                    await request.SendWebRequest().ToUniTask(cancellationToken: ct);
                }
                catch (UnityWebRequestException)
                {
                }

                long status = request.responseCode;
                Debug.Log($"[{nameof(BackendClient)}] [{nameof(SendAsync)}] {method} {path} -> {status}");

                bool isRetryable = status == 429 || status >= 500;
                if (isRetryable && attempt < MaxRetries)
                {
                    await UniTask.Delay(TimeSpan.FromSeconds(GetRetryDelay(request, attempt)), DelayType.Realtime, cancellationToken: ct);
                    continue;
                }

                if (status == 401 && authorized)
                {
                    _authorizationService.RequestAuthentication();
                }

                return CreateResult<T>(request, status);
            }
        }

        private static float GetRetryDelay(UnityWebRequest request, int attempt)
        {
            string header = request.GetResponseHeader("Retry-After");
            if (float.TryParse(header, NumberStyles.Float, CultureInfo.InvariantCulture, out float seconds) && seconds >= 0)
            {
                return Math.Min(seconds, MaxRetryAfterSeconds);
            }

            return DefaultBackoffSeconds * (attempt + 1);
        }

        private static BackendResult<T> CreateResult<T>(UnityWebRequest request, long status)
        {
            var result = new BackendResult<T> { StatusCode = status };
            string text = request.downloadHandler?.text;

            if (request.result == UnityWebRequest.Result.Success)
            {
                try
                {
                    result.Data = string.IsNullOrEmpty(text) ? default : JsonConvert.DeserializeObject<T>(text);
                    result.IsSuccess = true;
                }
                catch (JsonException)
                {
                    result.Error = new BackendError { Code = "invalid-response", Message = "The response is not valid JSON" };
                }

                return result;
            }

            try
            {
                result.Error = string.IsNullOrEmpty(text) ? null : JsonConvert.DeserializeObject<BackendError>(text);
            }
            catch (JsonException)
            {
            }

            result.Error ??= new BackendError { Code = status == 0 ? "network-error" : "http-error", Message = request.error };
            return result;
        }
    }
}
