using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Chang;
using Chang.Profile;
using Chang.Services.Backend;
using Chang.Services.DataProvider;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;

public class PlayerDataSyncTests
{
    private string _savedPendingKeys;
    private bool _hadPendingKeys;

    [SetUp]
    public void SetUp()
    {
        _hadPendingKeys = PlayerPrefs.HasKey(DataProviderConstants.PendingSyncKeysKey);
        _savedPendingKeys = _hadPendingKeys ? PlayerPrefs.GetString(DataProviderConstants.PendingSyncKeysKey) : null;
    }

    [TearDown]
    public void TearDown()
    {
        if (_hadPendingKeys)
        {
            PlayerPrefs.SetString(DataProviderConstants.PendingSyncKeysKey, _savedPendingKeys);
        }
        else
        {
            PlayerPrefs.DeleteKey(DataProviderConstants.PendingSyncKeysKey);
        }

        PlayerPrefs.Save();
    }

    private sealed class FakeBackendClient : BackendClient
    {
        public readonly List<(string Method, string Path, string BodyJson)> Calls = new();
        public Func<string, string, string, (bool IsSuccess, long StatusCode, string ResponseJson, BackendError Error)> Handler;

        public override UniTask<BackendResult<T>> SendAsync<T>(string method, string path, object body, bool authorized = true, CancellationToken ct = default)
        {
            string bodyJson = body != null ? JsonConvert.SerializeObject(body) : null;
            Calls.Add((method, path, bodyJson));
            var (ok, status, responseJson, error) = Handler(method, path, bodyJson);
            var result = new BackendResult<T>
            {
                IsSuccess = ok,
                StatusCode = status,
                Error = error,
            };
            if (ok && !string.IsNullOrEmpty(responseJson))
            {
                result.Data = JsonConvert.DeserializeObject<T>(responseJson);
            }

            return UniTask.FromResult(result);
        }
    }

    private static VocabularyQuestLog MakeWord(string key, int mark, int seq, DateTime time, params (DateTime Time, bool Correct)[] answers)
    {
        var queue = new Queue<LogUnit>(answers.Select(a => new LogUnit(a.Time, a.Correct, false)));
        var log = new VocabularyQuestLog(key, mark, seq, queue);
        log.SetTime(time);
        return log;
    }

    private static SentenceQuestLog MakeSentence(string key, int mark, int seq, DateTime time, params (DateTime Time, bool Correct)[] answers)
    {
        var queue = new Queue<LogUnit>(answers.Select(a => new LogUnit(a.Time, a.Correct, false)));
        var log = new SentenceQuestLog(key, mark, seq, queue);
        log.SetTime(time);
        return log;
    }

    [Test]
    public void PendingSyncKeys_MarkGetClearAcrossLanguages()
    {
        var pending = new PendingSyncKeys();
        Assert.IsTrue(pending.IsEmpty);
        Assert.IsFalse(pending.HasPending(Languages.Thai));

        pending.MarkVocabulary(Languages.Thai, "wordA");
        pending.MarkVocabulary(Languages.Thai, "wordB");
        pending.MarkSentence(Languages.Thai, "sentA");
        pending.MarkVocabulary(Languages.Spanish, "hola");
        pending.MarkVocabulary(Languages.Thai, "");
        pending.MarkSentence(Languages.Thai, null);

        Assert.IsFalse(pending.IsEmpty);
        Assert.IsTrue(pending.HasPending(Languages.Thai));
        Assert.IsTrue(pending.HasPending(Languages.Spanish));
        CollectionAssert.AreEquivalent(new[] { "wordA", "wordB" }, pending.GetVocabulary(Languages.Thai));
        CollectionAssert.AreEquivalent(new[] { "sentA" }, pending.GetSentences(Languages.Thai));

        pending.ClearKeys(Languages.Thai, new[] { "wordA" }, new[] { "sentA" });
        CollectionAssert.AreEquivalent(new[] { "wordB" }, pending.GetVocabulary(Languages.Thai));
        CollectionAssert.IsEmpty(pending.GetSentences(Languages.Thai));
        Assert.IsTrue(pending.HasPending(Languages.Thai));

        pending.ClearKeys(Languages.Thai, new[] { "wordB" }, null);
        Assert.IsFalse(pending.HasPending(Languages.Thai));
        Assert.IsTrue(pending.HasPending(Languages.Spanish));
        Assert.IsFalse(pending.IsEmpty);

        pending.Clear();
        Assert.IsTrue(pending.IsEmpty);
    }

