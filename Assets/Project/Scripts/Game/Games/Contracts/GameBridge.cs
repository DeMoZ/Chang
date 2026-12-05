using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Chang.Games.Contracts
{
    public class GameBridge
    {
        private readonly Action<string> _send;
        private readonly Action<string> _log;
        private readonly Dictionary<string, Action<GameEnvelope>> _pending = new();
        private int _nextRequestId;

        public event Action<ReadyPayload> Ready;
        public event Action<string> AuthRefreshRequested;
        public event Action<ExitPayload> ExitRequested;
        public event Action<string, string> PurchaseRequested;
        public event Action SigninRequested;
        public event Action<ErrorPayload> ErrorReceived;

        public GameBridge(Action<string> send, Action<string> log = null)
        {
            _send = send;
            _log = log;
        }

        public void Receive(string json)
        {
            var envelope = Parse(json);
            if (envelope == null)
            {
                _log?.Invoke("games: ignored malformed message");
                return;
            }

            _log?.Invoke($"games: received {envelope.Type}");

            if (envelope.Id != null && _pending.TryGetValue(envelope.Id, out var onReply))
            {
                _pending.Remove(envelope.Id);
                onReply?.Invoke(envelope);
                return;
            }

            if (envelope.Type == GameMessageTypes.Error)
            {
                var error = envelope.GetPayload<ErrorPayload>();
                if (error != null)
                {
                    if (error.ReplyTo != null && _pending.TryGetValue(error.ReplyTo, out var onError))
                    {
                        _pending.Remove(error.ReplyTo);
                        onError?.Invoke(envelope);
                        return;
                    }

                    ErrorReceived?.Invoke(error);
                }

                return;
            }

            switch (envelope.Type)
            {
                case GameMessageTypes.Ready:
                    Ready?.Invoke(envelope.GetPayload<ReadyPayload>() ?? new ReadyPayload());
                    break;
                case GameMessageTypes.AuthRefresh:
                    AuthRefreshRequested?.Invoke(envelope.Id);
                    break;
                case GameMessageTypes.Exit:
                    ExitRequested?.Invoke(envelope.GetPayload<ExitPayload>() ?? new ExitPayload());
                    break;
                case GameMessageTypes.PurchaseRequest:
                    var request = envelope.GetPayload<PurchaseRequestPayload>();
                    if (request?.ProductId == null)
                    {
                        if (envelope.Id != null)
                            SendError("bad-request", "productId is required", envelope.Id);
                        break;
                    }

                    PurchaseRequested?.Invoke(envelope.Id, request.ProductId);
                    break;
                case GameMessageTypes.SigninRequest:
                    SigninRequested?.Invoke();
                    break;
            }
        }

        public static GameEnvelope Parse(string json)
        {
            if (string.IsNullOrEmpty(json))
                return null;

            try
            {
                using var textReader = new StringReader(json);
                using var reader = new JsonTextReader(textReader) { DateParseHandling = DateParseHandling.None };
                if (JToken.ReadFrom(reader) is not JObject root)
                    return null;

                if (reader.Read())
                    return null;

                if (root["v"]?.Type != JTokenType.Integer || root["v"].Value<int>() != HostProtocol.Version)
                    return null;

                if (root["type"]?.Type != JTokenType.String)
                    return null;

                return new GameEnvelope
                {
                    Version = HostProtocol.Version,
                    Type = root["type"].Value<string>(),
                    Id = root["id"]?.Type == JTokenType.String ? root["id"].Value<string>() : null,
                    Payload = root["payload"]
                };
            }
            catch (Exception e) when (e is JsonException or OverflowException or InvalidCastException)
            {
                return null;
            }
        }

        public void SendLaunch(LaunchPayload payload) => Send(GameMessageTypes.Launch, payload);

        public void SendPause() => Send(GameMessageTypes.Pause);

        public void SendResume() => Send(GameMessageTypes.Resume);

        public void SendBack() => Send(GameMessageTypes.Back);

        public void SendAuthToken(string requestId, string token) =>
            Send(GameMessageTypes.AuthToken, new AuthTokenPayload { Token = token }, requestId);

        public void SendPurchaseResult(string requestId, string result) =>
            Send(GameMessageTypes.PurchaseResult, new PurchaseResultPayload { Result = result }, requestId);

        public void SendError(string code, string message, string replyTo = null) =>
            Send(GameMessageTypes.Error, new ErrorPayload { Code = code, Message = message, ReplyTo = replyTo });

        public string SendRequest(string type, object payload, Action<GameEnvelope> onReply)
        {
            var id = $"h{++_nextRequestId}";
            _pending[id] = onReply;
            Send(type, payload, id);
            return id;
        }

        public static string Serialize(string type, object payload = null, string id = null)
        {
            var envelope = new GameEnvelope
            {
                Version = HostProtocol.Version,
                Type = type,
                Id = id,
                Payload = payload == null ? null : JToken.FromObject(payload)
            };

            return JsonConvert.SerializeObject(envelope);
        }

        private void Send(string type, object payload = null, string id = null)
        {
            _log?.Invoke($"games: sent {type}");
            _send(Serialize(type, payload, id));
        }
    }
}
