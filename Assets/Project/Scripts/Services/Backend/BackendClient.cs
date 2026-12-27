using System;
using System.Globalization;
using System.Text;
using System.Threading;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine.Networking;
using Debug = DMZ.DebugSystem.DMZLogger;

namespace Chang.Services.Backend
{
    public interface IBackendTokenProvider
    {
        string AccessToken { get; }
        bool LastRefreshWasUnauthorized { get; }
        UniTask<bool> EnsureValidAccessTokenAsync(bool forceRefresh, CancellationToken ct);
        void OnAuthenticationFailed();
    }

    public sealed class BackendError
    {
        public int StatusCode { get; }
        public string Code { get; }
        public string Message { get; }
        public bool IsNetworkError { get; }
        public bool IsTimeout { get; }
        public double? RetryAfterSeconds { get; }

        public BackendError(int statusCode, string code, string message, bool isNetworkError = false, bool isTimeout = false, double? retryAfterSeconds = null)
        {
            StatusCode = statusCode;
            Code = code ?? string.Empty;
            Message = message ?? string.Empty;
            IsNetworkError = isNetworkError;
            IsTimeout = isTimeout;
            RetryAfterSeconds = retryAfterSeconds;
        }
    }

    public sealed class BackendResult<T>
    {
        public bool IsSuccess { get; }
        public int StatusCode { get; }
        public T Data { get; }
        public BackendError Error { get; }

        private BackendResult(bool isSuccess, int statusCode, T data, BackendError error)
        {
            IsSuccess = isSuccess;
            StatusCode = statusCode;
            Data = data;
            Error = error;
        }

        public static BackendResult<T> Success(int statusCode, T data) => new(true, statusCode, data, null);
        public static BackendResult<T> Failure(BackendError error) => new(false, error?.StatusCode ?? 0, default, error);
    }

    public sealed class BackendHttpRequest
    {
        public string Method { get; }
        public string Url { get; }
        public string JsonBody { get; }
        public string BearerToken { get; }
        public int TimeoutSeconds { get; }

        public BackendHttpRequest(string method, string url, string jsonBody, string bearerToken, int timeoutSeconds)
        {
            Method = method;
            Url = url;
            JsonBody = jsonBody;
            BearerToken = bearerToken;
            TimeoutSeconds = timeoutSeconds;
        }
    }

    public sealed class BackendHttpResponse
    {
        public int StatusCode { get; }
        public string Body { get; }
        public string Error { get; }
        public bool IsNetworkError { get; }
        public bool IsTimeout { get; }
        public string RetryAfterHeader { get; }

        public BackendHttpResponse(int statusCode, string body, string error = null, bool isNetworkError = false, bool isTimeout = false, string retryAfterHeader = null)
        {
            StatusCode = statusCode;
            Body = body;
            Error = error;
            IsNetworkError = isNetworkError;
            IsTimeout = isTimeout;
            RetryAfterHeader = retryAfterHeader;
        }
    }

    public class BackendClient
    {
        public const int DefaultMaxRetries = 3;
        public const int DefaultTimeoutSeconds = 15;
        public const double MaxRetryDelaySeconds = 10.0;

        private static readonly JsonSerializerSettings SerializerSettings = new()
        {
            NullValueHandling = NullValueHandling.Ignore,
            DateTimeZoneHandling = DateTimeZoneHandling.Utc,
        };

        private readonly string _baseUrl;
        private readonly IBackendTokenProvider _tokenProvider;
        private readonly Func<BackendHttpRequest, CancellationToken, UniTask<BackendHttpResponse>> _transport;
        private readonly Func<TimeSpan, CancellationToken, UniTask> _delay;
        private readonly int _maxRetries;
        private readonly int _timeoutSeconds;

        public string BaseUrl => _baseUrl;

        public BackendClient(
            string baseUrl,
            IBackendTokenProvider tokenProvider = null,
            Func<BackendHttpRequest, CancellationToken, UniTask<BackendHttpResponse>> transport = null,
            Func<TimeSpan, CancellationToken, UniTask> delay = null,
            int maxRetries = DefaultMaxRetries,
            int timeoutSeconds = DefaultTimeoutSeconds)
        {
            _baseUrl = (baseUrl ?? string.Empty).TrimEnd('/');
            _tokenProvider = tokenProvider;
            _transport = transport ?? SendUnityWebRequestAsync;
            _delay = delay ?? ((span, ct) => UniTask.Delay(span, cancellationToken: ct));
            _maxRetries = Math.Max(0, maxRetries);
            _timeoutSeconds = timeoutSeconds > 0 ? timeoutSeconds : DefaultTimeoutSeconds;
        }

        public UniTask<BackendResult<T>> GetAsync<T>(string path, CancellationToken ct = default)
        {
            return SendAsync<T>("GET", path, null, anonymous: false, ct);
        }

