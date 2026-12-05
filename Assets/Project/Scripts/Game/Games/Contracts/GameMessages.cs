using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Chang.Games.Contracts
{
    public static class HostProtocol
    {
        public const int Version = 1;
    }

    public static class GameMessageTypes
    {
        public const string Ready = "ready";
        public const string Launch = "launch";
        public const string AuthRefresh = "auth.refresh";
        public const string AuthToken = "auth.token";
        public const string Exit = "exit";
        public const string Back = "back";
        public const string Pause = "pause";
        public const string Resume = "resume";
        public const string PurchaseRequest = "purchase.request";
        public const string PurchaseResult = "purchase.result";
        public const string SigninRequest = "signin.request";
        public const string Error = "error";
    }

    public static class PurchaseResults
    {
        public const string Success = "success";
        public const string Cancelled = "cancelled";
        public const string Failed = "failed";
        public const string NotAvailable = "not-available";
        public const string SigninNeeded = "signin-needed";
    }

    public class GameEnvelope
    {
        [JsonProperty("v")] public int Version;
        [JsonProperty("type")] public string Type;
        [JsonProperty("id", NullValueHandling = NullValueHandling.Ignore)] public string Id;
        [JsonProperty("payload", NullValueHandling = NullValueHandling.Ignore)] public JToken Payload;

        public T GetPayload<T>() where T : class
        {
            if (Payload is not JObject)
                return null;

            try
            {
                return Payload.ToObject<T>();
            }
            catch (Exception e) when (e is JsonException or OverflowException or InvalidCastException)
            {
                return null;
            }
        }
    }

    public class ReadyPayload
    {
        [JsonProperty("protocol")] public int Protocol;
    }

    public class SafeAreaPayload
    {
        [JsonProperty("top")] public float Top;
        [JsonProperty("right")] public float Right;
        [JsonProperty("bottom")] public float Bottom;
        [JsonProperty("left")] public float Left;
    }

    public class LaunchPayload
    {
        [JsonProperty("token")] public string Token;
        [JsonProperty("env")] public string Env;
        [JsonProperty("apiUrl")] public string ApiUrl;
        [JsonProperty("contentUrl")] public string ContentUrl;
        [JsonProperty("uiLang")] public string UiLang;
        [JsonProperty("learnLang")] public string LearnLang;
        [JsonProperty("platform")] public string Platform;
        [JsonProperty("safeArea")] public SafeAreaPayload SafeArea;
        [JsonProperty("muted")] public bool Muted;
        [JsonProperty("isGuest")] public bool IsGuest;
    }

    public class AuthTokenPayload
    {
        [JsonProperty("token")] public string Token;
    }

    public class ExitPayload
    {
        [JsonProperty("reason", NullValueHandling = NullValueHandling.Ignore)] public string Reason;
    }

    public class PurchaseRequestPayload
    {
        [JsonProperty("productId")] public string ProductId;
    }

    public class PurchaseResultPayload
    {
        [JsonProperty("result")] public string Result;
    }

    public class ErrorPayload
    {
        [JsonProperty("code")] public string Code;
        [JsonProperty("message")] public string Message;
        [JsonProperty("replyTo", NullValueHandling = NullValueHandling.Ignore)] public string ReplyTo;
    }
}
