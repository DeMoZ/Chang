using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using Chang.Profile;
using Chang.Services.Backend;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Unity.Services.Authentication;
using Debug = DMZ.DebugSystem.DMZLogger;

namespace Chang.Services.DataProvider
{
    public class BackendProgressAnswer
    {
        [JsonProperty("utcTime")] public string UtcTime;
        [JsonProperty("isCorrect")] public bool IsCorrect;
    }

    public class BackendProgressLog
    {
        [JsonProperty("key")] public string Key;
        [JsonProperty("mark")] public int Mark;
        [JsonProperty("successSequence")] public int SuccessSequence;
        [JsonProperty("utcTime")] public string UtcTime;
        [JsonProperty("answers")] public List<BackendProgressAnswer> Answers;
    }

    public class BackendProgressPayload
    {
        [JsonProperty("words")] public List<BackendProgressLog> Words = new();
        [JsonProperty("sentences")] public List<BackendProgressLog> Sentences = new();
    }

    public class BackendDataProvider : IDataProvider
    {
        public const int MaxLogsPerRequest = 2000;
        private const int MaxKeyLength = 256;
        private const string UtcFormat = "yyyy-MM-dd'T'HH:mm:ss.fff'Z'";

        private readonly BackendClient _backendClient;
        private readonly Action _onNotAuthenticated;
        private readonly Func<bool> _isSignedIn;
        private readonly Func<string> _getPlayerId;

        public string PlayerId => _getPlayerId();

        public BackendDataProvider(
            BackendClient backendClient,
            Action onNotAuthenticated,
            Func<bool> isSignedIn = null,
            Func<string> getPlayerId = null)
        {
            _backendClient = backendClient;
            _onNotAuthenticated = onNotAuthenticated;
            _isSignedIn = isSignedIn ?? (() => AuthenticationService.Instance.IsSignedIn);
            _getPlayerId = getPlayerId ?? (() => AuthenticationService.Instance.PlayerId);
        }

        public void Dispose()
        {
        }

        public bool CheckSession()
        {
            bool isAuthenticated = _isSignedIn();
            if (!isAuthenticated)
            {
                Debug.LogError("User is not authenticated.");
                _onNotAuthenticated?.Invoke();
            }

            return isAuthenticated;
        }

        public async UniTask<(bool IsSuccess, ProfileData Data)> TryLoadProfileDataAsync(CancellationToken ct)
        {
            if (!CheckSession())
            {
                return (false, null);
            }

            BackendResult<JObject> result = await _backendClient.GetAsync<JObject>("/v1/me/profile", ct: ct);
            if (!result.IsSuccess)
            {
                Debug.LogWarning($"[{nameof(BackendDataProvider)}] [{nameof(TryLoadProfileDataAsync)}] failed: {result.StatusCode} {result.Error?.Code}");
                return (false, null);
            }

            if (result.Data == null || !result.Data.HasValues)
            {
                return (true, null);
            }

            try
            {
                return (true, result.Data.ToObject<ProfileData>());
            }
            catch (JsonException e)
            {
                Debug.LogWarning($"[{nameof(BackendDataProvider)}] [{nameof(TryLoadProfileDataAsync)}] parse failed: {e.Message}");
                return (false, null);
            }
        }

        public async UniTask<ProfileData> LoadProfileDataAsync(CancellationToken ct)
        {
            var (_, data) = await TryLoadProfileDataAsync(ct);
            return data;
        }

        public async UniTask<bool> TrySaveProfileDataAsync(ProfileData data, CancellationToken ct)
        {
            if (!CheckSession())
            {
                return false;
            }

            BackendResult<object> result = await _backendClient.PutAsync<object>("/v1/me/profile", data, ct);
            if (!result.IsSuccess)
            {
                Debug.LogWarning($"[{nameof(BackendDataProvider)}] [{nameof(TrySaveProfileDataAsync)}] failed: {result.StatusCode} {result.Error?.Code}");
            }

            return result.IsSuccess;
        }

