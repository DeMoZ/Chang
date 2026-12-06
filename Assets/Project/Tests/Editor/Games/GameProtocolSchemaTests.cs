using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Chang.Games.Contracts.Tests
{
    public class GameProtocolSchemaTests
    {
        private const string SchemaPath = "Assets/Project/Tests/Editor/Games/protocol.schema.json";

        private JsonSchemaValidator _validator;
        private List<string> _sent;
        private GameBridge _bridge;

        [SetUp]
        public void SetUp()
        {
            _validator = JsonSchemaValidator.FromFile(SchemaPath);
            _sent = new List<string>();
            _bridge = new GameBridge(_sent.Add);
        }

        private void AssertValid(string json)
        {
            Assert.That(_validator.Validate(JToken.Parse(json)), Is.Empty, json);
        }

        [Test]
        public void Launch_MatchesSchema()
        {
            _bridge.SendLaunch(new LaunchPayload
            {
                Token = "jwt",
                Env = "dev",
                ApiUrl = "https://api.example.test",
                ContentUrl = "https://content.example.test",
                UiLang = "en",
                LearnLang = "th",
                Platform = "webgl",
                SafeArea = new SafeAreaPayload { Top = 0f, Right = 0f, Bottom = 34.5f, Left = 0f },
                Muted = false,
                IsGuest = true,
            });

            Assert.AreEqual(1, _sent.Count);
            AssertValid(_sent[0]);
        }

        [Test]
        public void ChangMessages_MatchSchema()
        {
            _bridge.SendPause();
            _bridge.SendResume();
            _bridge.SendBack();
            _bridge.SendAuthToken("g1", "jwt");
            _bridge.SendPurchaseResult("g2", PurchaseResults.Success);
            _bridge.SendError("bad-request", "productId is required", "g3");
            _bridge.SendError("unsupported", "no replyTo");

            Assert.AreEqual(7, _sent.Count);
            _sent.ForEach(AssertValid);
        }

        [Test]
        public void Schema_RejectsBrokenMessages()
        {
            Assert.That(_validator.Validate(JToken.Parse("{\"v\":2,\"type\":\"pause\"}")), Is.Not.Empty);
            Assert.That(_validator.Validate(JToken.Parse("{\"v\":1,\"type\":\"launch\",\"payload\":{}}")), Is.Not.Empty);
            Assert.That(_validator.Validate(JToken.Parse("{\"v\":1,\"type\":\"auth.token\",\"payload\":{\"token\":\"t\"}}")), Is.Not.Empty);
            Assert.That(_validator.Validate(JToken.Parse("{\"v\":1,\"type\":\"purchase.result\",\"id\":\"a\",\"payload\":{\"result\":\"nope\"}}")), Is.Not.Empty);
        }

        [Test]
        public void Schema_AllowsUnknownFieldsAndTypes()
        {
            AssertValid("{\"v\":1,\"type\":\"future.thing\",\"extra\":1,\"payload\":{\"a\":1}}");
            AssertValid("{\"v\":1,\"type\":\"ready\",\"payload\":{\"protocol\":1,\"extra\":true}}");
        }
    }
}
