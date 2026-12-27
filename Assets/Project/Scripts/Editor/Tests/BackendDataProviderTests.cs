using System;
using System.Collections.Generic;
using System.Threading;
using Chang.Profile;
using Chang.Services.Auth;
using Chang.Services.Backend;
using Chang.Services.DataProvider;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Chang.Editor.Tests
{
    public class BackendDataProviderTests
    {
        private sealed class FakeStorage : IRefreshTokenStorage
        {
            public readonly Dictionary<string, string> Data = new();
            public string Load(string key) => Data.TryGetValue(key, out var v) ? v : null;
            public void Save(string key, string value) => Data[key] = value;
            public void Delete(string key) => Data.Remove(key);
        }

        private sealed class StubTransport
        {
            public readonly List<BackendHttpRequest> Requests = new();
            public Func<BackendHttpRequest, BackendHttpResponse> Handler;

            public UniTask<BackendHttpResponse> SendAsync(BackendHttpRequest req, CancellationToken ct)
            {
                Requests.Add(req);
                return UniTask.FromResult(Handler(req));
            }
        }

        private static (BackendDataProvider provider, StubTransport transport) Create()
        {
            var store = new BackendSessionStore("dev", new FakeStorage());
            store.SetSession("access", 3600, "refresh", new BackendPlayer { PlayerId = "p1", Env = "dev" });
            var session = new BackendSessionManager(store);
            var transport = new StubTransport();
            var client = new BackendClient("https://dev-api.kruchaang.win", session, transport.SendAsync);
            var provider = new BackendDataProvider(client, session, null, () => { });
            return (provider, transport);
        }

        [Test]
        public void TruncateToMillis_DropsSubMillisecondTicks()
        {
            var dt = new DateTime(2026, 12, 28, 10, 20, 30, 123, DateTimeKind.Utc).AddTicks(4567);
            var truncated = UtcTimeUtil.TruncateToMillis(dt);
            Assert.AreEqual(DateTimeKind.Utc, truncated.Kind);
            Assert.AreEqual(0, truncated.Ticks % TimeSpan.TicksPerMillisecond);
            Assert.AreEqual("2026-12-28T10:20:30.123Z", UtcTimeUtil.FormatRfc3339Millis(dt));
        }

        [Test]
        public void LoadProfile_EmptyObject_ReturnsNull()
        {
            var (provider, transport) = Create();
            transport.Handler = _ => new BackendHttpResponse(200, "{}");

            var profile = provider.LoadProfileDataAsync(CancellationToken.None).GetAwaiter().GetResult();
            Assert.IsNull(profile);
        }

        [Test]
        public void LoadProgress_FetchesOnceForVocabularyAndSentences()
        {
            var (provider, transport) = Create();
            transport.Handler = _ => new BackendHttpResponse(200,
                "{\"words\":[{\"key\":\"Thai/Words/Greeting/Sawadee\",\"mark\":5,\"successSequence\":2,\"utcTime\":\"2026-12-28T10:00:00.123Z\",\"answers\":[{\"utcTime\":\"2026-12-28T10:00:00.123Z\",\"isCorrect\":true}]}]," +
                "\"sentences\":[{\"key\":\"Thai/Sentences/Market/Hello\",\"mark\":3,\"successSequence\":1,\"utcTime\":\"2026-12-28T10:01:00.456Z\",\"answers\":[]}]}");

            var vocab = provider.LoadVocabularyProgressDataAsync(Languages.Thai, CancellationToken.None).GetAwaiter().GetResult();
            var sentences = provider.LoadSentencesProgressDataAsync(Languages.Thai, CancellationToken.None).GetAwaiter().GetResult();

            Assert.AreEqual(1, transport.Requests.Count);
            Assert.AreEqual("/v1/me/progress/thai", new Uri(transport.Requests[0].Url).AbsolutePath);
            Assert.IsNotNull(vocab);
            Assert.AreEqual(5, vocab.Log["Thai/Words/Greeting/Sawadee"].Mark);
            Assert.AreEqual(1, vocab.Log["Thai/Words/Greeting/Sawadee"].Log.Count);
            Assert.IsNotNull(sentences);
            Assert.AreEqual(3, sentences.Log["Thai/Sentences/Market/Hello"].Mark);
        }

        [Test]
        public void SaveChangedProgress_PostsOnlyModifiedKeys()
        {
            var (provider, transport) = Create();
            transport.Handler = req => new BackendHttpResponse(200, req.JsonBody);

            var log = new VocabularyQuestLog("Thai/Words/A");
            log.SetTime(new DateTime(2026, 12, 28, 12, 0, 0, 555, DateTimeKind.Utc).AddTicks(999));
            log.AddLog(new LogUnit(log.UtcTime, true, true));

            provider.SaveChangedProgressAsync(Languages.Thai, new[] { log }, null, CancellationToken.None).GetAwaiter().GetResult();

            Assert.AreEqual(1, transport.Requests.Count);
            Assert.AreEqual("POST", transport.Requests[0].Method);
            using var reader = new Newtonsoft.Json.JsonTextReader(new System.IO.StringReader(transport.Requests[0].JsonBody))
            {
                DateParseHandling = Newtonsoft.Json.DateParseHandling.None,
            };
            var body = JObject.Load(reader);
            var words = (JArray)body["words"];
            Assert.AreEqual(1, words.Count);
            Assert.AreEqual("Thai/Words/A", words[0].Value<string>("key"));
            Assert.AreEqual("2026-12-28T12:00:00.555Z", words[0].Value<string>("utcTime"));
            Assert.AreEqual(0, ((JArray)body["sentences"]).Count);
        }

        [Test]
        public void UpsertVocabulary_PreservesUntouchedKeysAndUpdatesMaxTime()
        {
            var initialTime = new DateTime(2026, 12, 28, 10, 0, 0, DateTimeKind.Utc);
            var existing = new ProgressData<VocabularyQuestLog>(initialTime, new Dictionary<string, VocabularyQuestLog>());
            var untouched = new VocabularyQuestLog("Thai/Words/Untouched");
            untouched.SetTime(initialTime);
            untouched.Mark = 7;
            existing.Log[untouched.FileName] = untouched;

            var merged = new List<BackendQuestLogWire>
            {
                new()
                {
                    Key = "Thai/Words/Updated",
                    Mark = 4,
                    SuccessSequence = 2,
                    UtcTime = "2026-12-28T12:00:00.500Z",
                    Answers = new List<BackendAnswerWire>
                    {
                        new() { UtcTime = "2026-12-28T12:00:00.500Z", IsCorrect = true },
                    },
                },
            };

            BackendDataProvider.UpsertVocabulary(existing, merged);

            Assert.AreEqual(2, existing.Log.Count);
            Assert.AreEqual(7, existing.Log["Thai/Words/Untouched"].Mark);
            Assert.AreEqual(4, existing.Log["Thai/Words/Updated"].Mark);
            Assert.AreEqual(new DateTime(2026, 12, 28, 12, 0, 0, 500, DateTimeKind.Utc), existing.UtcTime);
        }
    }
}