        public async UniTask SaveProfileDataAsync(ProfileData data, CancellationToken ct)
        {
            await TrySaveProfileDataAsync(data, ct);
        }

        public async UniTask<(bool IsSuccess, ProgressData<VocabularyQuestLog> Vocabulary, ProgressData<SentenceQuestLog> Sentences)> LoadProgressAsync(
            Languages language,
            CancellationToken ct)
        {
            if (!CheckSession())
            {
                return (false, null, null);
            }

            BackendResult<BackendProgressPayload> result = await _backendClient.GetAsync<BackendProgressPayload>($"/v1/me/progress/{language}", ct: ct);
            if (!result.IsSuccess)
            {
                Debug.LogWarning($"[{nameof(BackendDataProvider)}] [{nameof(LoadProgressAsync)}] {language} failed: {result.StatusCode} {result.Error?.Code}");
                return (false, null, null);
            }

            var payload = result.Data ?? new BackendProgressPayload();
            return (true, ToVocabularyProgress(payload.Words), ToSentencesProgress(payload.Sentences));
        }

        public async UniTask<ProgressData<VocabularyQuestLog>> LoadVocabularyProgressDataAsync(Languages language, CancellationToken ct)
        {
            var (_, vocabulary, _) = await LoadProgressAsync(language, ct);
            return vocabulary;
        }

        public async UniTask<ProgressData<SentenceQuestLog>> LoadSentencesProgressDataAsync(Languages language, CancellationToken ct)
        {
            var (_, _, sentences) = await LoadProgressAsync(language, ct);
            return sentences;
        }

        public async UniTask<(bool IsSuccess, List<VocabularyQuestLog> Words, List<SentenceQuestLog> Sentences)> SaveChangedLogsAsync(
            Languages language,
            IReadOnlyList<VocabularyQuestLog> words,
            IReadOnlyList<SentenceQuestLog> sentences,
            CancellationToken ct)
        {
            if (!CheckSession())
            {
                return (false, null, null);
            }

            List<BackendProgressLog> wordDtos = ToDtos(words);
            List<BackendProgressLog> sentenceDtos = ToDtos(sentences);
            if (wordDtos.Count == 0 && sentenceDtos.Count == 0)
            {
                return (true, new List<VocabularyQuestLog>(), new List<SentenceQuestLog>());
            }

            var mergedWords = new List<VocabularyQuestLog>();
            var mergedSentences = new List<SentenceQuestLog>();
            int wordIndex = 0;
            int sentenceIndex = 0;

            while (wordIndex < wordDtos.Count || sentenceIndex < sentenceDtos.Count)
            {
                int wordCount = Math.Min(MaxLogsPerRequest, wordDtos.Count - wordIndex);
                int remaining = MaxLogsPerRequest - wordCount;
                int sentenceCount = Math.Min(remaining, sentenceDtos.Count - sentenceIndex);

                var chunk = new BackendProgressPayload
                {
                    Words = wordCount > 0 ? wordDtos.GetRange(wordIndex, wordCount) : new List<BackendProgressLog>(),
                    Sentences = sentenceCount > 0 ? sentenceDtos.GetRange(sentenceIndex, sentenceCount) : new List<BackendProgressLog>(),
                };

                wordIndex += wordCount;
                sentenceIndex += sentenceCount;

                BackendResult<BackendProgressPayload> result = await _backendClient.PostAsync<BackendProgressPayload>(
                    $"/v1/me/progress/{language}",
                    chunk,
                    ct);
                if (!result.IsSuccess)
                {
                    Debug.LogWarning($"[{nameof(BackendDataProvider)}] [{nameof(SaveChangedLogsAsync)}] {language} failed: {result.StatusCode} {result.Error?.Code}");
                    return (false, null, null);
                }

                if (result.Data?.Words != null)
                {
                    mergedWords.AddRange(result.Data.Words.Select(FromDtoVocabulary).Where(log => log != null));
                }

                if (result.Data?.Sentences != null)
                {
                    mergedSentences.AddRange(result.Data.Sentences.Select(FromDtoSentence).Where(log => log != null));
                }
            }

            return (true, mergedWords, mergedSentences);
        }