    [Test]
    public void PrefsDataProvider_PendingSyncKeys_RoundTripsAndDeletesWhenEmpty()
    {
        var prefs = new PrefsDataProvider();
        var pending = new PendingSyncKeys();
        pending.MarkVocabulary(Languages.Thai, "cat");
        pending.MarkSentence(Languages.Thai, "hello_world");

        prefs.SavePendingSyncKeys(pending);
        Assert.IsTrue(PlayerPrefs.HasKey(DataProviderConstants.PendingSyncKeysKey));

        PendingSyncKeys loaded = prefs.LoadPendingSyncKeys();
        CollectionAssert.AreEquivalent(new[] { "cat" }, loaded.GetVocabulary(Languages.Thai));
        CollectionAssert.AreEquivalent(new[] { "hello_world" }, loaded.GetSentences(Languages.Thai));

        loaded.Clear();
        prefs.SavePendingSyncKeys(loaded);
        Assert.IsFalse(PlayerPrefs.HasKey(DataProviderConstants.PendingSyncKeysKey));
        Assert.IsTrue(prefs.LoadPendingSyncKeys().IsEmpty);
    }

    [Test]
    public void WriterMergeQuestLog_LaterLowerMarkWinsAndAnswersDedupAndCap()
    {
        var baseTime = new DateTime(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc);
        var backendAnswers = Enumerable.Range(0, 8)
            .Select(i => (baseTime.AddSeconds(i), i % 2 == 0))
            .ToArray();
        var incomingAnswers = Enumerable.Range(6, 6)
            .Select(i => (baseTime.AddSeconds(i), i % 2 == 0))
            .ToArray();

        var backend = MakeWord("w1", 7, 4, baseTime.AddSeconds(7), backendAnswers);
        var incoming = MakeWord("w1", 4, 0, baseTime.AddSeconds(11), incomingAnswers);

        PlayerDataMerge.WriterMergeQuestLog(backend, incoming);

        Assert.AreEqual(4, backend.Mark);
        Assert.AreEqual(0, backend.SuccessSequence);
        Assert.AreEqual(baseTime.AddSeconds(11), backend.UtcTime);
        Assert.AreEqual(ProjectConstants.LOG_LIMIT, backend.Log.Count);
        Assert.AreEqual(baseTime.AddSeconds(2), backend.Log.First().UtcTime);
        Assert.AreEqual(baseTime.AddSeconds(11), backend.Log.Last().UtcTime);
    }

    [Test]
    public void WriterMergeQuestLog_OlderOrEqualTimeKeepsTargetAndUnionsAnswers()
    {
        var t1 = new DateTime(2026, 12, 1, 10, 0, 1, DateTimeKind.Utc);
        var t2 = new DateTime(2026, 12, 1, 10, 0, 2, DateTimeKind.Utc);
        var t3 = new DateTime(2026, 12, 1, 10, 0, 3, DateTimeKind.Utc);

        var target = MakeWord("w1", 5, 2, t3, (t3, true));
        var older = MakeWord("w1", 9, 9, t2, (t1, false), (t2, true));

        PlayerDataMerge.WriterMergeQuestLog(target, older);

        Assert.AreEqual(5, target.Mark);
        Assert.AreEqual(2, target.SuccessSequence);
        Assert.AreEqual(t3, target.UtcTime);
        CollectionAssert.AreEqual(new[] { t1, t2, t3 }, target.Log.Select(u => u.UtcTime).ToArray());

        var equal = MakeWord("w1", 1, 0, t3.AddTicks(500), (t3, true));
        PlayerDataMerge.WriterMergeQuestLog(target, equal);

        Assert.AreEqual(5, target.Mark);
        Assert.AreEqual(2, target.SuccessSequence);
        Assert.AreEqual(3, target.Log.Count);
    }

    [Test]
    public void WriterMergeQuestLog_NormalizesTimestampsToUtcMilliseconds()
    {
        DateTime localSubMs = new DateTime(2026, 12, 1, 17, 0, 5, 123, DateTimeKind.Local).AddTicks(4567);
        DateTime expectedIncomingUtc = PlayerDataMerge.UtcMillis(localSubMs.ToUniversalTime());
        DateTime utcSubMs = expectedIncomingUtc.AddSeconds(-1).AddMilliseconds(50).AddTicks(1234);

        var target = MakeWord("w1", 2, 1, utcSubMs, (utcSubMs, true));
        var incoming = MakeWord("w1", 1, 0, localSubMs, (localSubMs, false));

        PlayerDataMerge.WriterMergeQuestLog(target, incoming);

        Assert.AreEqual(expectedIncomingUtc, target.UtcTime);
        Assert.AreEqual(DateTimeKind.Utc, target.UtcTime.Kind);
        Assert.IsTrue(target.Log.All(u => u.UtcTime.Kind == DateTimeKind.Utc && u.UtcTime.Ticks % TimeSpan.TicksPerMillisecond == 0));
    }