        public UniTask<BackendResult<T>> PostAsync<T>(string path, object body = null, CancellationToken ct = default)
        {
            return SendAsync<T>("POST", path, body, anonymous: false, ct);
        }

        public UniTask<BackendResult<T>> PutAsync<T>(string path, object body = null, CancellationToken ct = default)
        {
            return SendAsync<T>("PUT", path, body, anonymous: false, ct);
        }

        public UniTask<BackendResult<T>> DeleteAsync<T>(string path, CancellationToken ct = default)
        {
            return SendAsync<T>("DELETE", path, null, anonymous: false, ct);
        }

        public UniTask<BackendResult<JObject>> GetMeAsync(CancellationToken ct = default)
        {
            return GetAsync<JObject>("/v1/me", ct);
        }

        public UniTask<BackendResult<T>> SendAnonymousAsync<T>(string method, string path, object body = null, CancellationToken ct = default)
        {
            return SendAsync<T>(method, path, body, anonymous: true, ct);
        }

        public async UniTask<BackendResult<T>> SendAsync<T>(
            string method,
            string path,
            object body = null,
            bool anonymous = false,
            CancellationToken ct = default,
            bool notifyAuthFailure = true)
        {
            string normalizedPath = string.IsNullOrEmpty(path) ? "/" : (path.StartsWith("/") ? path : "/" + path);
            string url = _baseUrl + normalizedPath;
            string jsonBody = body != null ? JsonConvert.SerializeObject(body, SerializerSettings) : null;
            bool refreshedAfter401 = false;

            if (!anonymous && _tokenProvider != null)
            {
                bool hasToken = await _tokenProvider.EnsureValidAccessTokenAsync(false, ct);
                if (!hasToken || string.IsNullOrEmpty(_tokenProvider.AccessToken))
                {
                    if (_tokenProvider.LastRefreshWasUnauthorized)
                    {
                        if (notifyAuthFailure)
                        {
                            _tokenProvider.OnAuthenticationFailed();
                        }

                        return BackendResult<T>.Failure(new BackendError(401, "unauthorized", "Authentication required."));
                    }

                    return BackendResult<T>.Failure(new BackendError(0, "network_error", "Could not refresh session.", isNetworkError: true));
                }
            }

            int retryCount = 0;
            while (true)
            {
                ct.ThrowIfCancellationRequested();

                string bearer = anonymous ? null : _tokenProvider?.AccessToken;
                var request = new BackendHttpRequest(method, url, jsonBody, bearer, _timeoutSeconds);
                BackendHttpResponse response;
                try
                {
                    response = await _transport(request, ct);
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[BackendClient] {method} {normalizedPath} transport error: {e.GetType().Name}");
                    return BackendResult<T>.Failure(new BackendError(0, "network_error", "Network request failed.", isNetworkError: true));
                }

                if (response.IsNetworkError || response.IsTimeout)
                {
                    string code = response.IsTimeout ? "timeout" : "network_error";
                    string message = response.IsTimeout ? "Request timed out." : "Network request failed.";
                    Debug.LogWarning($"[BackendClient] {method} {normalizedPath} failed: {code}");
                    return BackendResult<T>.Failure(new BackendError(0, code, message, response.IsNetworkError, response.IsTimeout));
                }

                int status = response.StatusCode;
                if (status >= 200 && status < 300)
                {
                    if (typeof(T) == typeof(string))
                    {
                        return BackendResult<T>.Success(status, (T)(object)(response.Body ?? string.Empty));
                    }

                    if (status == 204 || string.IsNullOrWhiteSpace(response.Body))
                    {
                        return BackendResult<T>.Success(status, default);
                    }

                    try
                    {
                        T parsed = JsonConvert.DeserializeObject<T>(response.Body, SerializerSettings);
                        return BackendResult<T>.Success(status, parsed);
                    }
                    catch (JsonException e)
                    {
                        Debug.LogWarning($"[BackendClient] {method} {normalizedPath} invalid JSON ({status}): {e.Message}");
                        return BackendResult<T>.Failure(new BackendError(status, "invalid_response", "Invalid server response."));
                    }
                }

                if (status == 401 && !anonymous && _tokenProvider != null && !refreshedAfter401)
                {
                    refreshedAfter401 = true;
                    bool refreshed = await _tokenProvider.EnsureValidAccessTokenAsync(true, ct);
                    if (refreshed && !string.IsNullOrEmpty(_tokenProvider.AccessToken))
                    {
                        continue;
                    }

                    if (_tokenProvider.LastRefreshWasUnauthorized)
                    {
                        if (notifyAuthFailure)
                        {
                            _tokenProvider.OnAuthenticationFailed();
                        }

                        return BackendResult<T>.Failure(ParseError(status, response.Body, response.RetryAfterHeader));
                    }

                    return BackendResult<T>.Failure(new BackendError(0, "network_error", "Could not refresh session.", isNetworkError: true));
                }

                if ((status == 429 || (status >= 500 && status <= 599)) && retryCount < _maxRetries)
                {
                    retryCount++;
                    double? retryAfter = ParseRetryAfterSeconds(response.RetryAfterHeader);
                    double delaySeconds = retryAfter ?? Math.Min(MaxRetryDelaySeconds, Math.Pow(2, retryCount - 1) * 0.5);
                    delaySeconds = Math.Clamp(delaySeconds, 0.0, MaxRetryDelaySeconds);
                    Debug.LogWarning($"[BackendClient] {method} {normalizedPath} HTTP {status}, retry {retryCount}/{_maxRetries} in {delaySeconds:0.##}s");
                    await _delay(TimeSpan.FromSeconds(delaySeconds), ct);
                    continue;
                }

                BackendError error = ParseError(status, response.Body, response.RetryAfterHeader);
                Debug.LogWarning($"[BackendClient] {method} {normalizedPath} HTTP {status} code={error.Code}");
                return BackendResult<T>.Failure(error);
            }
        }

