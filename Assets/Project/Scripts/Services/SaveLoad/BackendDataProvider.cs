using System;
using System.Collections.Generic;
using System.Threading;
using Chang.Profile;
using Chang.Services.Auth;
using Chang.Services.Backend;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Debug = DMZ.DebugSystem.DMZLogger;

namespace Chang.Services.DataProvider
{
    public sealed class BackendAnswerWire
    {
        [JsonProperty("utcTime")] public string UtcTime { get; set; }
        [JsonProperty("isCorrect")] public bool IsCorrect { get; set; }
    }

    public sealed class BackendQuestLogWire
    {
        [JsonProperty("key")] public string Key { get; set; }
        [JsonProperty("mark")] public int Mark { get; set; }
        [JsonProperty("successSequence")] public int SuccessSequence { get; set; }
        [JsonProperty("utcTime")] public string UtcTime { get; set; }
        [JsonProperty("answers")] public List<BackendAnswerWire> Answers { get; set; } = new();
    }

    public sealed class BackendProgressPayload
    {
        [JsonProperty("words")] public List<BackendQuestLogWire> Words { get; set; } = new();
        [JsonProperty("sentences")] public List<BackendQuestLogWire> Sentences { get; set; } = new();
    }

    public class BackendDataProvider : IDataProvider
    {
        private readonly BackendClient _client;
        private readonly BackendSessionManager _session;
        private readonly ErrorHandler _errorHandler;
        private readonly Action _onNotAuthenticated;
        private readonly Dictionary<Languages, BackendProgressPayload> _progressCache = new();

        public string PlayerId => _session?.PlayerId;

        public BackendDataProvider(BackendClient client, BackendSessionManager session, ErrorHandler errorHandler, Action onNotAuthenticated)
        {
            _client = client ?? throw new ArgumentNullException(nameof(client));
            _session = session ?? throw new ArgumentNullException(nameof(session));
            _errorHandler = errorHandler;
            _onNotAuthenticated = onNotAuthenticated;
        }

        public void Dispose()
        {
            _progressCache.Clear();
        }

        public void InvalidateCache()
        {
            _progressCache.Clear();
        }

        public bool CheckSession()
        {
            bool isAuthenticated = _session != null && (_session.IsSignedIn || _session.HasStoredRefreshToken);
            if (!isAuthenticated)
            {
                Debug.LogError("User is not authenticated.");
                _onNotAuthenticated?.Invoke();
            }

            return isAuthenticated;
        }

        public async UniTask<ProfileData> LoadProfileDataAsync(CancellationToken ct)
        {
            if (!CheckSession())
            {
                return null;
            }

            BackendResult<JObject> result = await _client.GetAsync<JObject>("/v1/me/profile", ct);
            if (!result.IsSuccess)
            {
                if (result.StatusCode == 404)
                {
                    return null;
                }

                HandleFailure(result.Error, "Failed to load profile");
                return null;
            }

            if (result.Data == null || !result.Data.HasValues)
            {
                return null;
            }

            try
            {
                ProfileData profile = result.Data.ToObject<ProfileData>();
                if (profile != null)
                {
                    profile.SetTime(UtcTimeUtil.TruncateToMillis(profile.UtcTime));
                }

                return profile;
            }
            catch (JsonException e)
            {
                Debug.LogError($"Failed to parse profile data: {e.Message}");
                return null;
            }
        }

        public async UniTask SaveProfileDataAsync(ProfileData data, CancellationToken ct)
        {
            await SaveProfileWithResultAsync(data, ct);
        }

        public async UniTask<bool> SaveProfileWithResultAsync(ProfileData data, CancellationToken ct)
        {
            if (!CheckSession() || data == null)
            {
                return false;
            }

            data.SetTime(UtcTimeUtil.TruncateToMillis(data.UtcTime));
            BackendResult<JObject> result = await _client.PutAsync<JObject>("/v1/me/profile", data, ct);
            if (!result.IsSuccess)
            {
                HandleFailure(result.Error, "Failed to save profile");
                return false;
            }

            return true;
        }

        public async UniTask<ProgressData<VocabularyQuestLog>> LoadVocabularyProgressDataAsync(Languages language, CancellationToken ct)
        {
            BackendProgressPayload payload = await LoadProgressCachedAsync(language, ct);
            return payload != null ? MapVocabulary(payload.Words) : null;
        }

        public async UniTask<ProgressData<SentenceQuestLog>> LoadSentencesProgressDataAsync(Languages language, CancellationToken ct)
        {
            BackendProgressPayload payload = await LoadProgressCachedAsync(language, ct);
            return payload != null ? MapSentences(payload.Sentences) : null;
        }