    [Test]
    public void WriterMergeProgress_DoesNotPushEvictedOlderLocalAnswer()
    {
        var baseTime = new DateTime(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc);
        var newerBackendAnswers = Enumerable.Range(10, ProjectConstants.LOG_LIMIT)
            .Select(i => (baseTime.AddSeconds(i), true))
            .ToArray();
        var olderLocalAnswer = (baseTime.AddSeconds(1), false);

        var backend = new ProgressData<VocabularyQuestLog>(baseTime.AddSeconds(20), new Dictionary<string, VocabularyQuestLog>
        {
            ["fullKey"] = MakeWord("fullKey", 5, 3, baseTime.AddSeconds(19), newerBackendAnswers),
        });
        var local = new ProgressData<VocabularyQuestLog>(baseTime.AddSeconds(2), new Dictionary<string, VocabularyQuestLog>
        {
            ["fullKey"] = MakeWord("fullKey", 1, 0, baseTime.AddSeconds(1), olderLocalAnswer),
        });

        var merged = PlayerDataMerge.WriterMergeProgress(
            backend,
            local,
            Array.Empty<string>(),
            PlayerDataMerge.CloneVocabularyLog,
            out List<VocabularyQuestLog> toPush);

        Assert.IsEmpty(toPush);
        Assert.AreEqual(ProjectConstants.LOG_LIMIT, merged.Log["fullKey"].Log.Count);
        Assert.AreEqual(baseTime.AddSeconds(10), merged.Log["fullKey"].Log.First().UtcTime);
    }

    [Test]
    public void WriterMergeProgress_SelectsOnlyKeysToPush()
    {
        var t1 = new DateTime(2026, 12, 1, 10, 0, 1, DateTimeKind.Utc);
        var t2 = new DateTime(2026, 12, 1, 10, 0, 2, DateTimeKind.Utc);

        var backend = new ProgressData<VocabularyQuestLog>(t1, new Dictionary<string, VocabularyQuestLog>
        {
            ["backendOnly"] = MakeWord("backendOnly", 3, 1, t1, (t1, true)),
            ["syncedSame"] = MakeWord("syncedSame", 2, 1, t1, (t1, true)),
            ["localNewer"] = MakeWord("localNewer", 5, 2, t1, (t1, true)),
            ["pendingSame"] = MakeWord("pendingSame", 1, 0, t1, (t1, false)),
        });
        var local = new ProgressData<VocabularyQuestLog>(t2, new Dictionary<string, VocabularyQuestLog>
        {
            ["syncedSame"] = MakeWord("syncedSame", 2, 1, t1, (t1, true)),
            ["localOnly"] = MakeWord("localOnly", 1, 1, t2, (t2, true)),
            ["localNewer"] = MakeWord("localNewer", 2, 0, t2, (t2, false)),
            ["pendingSame"] = MakeWord("pendingSame", 1, 0, t1, (t1, false)),
        });

        var merged = PlayerDataMerge.WriterMergeProgress(
            backend,
            local,
            new[] { "pendingSame" },
            PlayerDataMerge.CloneVocabularyLog,
            out List<VocabularyQuestLog> toPush);

        CollectionAssert.AreEquivalent(
            new[] { "backendOnly", "syncedSame", "localOnly", "localNewer", "pendingSame" },
            merged.Log.Keys);
        CollectionAssert.AreEquivalent(
            new[] { "localOnly", "localNewer", "pendingSame" },
            toPush.Select(l => l.FileName));
        Assert.AreEqual(2, merged.Log["localNewer"].Mark);
        Assert.AreEqual(2, merged.Log["localNewer"].Log.Count);
    }