        public async UniTask SaveProgressDataAsync(
            Languages language,
            ProgressData<VocabularyQuestLog> vocabulary,
            ProgressData<SentenceQuestLog> sentences,
            CancellationToken ct)
        {
            List<VocabularyQuestLog> words = vocabulary?.Log?.Values.Where(log => log != null).ToList();
            List<SentenceQuestLog> sentenceLogs = sentences?.Log?.Values.Where(log => log != null).ToList();
            await SaveChangedLogsAsync(language, words, sentenceLogs, ct);
        }

        public async UniTask<StoredPlayerData> LoadAllAsync(IEnumerable<Languages> languages, CancellationToken ct)
        {
            if (!_isSignedIn())
            {
                throw new InvalidOperationException("The player is not signed in.");
            }

            var (profileOk, profile) = await TryLoadProfileDataAsync(ct);
            if (!profileOk)
            {
                throw new InvalidOperationException("Failed to load profile from backend.");
            }

            var data = new StoredPlayerData { Profile = profile };
            if (languages != null)
            {
                foreach (Languages language in languages.Distinct())
                {
                    var (ok, vocabulary, sentences) = await LoadProgressAsync(language, ct);
                    if (!ok)
                    {
                        throw new InvalidOperationException($"Failed to load {language} progress from backend.");
                    }

                    if (vocabulary != null && vocabulary.Log.Count > 0)
                    {
                        data.Vocabulary[language] = vocabulary;
                    }

                    if (sentences != null && sentences.Log.Count > 0)
                    {
                        data.Sentences[language] = sentences;
                    }
                }
            }

            return data;
        }

        public async UniTask SaveAllAsync(StoredPlayerData data, CancellationToken ct)
        {
            if (!_isSignedIn())
            {
                throw new InvalidOperationException("The player is not signed in.");
            }

            if (data.Profile != null && !await TrySaveProfileDataAsync(data.Profile, ct))
            {
                throw new InvalidOperationException("Failed to save profile to backend.");
            }

            foreach (Languages language in data.Vocabulary.Keys.Union(data.Sentences.Keys).Distinct())
            {
                data.Vocabulary.TryGetValue(language, out var vocabulary);
                data.Sentences.TryGetValue(language, out var sentences);
                List<VocabularyQuestLog> words = vocabulary?.Log?.Values.Where(log => log != null).ToList();
                List<SentenceQuestLog> sentenceLogs = sentences?.Log?.Values.Where(log => log != null).ToList();
                var (ok, _, _) = await SaveChangedLogsAsync(language, words, sentenceLogs, ct);
                if (!ok)
                {
                    throw new InvalidOperationException($"Failed to save {language} progress to backend.");
                }
            }
        }

        public async UniTask EraseAllAsync(CancellationToken ct)
        {
            if (!CheckSession())
            {
                throw new InvalidOperationException("The player is not signed in.");
            }

            BackendResult<object> result = await _backendClient.DeleteAsync<object>("/v1/me", ct);
            if (!result.IsSuccess)
            {
                throw new InvalidOperationException($"Failed to delete player data ({result.StatusCode} {result.Error?.Code}).");
            }
        }

