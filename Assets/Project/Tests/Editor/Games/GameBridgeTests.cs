using System.Linq;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Chang.Games.Contracts.Tests
{
    public class GameBridgeTests
    {
        private List<string> _sent;
        private List<string> _logs;
        private GameBridge _bridge;

        [SetUp]
        public void SetUp()
        {
            _sent = new List<string>();
            _logs = new List<string>();
            _bridge = new GameBridge(_sent.Add, _logs.Add);
        }

        [Test]
        public void Ready_IsParsed()
        {
            ReadyPayload ready = null;
            _bridge.Ready += p => ready = p;

            _bridge.Receive("{\"v\":1,\"type\":\"ready\",\"payload\":{\"protocol\":1}}");

            Assert.IsNotNull(ready);
            Assert.AreEqual(1, ready.Protocol);
        }

        [Test]
        public void AuthRefresh_RaisesEventAndReplyCarriesRequestId()
        {
            string requestId = null;
            _bridge.AuthRefreshRequested += id => requestId = id;

            _bridge.Receive("{\"v\":1,\"type\":\"auth.refresh\",\"id\":\"g7\"}");
            _bridge.SendAuthToken(requestId, "secret-token");

            Assert.AreEqual("g7", requestId);
            var reply = JObject.Parse(_sent[0]);
            Assert.AreEqual(1, (int)reply["v"]);
            Assert.AreEqual("auth.token", (string)reply["type"]);
            Assert.AreEqual("g7", (string)reply["id"]);
            Assert.AreEqual("secret-token", (string)reply["payload"]["token"]);
        }

        [Test]
        public void Exit_WithAndWithoutReason()
        {
            var reasons = new List<string>();
            _bridge.ExitRequested += p => reasons.Add(p.Reason);

            _bridge.Receive("{\"v\":1,\"type\":\"exit\",\"payload\":{\"reason\":\"done\"}}");
            _bridge.Receive("{\"v\":1,\"type\":\"exit\"}");

            Assert.AreEqual(new List<string> { "done", null }, reasons);
        }

        [Test]
        public void PurchaseRequest_RaisesEventAndResultReplyCarriesRequestId()
        {
            string requestId = null;
            string productId = null;
            _bridge.PurchaseRequested += (id, product) =>
            {
                requestId = id;
                productId = product;
            };

            _bridge.Receive("{\"v\":1,\"type\":\"purchase.request\",\"id\":\"g9\",\"payload\":{\"productId\":\"mytharmy.full\"}}");
            _bridge.SendPurchaseResult(requestId, PurchaseResults.NotAvailable);

            Assert.AreEqual("mytharmy.full", productId);
            var reply = JObject.Parse(_sent[0]);
            Assert.AreEqual("purchase.result", (string)reply["type"]);
            Assert.AreEqual("g9", (string)reply["id"]);
            Assert.AreEqual("not-available", (string)reply["payload"]["result"]);
        }

        [Test]
        public void PurchaseRequest_WithoutProductId_RepliesWithError()
        {
            var raised = false;
            _bridge.PurchaseRequested += (_, _) => raised = true;

            _bridge.Receive("{\"v\":1,\"type\":\"purchase.request\",\"id\":\"g1\",\"payload\":{}}");

            Assert.IsFalse(raised);
            var reply = JObject.Parse(_sent[0]);
            Assert.AreEqual("error", (string)reply["type"]);
            Assert.AreEqual("g1", (string)reply["payload"]["replyTo"]);
        }

        [Test]
        public void SigninRequest_RaisesEvent()
        {
            var raised = false;
            _bridge.SigninRequested += () => raised = true;

            _bridge.Receive("{\"v\":1,\"type\":\"signin.request\"}");

            Assert.IsTrue(raised);
        }

        [Test]
        public void Error_IsParsed()
        {
            ErrorPayload error = null;
            _bridge.ErrorReceived += p => error = p;

            _bridge.Receive("{\"v\":1,\"type\":\"error\",\"payload\":{\"code\":\"bad\",\"message\":\"oops\",\"replyTo\":\"h1\"}}");

            Assert.AreEqual("bad", error.Code);
            Assert.AreEqual("oops", error.Message);
            Assert.AreEqual("h1", error.ReplyTo);
        }

        [Test]
        public void UnknownType_IsIgnoredWithoutReply()
        {
            Assert.DoesNotThrow(() => _bridge.Receive("{\"v\":1,\"type\":\"mystery\",\"id\":\"x\",\"payload\":{\"a\":1}}"));

            Assert.IsEmpty(_sent);
        }

        [TestCase("")]
        [TestCase(null)]
        [TestCase("not json")]
        [TestCase("[1,2]")]
        [TestCase("{\"v\":2,\"type\":\"ready\"}")]
        [TestCase("{\"type\":\"ready\"}")]
        [TestCase("{\"v\":1}")]
        public void MalformedOrWrongVersion_IsIgnored(string json)
        {
            var raised = false;
            _bridge.Ready += _ => raised = true;

            Assert.DoesNotThrow(() => _bridge.Receive(json));

            Assert.IsFalse(raised);
            Assert.IsEmpty(_sent);
        }

        [Test]
        public void HostRequest_ReplyMatchedById()
        {
            GameEnvelope reply = null;
            var id = _bridge.SendRequest("custom", null, e => reply = e);
            var readyRaised = false;
            _bridge.Ready += _ => readyRaised = true;

            _bridge.Receive($"{{\"v\":1,\"type\":\"ready\",\"id\":\"{id}\",\"payload\":{{\"protocol\":1}}}}");

            Assert.AreEqual(id, (string)JObject.Parse(_sent[0])["id"]);
            Assert.IsNotNull(reply);
            Assert.IsFalse(readyRaised);
        }

        [Test]
        public void HostRequest_ErrorMatchedByReplyTo()
        {
            GameEnvelope reply = null;
            var id = _bridge.SendRequest("custom", null, e => reply = e);
            var errorRaised = false;
            _bridge.ErrorReceived += _ => errorRaised = true;

            _bridge.Receive($"{{\"v\":1,\"type\":\"error\",\"payload\":{{\"code\":\"c\",\"message\":\"m\",\"replyTo\":\"{id}\"}}}}");

            Assert.IsNotNull(reply);
            Assert.IsFalse(errorRaised);
        }

        [Test]
        public void HostRequestIds_AreUnique()
        {
            var first = _bridge.SendRequest("custom", null, null);
            var second = _bridge.SendRequest("custom", null, null);

            Assert.AreNotEqual(first, second);
        }

        [Test]
        public void SendError_NamesTheRequest()
        {
            _bridge.SendError("unsupported", "cannot serve", "g3");

            var payload = JObject.Parse(_sent[0])["payload"];
            Assert.AreEqual("unsupported", (string)payload["code"]);
            Assert.AreEqual("cannot serve", (string)payload["message"]);
            Assert.AreEqual("g3", (string)payload["replyTo"]);
        }

        [Test]
        public void PauseAndResume_HaveNoPayload()
        {
            _bridge.SendPause();
            _bridge.SendResume();

            var pause = JObject.Parse(_sent[0]);
            var resume = JObject.Parse(_sent[1]);
            Assert.AreEqual("pause", (string)pause["type"]);
            Assert.AreEqual("resume", (string)resume["type"]);
            Assert.IsNull(pause["payload"]);
            Assert.IsNull(pause["id"]);
        }

        [Test]
        public void Launch_PayloadShape()
        {
            _bridge.SendLaunch(new LaunchPayload
            {
                Token = "t",
                Env = "dev",
                ApiUrl = "https://dev-api.kruchaang.win",
                ContentUrl = "https://content.kruchaang.win/dev/",
                UiLang = "en",
                LearnLang = "th",
                Platform = "webgl",
                SafeArea = new SafeAreaPayload { Top = 1, Right = 2, Bottom = 3, Left = 4 },
                Muted = true,
                IsGuest = false
            });

            var message = JObject.Parse(_sent[0]);
            Assert.AreEqual(1, (int)message["v"]);
            Assert.AreEqual("launch", (string)message["type"]);
            var payload = (JObject)message["payload"];
            CollectionAssert.AreEquivalent(
                new[] { "token", "env", "apiUrl", "contentUrl", "uiLang", "learnLang", "platform", "safeArea", "muted", "isGuest" },
                payload.Properties().Select(p => p.Name));
            CollectionAssert.AreEquivalent(
                new[] { "top", "right", "bottom", "left" },
                ((JObject)payload["safeArea"]).Properties().Select(p => p.Name));
            Assert.AreEqual(JTokenType.Boolean, payload["muted"].Type);
            Assert.AreEqual(JTokenType.Boolean, payload["isGuest"].Type);
            Assert.AreEqual(3, (int)payload["safeArea"]["bottom"]);
        }

        [Test]
        public void Launch_RoundTrips()
        {
            _bridge.SendLaunch(new LaunchPayload { Token = "t", Env = "dev", SafeArea = new SafeAreaPayload { Left = 5 }, IsGuest = true });

            var envelope = GameBridge.Parse(_sent[0]);
            var payload = envelope.GetPayload<LaunchPayload>();

            Assert.AreEqual("t", payload.Token);
            Assert.AreEqual(5, payload.SafeArea.Left);
            Assert.IsTrue(payload.IsGuest);
        }

        [Test]
        public void BadPayloadTypes_AreIgnoredWithoutThrowing()
        {
            ReadyPayload ready = null;
            ExitPayload exit = null;
            _bridge.Ready += p => ready = p;
            _bridge.ExitRequested += p => exit = p;

            Assert.DoesNotThrow(() => _bridge.Receive("{\"v\":1,\"type\":\"ready\",\"payload\":{\"protocol\":\"one\"}}"));
            Assert.DoesNotThrow(() => _bridge.Receive("{\"v\":1,\"type\":\"exit\",\"payload\":{\"reason\":{\"a\":1}}}"));
            Assert.DoesNotThrow(() => _bridge.Receive("{\"v\":1,\"type\":\"exit\",\"payload\":[1,2]}"));
            Assert.DoesNotThrow(() => _bridge.Receive("{\"v\":1,\"type\":\"ready\",\"payload\":{\"protocol\":99999999999999999999}}"));

            Assert.IsNotNull(ready);
            Assert.AreEqual(0, ready.Protocol);
            Assert.IsNotNull(exit);
            Assert.IsNull(exit.Reason);
        }

        [TestCase("{\"v\":99999999999999999999,\"type\":\"ready\"}")]
        [TestCase("{\"v\":1e400,\"type\":\"ready\"}")]
        [TestCase("{\"v\":1,\"type\":\"ready\"} trailing")]
        public void HugeOrMalformedVersion_IsIgnored(string json)
        {
            var isReady = false;
            _bridge.Ready += _ => isReady = true;

            Assert.DoesNotThrow(() => _bridge.Receive(json));

            Assert.IsFalse(isReady);
            Assert.IsNull(GameBridge.Parse(json));
        }

        [Test]
        public void DateLikeId_StaysAString()
        {
            string requestId = null;
            _bridge.AuthRefreshRequested += id => requestId = id;

            _bridge.Receive("{\"v\":1,\"type\":\"auth.refresh\",\"id\":\"2026-12-05T10:00:00Z\"}");

            Assert.AreEqual("2026-12-05T10:00:00Z", requestId);
        }

        [Test]
        public void AuthFailure_ReplyIsErrorWithReplyTo()
        {
            _bridge.SendError("auth-failed", "The token could not be refreshed", "g7");

            var reply = JObject.Parse(_sent[0]);
            Assert.AreEqual("error", (string)reply["type"]);
            Assert.AreEqual("auth-failed", (string)reply["payload"]["code"]);
            Assert.AreEqual("g7", (string)reply["payload"]["replyTo"]);
        }

        [Test]
        public void Back_HasNoPayload()
        {
            _bridge.SendBack();

            var reply = JObject.Parse(_sent[0]);
            Assert.AreEqual("back", (string)reply["type"]);
            Assert.IsNull(reply["payload"]);
        }

        [Test]
        public void Logs_NeverContainPayloads()
        {
            _bridge.Receive("{\"v\":1,\"type\":\"purchase.request\",\"id\":\"g\",\"payload\":{\"productId\":\"secret-product\"}}");
            _bridge.Receive("garbage secret-garbage");
            _bridge.SendAuthToken("g", "secret-token");
            _bridge.SendLaunch(new LaunchPayload { Token = "secret-token" });

            Assert.IsNotEmpty(_logs);
            foreach (var line in _logs)
                StringAssert.DoesNotContain("secret", line);
        }
    }
}