    [Test]
    public void BackendDataProvider_ProfileGetAndPut()
    {
        var fake = new FakeBackendClient();
        var provider = new BackendDataProvider(fake, null, () => true, () => "p1");
        fake.Handler = (method, path, body) =>
        {
            if (method == "GET" && path == "/v1/me/profile")
                return (true, 200, "{}", null);
            if (method == "PUT" && path == "/v1/me/profile")
                return (true, 204, null, null);
            return (false, 404, null, new BackendError { Code = "not_found" });
        };

        var emptyResult = provider.TryLoadProfileDataAsync(CancellationToken.None).GetAwaiter().GetResult();
        Assert.IsTrue(emptyResult.IsSuccess);
        Assert.IsNull(emptyResult.Data);

        var profile = new ProfileData { Name = "Roman", Gender = GenderType.Male, LearnLanguage = Languages.Thai };
        Assert.IsTrue(provider.TrySaveProfileDataAsync(profile, CancellationToken.None).GetAwaiter().GetResult());
        Assert.AreEqual("PUT", fake.Calls.Last().Method);

        fake.Handler = (method, path, body) => (true, 200, JsonConvert.SerializeObject(profile), null);
        var loaded = provider.TryLoadProfileDataAsync(CancellationToken.None).GetAwaiter().GetResult();
        Assert.IsTrue(loaded.IsSuccess);
        Assert.AreEqual("Roman", loaded.Data.Name);
        Assert.AreEqual(GenderType.Male, loaded.Data.Gender);
    }

    [Test]
    public void BackendDataProvider_ProgressLoadSaveAndChunking()
    {
        var t1 = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
        var fake = new FakeBackendClient();
        var provider = new BackendDataProvider(fake, null, () => true, () => "p1");

        fake.Handler = (method, path, body) =>
        {
            if (method == "GET" && path == "/v1/me/progress/Thai")
            {
                return (true, 200, "{\"words\":[{\"key\":\"cat\",\"mark\":3,\"successSequence\":2,\"utcTime\":\"2026-12-01T12:00:00.000Z\",\"answers\":[{\"utcTime\":\"2026-12-01T12:00:00.000Z\",\"isCorrect\":true}]}],\"sentences\":[]}", null);
            }

            return (true, 200, body, null);
        };

        var loaded = provider.LoadProgressAsync(Languages.Thai, CancellationToken.None).GetAwaiter().GetResult();
        Assert.IsTrue(loaded.IsSuccess);
        Assert.AreEqual(1, loaded.Vocabulary.Log.Count);
        Assert.AreEqual(3, loaded.Vocabulary.Log["cat"].Mark);
        Assert.AreEqual(t1, loaded.Vocabulary.Log["cat"].UtcTime);
        Assert.AreEqual(DateTime.MinValue, loaded.Sentences.UtcTime);
        Assert.IsEmpty(loaded.Sentences.Log);

        fake.Calls.Clear();
        var words = Enumerable.Range(0, 1500)
            .Select(i => MakeWord($"w{i}", 1, 1, t1, (t1, true)))
            .ToList();
        var sentences = Enumerable.Range(0, 600)
            .Select(i => MakeSentence($"s{i}", 2, 1, t1, (t1, true)))
            .ToList();

        var saved = provider.SaveChangedLogsAsync(Languages.Thai, words, sentences, CancellationToken.None).GetAwaiter().GetResult();
        Assert.IsTrue(saved.IsSuccess);
        Assert.AreEqual(2, fake.Calls.Count);
        var firstChunk = JObject.Parse(fake.Calls[0].BodyJson);
        var secondChunk = JObject.Parse(fake.Calls[1].BodyJson);
        Assert.AreEqual(1500, ((JArray)firstChunk["words"]).Count);
        Assert.AreEqual(500, ((JArray)firstChunk["sentences"]).Count);
        Assert.AreEqual(0, ((JArray)secondChunk["words"]).Count);
        Assert.AreEqual(100, ((JArray)secondChunk["sentences"]).Count);
        Assert.AreEqual(1500, saved.Words.Count);
        Assert.AreEqual(600, saved.Sentences.Count);

        fake.Calls.Clear();
        var manyAnswers = Enumerable.Range(0, 15)
            .Select(i => (t1.AddSeconds(i), i % 2 == 0))
            .ToArray();
        var overCapWord = MakeWord("overCap", 3, 1, t1.AddSeconds(14), manyAnswers);
        provider.SaveChangedLogsAsync(Languages.Thai, new[] { overCapWord }, null, CancellationToken.None).GetAwaiter().GetResult();
        using var reader = new JsonTextReader(new System.IO.StringReader(fake.Calls[0].BodyJson)) { DateParseHandling = DateParseHandling.None };
        var cappedBody = JObject.Load(reader);
        Assert.AreEqual(ProjectConstants.LOG_LIMIT, ((JArray)cappedBody["words"][0]["answers"]).Count);
        Assert.AreEqual("2026-12-01T12:00:05.000Z", cappedBody["words"][0]["answers"][0]["utcTime"].Value<string>());
    }