        private static List<BackendProgressLog> ToDtos<T>(IReadOnlyList<T> logs) where T : IQuestLog
        {
            var result = new List<BackendProgressLog>();
            if (logs == null)
            {
                return result;
            }

            foreach (T log in logs)
            {
                if (log == null || string.IsNullOrEmpty(log.FileName) || log.FileName.Length > MaxKeyLength)
                {
                    continue;
                }

                var answers = (log.Log ?? Enumerable.Empty<LogUnit>())
                    .Where(unit => unit != null)
                    .Select(unit => new BackendProgressAnswer
                    {
                        UtcTime = FormatUtcTime(unit.UtcTime),
                        IsCorrect = unit.IsCorrect,
                    })
                    .TakeLast(ProjectConstants.LOG_LIMIT)
                    .ToList();

                result.Add(new BackendProgressLog
                {
                    Key = log.FileName,
                    Mark = Math.Clamp(log.Mark, ProjectConstants.MARK_MIN, ProjectConstants.MARK_MAX),
                    SuccessSequence = Math.Clamp(log.SuccessSequence, 0, 10),
                    UtcTime = FormatUtcTime(log.UtcTime),
                    Answers = answers,
                });
            }

            return result;
        }

        private static ProgressData<VocabularyQuestLog> ToVocabularyProgress(List<BackendProgressLog> dtos)
        {
            var dict = new Dictionary<string, VocabularyQuestLog>(StringComparer.Ordinal);
            DateTime maxTime = DateTime.MinValue;
            if (dtos != null)
            {
                foreach (var dto in dtos)
                {
                    VocabularyQuestLog log = FromDtoVocabulary(dto);
                    if (log == null)
                    {
                        continue;
                    }

                    dict[log.FileName] = log;
                    if (log.UtcTime > maxTime)
                    {
                        maxTime = log.UtcTime;
                    }
                }
            }

            return new ProgressData<VocabularyQuestLog>(maxTime, dict);
        }

        private static ProgressData<SentenceQuestLog> ToSentencesProgress(List<BackendProgressLog> dtos)
        {
            var dict = new Dictionary<string, SentenceQuestLog>(StringComparer.Ordinal);
            DateTime maxTime = DateTime.MinValue;
            if (dtos != null)
            {
                foreach (var dto in dtos)
                {
                    SentenceQuestLog log = FromDtoSentence(dto);
                    if (log == null)
                    {
                        continue;
                    }

                    dict[log.FileName] = log;
                    if (log.UtcTime > maxTime)
                    {
                        maxTime = log.UtcTime;
                    }
                }
            }

            return new ProgressData<SentenceQuestLog>(maxTime, dict);
        }

        private static VocabularyQuestLog FromDtoVocabulary(BackendProgressLog dto)
        {
            if (dto == null || string.IsNullOrEmpty(dto.Key))
            {
                return null;
            }

            var log = new VocabularyQuestLog(dto.Key, dto.Mark, dto.SuccessSequence, ToAnswers(dto.Answers));
            log.SetTime(ParseUtcTime(dto.UtcTime));
            return log;
        }

        private static SentenceQuestLog FromDtoSentence(BackendProgressLog dto)
        {
            if (dto == null || string.IsNullOrEmpty(dto.Key))
            {
                return null;
            }

            var log = new SentenceQuestLog(dto.Key, dto.Mark, dto.SuccessSequence, ToAnswers(dto.Answers));
            log.SetTime(ParseUtcTime(dto.UtcTime));
            return log;
        }

        private static Queue<LogUnit> ToAnswers(List<BackendProgressAnswer> answers)
        {
            var queue = new Queue<LogUnit>();
            if (answers == null)
            {
                return queue;
            }

            foreach (var answer in answers)
            {
                if (answer == null)
                {
                    continue;
                }

                queue.Enqueue(new LogUnit(ParseUtcTime(answer.UtcTime), answer.IsCorrect, false));
            }

            return queue;
        }

        private static string FormatUtcTime(DateTime dt)
        {
            return PlayerDataMerge.UtcMillis(dt).ToString(UtcFormat, CultureInfo.InvariantCulture);
        }

        private static DateTime ParseUtcTime(string value)
        {
            if (DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out DateTime parsed))
            {
                return PlayerDataMerge.UtcMillis(parsed);
            }

            return DateTime.MinValue;
        }
    }
}