        public async UniTask SaveProgressDataAsync(
            Languages language,
            ProgressData<VocabularyQuestLog> vocabulary,
            ProgressData<SentenceQuestLog> sentences,
            CancellationToken ct)
        {
            await SaveChangedProgressAsync(
                language,
                vocabulary?.Log?.Values,
                sentences?.Log?.Values,
                ct);
        }

        public async UniTask<BackendProgressPayload> SaveChangedProgressAsync(
            Languages language,
            IEnumerable<VocabularyQuestLog> changedVocabulary,
            IEnumerable<SentenceQuestLog> changedSentences,
            CancellationToken ct)
        {
            if (!CheckSession())
            {
                return null;
            }

            var payload = new BackendProgressPayload();
            if (changedVocabulary != null)
            {
                foreach (var log in changedVocabulary)
                {
                    if (log != null && !string.IsNullOrEmpty(log.FileName))
                    {
                        payload.Words.Add(ToWire(log));
                    }
                }
            }

            if (changedSentences != null)
            {
                foreach (var log in changedSentences)
                {
                    if (log != null && !string.IsNullOrEmpty(log.FileName))
                    {
                        payload.Sentences.Add(ToWire(log));
                    }
                }
            }

            if (payload.Words.Count == 0 && payload.Sentences.Count == 0)
            {
                return null;
            }

            string path = $"/v1/me/progress/{language.ToString().ToLowerInvariant()}";
            BackendResult<BackendProgressPayload> result = await _client.PostAsync<BackendProgressPayload>(path, payload, ct);
            if (!result.IsSuccess)
            {
                HandleFailure(result.Error, "Failed to save progress");
                return null;
            }

            if (result.Data != null)
            {
                _progressCache.Remove(language);
            }

            return result.Data;
        }

        private async UniTask<BackendProgressPayload> LoadProgressCachedAsync(Languages language, CancellationToken ct)
        {
            if (!CheckSession())
            {
                return null;
            }

            if (_progressCache.TryGetValue(language, out BackendProgressPayload cached))
            {
                return cached;
            }

            string path = $"/v1/me/progress/{language.ToString().ToLowerInvariant()}";
            BackendResult<BackendProgressPayload> result = await _client.GetAsync<BackendProgressPayload>(path, ct);
            if (!result.IsSuccess)
            {
                if (result.StatusCode == 404)
                {
                    return null;
                }

                HandleFailure(result.Error, "Failed to load progress");
                return null;
            }

            BackendProgressPayload payload = result.Data ?? new BackendProgressPayload();
            _progressCache[language] = payload;
            return payload;
        }

        public static BackendQuestLogWire ToWire(IQuestLog log)
        {
            var wire = new BackendQuestLogWire
            {
                Key = log.FileName,
                Mark = log.Mark,
                SuccessSequence = log.SuccessSequence,
                UtcTime = UtcTimeUtil.FormatRfc3339Millis(log.UtcTime),
            };

            if (log.Log != null)
            {
                foreach (var unit in log.Log)
                {
                    if (unit == null)
                    {
                        continue;
                    }

                    wire.Answers.Add(new BackendAnswerWire
                    {
                        UtcTime = UtcTimeUtil.FormatRfc3339Millis(unit.UtcTime),
                        IsCorrect = unit.IsCorrect,
                    });
                }
            }

            return wire;
        }

        public static ProgressData<VocabularyQuestLog> MapVocabulary(List<BackendQuestLogWire> wires)
        {
            if (wires == null || wires.Count == 0)
            {
                return null;
            }

            var logs = new Dictionary<string, VocabularyQuestLog>();
            DateTime latest = DateTime.MinValue;
            foreach (var wire in wires)
            {
                if (wire == null || string.IsNullOrEmpty(wire.Key))
                {
                    continue;
                }

                DateTime entryTime = UtcTimeUtil.ParseUtcMillis(wire.UtcTime);
                if (entryTime > latest)
                {
                    latest = entryTime;
                }

                var queue = new Queue<LogUnit>();
                if (wire.Answers != null)
                {
                    foreach (var answer in wire.Answers)
                    {
                        if (answer != null)
                        {
                            queue.Enqueue(new LogUnit(UtcTimeUtil.ParseUtcMillis(answer.UtcTime), answer.IsCorrect, false));
                        }
                    }
                }

                var questLog = new VocabularyQuestLog(wire.Key, wire.Mark, wire.SuccessSequence, queue);
                questLog.SetTime(entryTime);
                logs[wire.Key] = questLog;
            }

            return new ProgressData<VocabularyQuestLog>(latest == DateTime.MinValue ? UtcTimeUtil.TruncateToMillis(DateTime.UtcNow) : latest, logs);
        }