        public static BackendError ParseError(int statusCode, string body, string retryAfterHeader = null)
        {
            string code = string.Empty;
            string message = string.Empty;

            if (!string.IsNullOrWhiteSpace(body))
            {
                try
                {
                    var obj = JObject.Parse(body);
                    JToken errorToken = obj["error"];
                    if (errorToken is JObject errorObj)
                    {
                        code = errorObj.Value<string>("code") ?? string.Empty;
                        message = errorObj.Value<string>("message") ?? string.Empty;
                    }
                    else
                    {
                        code = obj.Value<string>("code") ?? (errorToken?.Type == JTokenType.String ? errorToken.Value<string>() : string.Empty) ?? string.Empty;
                        message = obj.Value<string>("message") ?? string.Empty;
                    }
                }
                catch (JsonException)
                {
                }
            }

            if (string.IsNullOrEmpty(code))
            {
                code = statusCode switch
                {
                    401 => "unauthorized",
                    403 => "forbidden",
                    404 => "not_found",
                    409 => "conflict",
                    429 => "rate_limited",
                    _ when statusCode >= 500 => "server_error",
                    _ => "http_error",
                };
            }

            return new BackendError(statusCode, code, message, retryAfterSeconds: ParseRetryAfterSeconds(retryAfterHeader));
        }

        public static double? ParseRetryAfterSeconds(string headerValue)
        {
            if (string.IsNullOrWhiteSpace(headerValue))
            {
                return null;
            }

            string trimmed = headerValue.Trim();
            if (double.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out double seconds) && seconds >= 0)
            {
                return seconds;
            }

            if (DateTimeOffset.TryParse(trimmed, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out DateTimeOffset target))
            {
                double delta = (target - DateTimeOffset.UtcNow).TotalSeconds;
                return Math.Max(0.0, delta);
            }

            return null;
        }

        private static async UniTask<BackendHttpResponse> SendUnityWebRequestAsync(BackendHttpRequest request, CancellationToken ct)
        {
            using var uwr = new UnityWebRequest(request.Url, request.Method);
            uwr.downloadHandler = new DownloadHandlerBuffer();
            uwr.timeout = request.TimeoutSeconds;

            if (request.JsonBody != null)
            {
                byte[] bodyBytes = Encoding.UTF8.GetBytes(request.JsonBody);
                uwr.uploadHandler = new UploadHandlerRaw(bodyBytes);
                uwr.SetRequestHeader("Content-Type", "application/json");
            }

            uwr.SetRequestHeader("Accept", "application/json");
            if (!string.IsNullOrEmpty(request.BearerToken))
            {
                uwr.SetRequestHeader("Authorization", "Bearer " + request.BearerToken);
            }

            try
            {
                await uwr.SendWebRequest().ToUniTask(cancellationToken: ct);
            }
            catch (UnityWebRequestException)
            {
            }

            string retryAfter = uwr.GetResponseHeader("Retry-After");
            bool isTimeout = uwr.result == UnityWebRequest.Result.ConnectionError &&
                             !string.IsNullOrEmpty(uwr.error) &&
                             uwr.error.IndexOf("timeout", StringComparison.OrdinalIgnoreCase) >= 0;
            bool isNetworkError = uwr.result == UnityWebRequest.Result.ConnectionError && !isTimeout;
            int statusCode = (int)uwr.responseCode;
            string body = uwr.downloadHandler?.text;

            return new BackendHttpResponse(statusCode, body, uwr.error, isNetworkError, isTimeout, retryAfter);
        }
    }
}