    [Test]
    public void BackendDataProvider_OfflineErrorsAndThrowingHelpers()
    {
        var fake = new FakeBackendClient
        {
            Handler = (method, path, body) => (false, 0, null, new BackendError { Code = "network-error", Message = "Offline" }),
        };
        var provider = new BackendDataProvider(fake, null, () => true, () => "p1");

        var loadProfile = provider.TryLoadProfileDataAsync(CancellationToken.None).GetAwaiter().GetResult();
        Assert.IsFalse(loadProfile.IsSuccess);
        var loadProgress = provider.LoadProgressAsync(Languages.Thai, CancellationToken.None).GetAwaiter().GetResult();
        Assert.IsFalse(loadProgress.IsSuccess);
        var saveProgress = provider.SaveChangedLogsAsync(
            Languages.Thai,
            new[] { MakeWord("cat", 1, 1, DateTime.UtcNow) },
            null,
            CancellationToken.None).GetAwaiter().GetResult();
        Assert.IsFalse(saveProgress.IsSuccess);

        Assert.Throws<InvalidOperationException>(() => provider.LoadAllAsync(new[] { Languages.Thai }, CancellationToken.None).GetAwaiter().GetResult());
        Assert.Throws<InvalidOperationException>(() => provider.SaveAllAsync(new StoredPlayerData { Profile = new ProfileData() }, CancellationToken.None).GetAwaiter().GetResult());
        Assert.Throws<InvalidOperationException>(() => provider.EraseAllAsync(CancellationToken.None).GetAwaiter().GetResult());

        fake.Calls.Clear();
        fake.Handler = (method, path, body) => (true, 204, null, null);
        Assert.DoesNotThrow(() => provider.EraseAllAsync(CancellationToken.None).GetAwaiter().GetResult());
        Assert.AreEqual(("DELETE", "/v1/me", (string)null), fake.Calls[0]);
    }

    [Test]
    public void GuestMerge_SavesMergedProfileAndProgressThroughBackend()
    {
        var t1 = new DateTime(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc);
        var t2 = new DateTime(2026, 12, 1, 11, 0, 0, DateTimeKind.Utc);

        var account = new StoredPlayerData
        {
            Profile = new ProfileData { Name = "", Gender = GenderType.Male },
            Vocabulary =
            {
                [Languages.Thai] = new ProgressData<VocabularyQuestLog>(t1, new Dictionary<string, VocabularyQuestLog>
                {
                    ["shared"] = MakeWord("shared", 5, 3, t1, (t1, true)),
                }),
            },
        };
        var guest = new StoredPlayerData
        {
            Profile = new ProfileData { Name = "GuestName", Gender = GenderType.Female },
            Vocabulary =
            {
                [Languages.Thai] = new ProgressData<VocabularyQuestLog>(t2, new Dictionary<string, VocabularyQuestLog>
                {
                    ["shared"] = MakeWord("shared", 2, 0, t2, (t2, false)),
                    ["guestOnly"] = MakeWord("guestOnly", 1, 1, t2, (t2, true)),
                }),
            },
        };

        StoredPlayerData merged = PlayerDataMerge.Merge(account, guest);
        var fake = new FakeBackendClient
        {
            Handler = (method, path, body) => method == "PUT" ? (true, 204, null, null) : (true, 200, body, null),
        };
        var provider = new BackendDataProvider(fake, null, () => true, () => "acct");
        provider.SaveAllAsync(merged, CancellationToken.None).GetAwaiter().GetResult();

        Assert.AreEqual("PUT", fake.Calls[0].Method);
        Assert.AreEqual("/v1/me/profile", fake.Calls[0].Path);
        Assert.AreEqual("GuestName", JObject.Parse(fake.Calls[0].BodyJson)["Name"].ToString());
        Assert.AreEqual("Male", JObject.Parse(fake.Calls[0].BodyJson)["Gender"].ToString());

        Assert.AreEqual("POST", fake.Calls[1].Method);
        Assert.AreEqual("/v1/me/progress/Thai", fake.Calls[1].Path);
        var postedWords = ((JArray)JObject.Parse(fake.Calls[1].BodyJson)["words"]).ToDictionary(t => t["key"].ToString());
        CollectionAssert.AreEquivalent(new[] { "shared", "guestOnly" }, postedWords.Keys);
        Assert.AreEqual(5, postedWords["shared"]["mark"].Value<int>());
        Assert.AreEqual(1, postedWords["guestOnly"]["mark"].Value<int>());
    }
}