        public static ProgressData<SentenceQuestLog> MapSentences(List<BackendQuestLogWire> wires)
        {
            if (wires == null || wires.Count == 0)
            {
                return null;
            }

            var logs = new Dictionary<string, SentenceQuestLog>();
            DateTime latest = DateTime.MinValue;
            foreach (var wire in wires)
            {
                if (wire == null || string.IsNullOrEmpty(wire.Key))
                {
                    continue;
                }

                DateTime entryTime = UtcTimeUtil.ParseUtcMillis(wire.UtcTime);
                if (entryTime > latest)
                {
                    latest = entryTime;
                }

                var queue = new Queue<LogUnit>();
                if (wire.Answers != null)
                {
                    foreach (var answer in wire.Answers)
                    {
                        if (answer != null)
                        {
                            queue.Enqueue(new LogUnit(UtcTimeUtil.ParseUtcMillis(answer.UtcTime), answer.IsCorrect, false));
                        }
                    }
                }

                var questLog = new SentenceQuestLog(wire.Key, wire.Mark, wire.SuccessSequence, queue);
                questLog.SetTime(entryTime);
                logs[wire.Key] = questLog;
            }

            return new ProgressData<SentenceQuestLog>(latest == DateTime.MinValue ? UtcTimeUtil.TruncateToMillis(DateTime.UtcNow) : latest, logs);
        }

        public static void UpsertVocabulary(ProgressData<VocabularyQuestLog> target, List<BackendQuestLogWire> wires)
        {
            if (target == null || wires == null || wires.Count == 0)
            {
                return;
            }

            DateTime latest = target.UtcTime;
            foreach (var wire in wires)
            {
                if (wire == null || string.IsNullOrEmpty(wire.Key))
                {
                    continue;
                }

                DateTime entryTime = UtcTimeUtil.ParseUtcMillis(wire.UtcTime);
                if (entryTime > latest)
                {
                    latest = entryTime;
                }

                var queue = new Queue<LogUnit>();
                if (wire.Answers != null)
                {
                    foreach (var answer in wire.Answers)
                    {
                        if (answer != null)
                        {
                            queue.Enqueue(new LogUnit(UtcTimeUtil.ParseUtcMillis(answer.UtcTime), answer.IsCorrect, false));
                        }
                    }
                }

                var questLog = new VocabularyQuestLog(wire.Key, wire.Mark, wire.SuccessSequence, queue);
                questLog.SetTime(entryTime);
                target.Log[wire.Key] = questLog;
            }

            if (latest > target.UtcTime)
            {
                target.SetTime(latest);
            }
        }

        public static void UpsertSentences(ProgressData<SentenceQuestLog> target, List<BackendQuestLogWire> wires)
        {
            if (target == null || wires == null || wires.Count == 0)
            {
                return;
            }

            DateTime latest = target.UtcTime;
            foreach (var wire in wires)
            {
                if (wire == null || string.IsNullOrEmpty(wire.Key))
                {
                    continue;
                }

                DateTime entryTime = UtcTimeUtil.ParseUtcMillis(wire.UtcTime);
                if (entryTime > latest)
                {
                    latest = entryTime;
                }

                var queue = new Queue<LogUnit>();
                if (wire.Answers != null)
                {
                    foreach (var answer in wire.Answers)
                    {
                        if (answer != null)
                        {
                            queue.Enqueue(new LogUnit(UtcTimeUtil.ParseUtcMillis(answer.UtcTime), answer.IsCorrect, false));
                        }
                    }
                }

                var questLog = new SentenceQuestLog(wire.Key, wire.Mark, wire.SuccessSequence, queue);
                questLog.SetTime(entryTime);
                target.Log[wire.Key] = questLog;
            }

            if (latest > target.UtcTime)
            {
                target.SetTime(latest);
            }
        }

        private void HandleFailure(BackendError error, string description)
        {
            if (error == null)
            {
                return;
            }

            if (error.StatusCode == 401)
            {
                _onNotAuthenticated?.Invoke();
                return;
            }

            string message = error.IsNetworkError || error.IsTimeout
                ? $"{description}. Check the internet connection"
                : error.StatusCode == 429 || error.StatusCode >= 500
                    ? $"{description}. Service is unavailable, try again later"
                    : description;

            _errorHandler?.HandleError(new InvalidOperationException($"{error.Code}: {error.Message}"), message);
        }
    }
}
