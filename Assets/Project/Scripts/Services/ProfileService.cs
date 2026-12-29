using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Chang.Core;
using Chang.Profile;
using Chang.Services.Backend;
using Chang.Services.DataProvider;
using Cysharp.Threading.Tasks;
using Zenject;
using Debug = DMZ.DebugSystem.DMZLogger;

namespace Chang.Services
{
    public partial class ProfileService : IDisposable
    {
        private readonly PlayerProfile _playerProfile;
        private readonly PrefsDataProvider _prefsDataProvider;
        private readonly BackendDataProvider _backendDataProvider;
        private readonly LanguagesConfig _languagesConfig;

        private PendingSyncKeys _pendingSyncKeys;

        public ProgressData<VocabularyQuestLog> VocabularyProgress => _playerProfile.VocabularyProgress;
        public ProgressData<SentenceQuestLog> SentencesProgress => _playerProfile.SentencesProgress;
        public ProfileData ProfileData => _playerProfile.ProfileData;
        public string PlayerId => _backendDataProvider.PlayerId;
        public Dictionary<string, VocabularySection> ReorderedVocabularySections => _playerProfile.ReorderedVocabularySections;
        public Dictionary<string, SentencesSection> ReorderedSentencesSections => _playerProfile.ReorderedSentencesSections;
        public Languages LearnLanguage => _playerProfile.ProfileData.LearnLanguage;
        public string ReorderedSectionKey(string section) => $"{LearnLanguage}/{section}";
        
        [Inject]
        public ProfileService(PlayerProfile playerProfile, BackendClient backendClient, AuthorizationService authorizationService,
            LanguagesConfig languagesConfig)
        {
            _playerProfile = playerProfile;
            _languagesConfig = languagesConfig;
            _prefsDataProvider = new PrefsDataProvider();
            _backendDataProvider = new BackendDataProvider(backendClient, authorizationService.RequestAuthentication);
            _pendingSyncKeys = _prefsDataProvider.LoadPendingSyncKeys();
            authorizationService.SetGuestUpgradeHandlers(KeepGuestDataForMergeAsync, DropPendingGuestData);
            authorizationService.SetAccountDeleteHandlers(
                async () =>
                {
                    await _backendDataProvider.EraseAllAsync(_cts.Token);
                    ResetPlayerData();
                },
                () =>
                {
                    _pendingSyncKeys.Clear();
                    _prefsDataProvider.Clear();
                    _prefsDataProvider.DeletePendingGuestData();
                });
        }

        private void ResetPlayerData()
        {
            _playerProfile.ProfileData = new ProfileData { NativeLanguage = _languagesConfig.GetDeviceLanguage(UnityEngine.Application.systemLanguage) };
            _playerProfile.ProfileData.SetPlayerId(_backendDataProvider.PlayerId);
            Languages language = _playerProfile.ProfileData.LearnLanguage;
            _playerProfile.VocabularyProgressDict.Clear();
            _playerProfile.SentencesProgressDict.Clear();
            _playerProfile.VocabularyProgressDict[language] = new ProgressData<VocabularyQuestLog>();
            _playerProfile.SentencesProgressDict[language] = new ProgressData<SentenceQuestLog>();
            _pendingSyncKeys.Clear();
            _prefsDataProvider.Clear();
            _prefsDataProvider.DeletePendingGuestData();
            Debug.Log("ResetPlayerData: the profile and progress are empty in memory and locally.");
        }

        public void Dispose()
        {
            _cts.Cancel();
            _cts.Dispose();
            _prefsDataProvider.Dispose();
            _backendDataProvider.Dispose();
        }

        /// <summary>
        /// Loads the backend and the local data, merging progress logs per key with the writer merge rule.
        /// The local data of another player is ignored.
        /// The data of a guest who signed in to this account is merged first, see <see cref="MergePendingGuestDataAsync"/>
        /// </summary>
        /// <returns>false if the player is not authenticated, authentication is requested then</returns>
        public async UniTask<bool> LoadStoredData(CancellationToken ct)
        {
            if (!_backendDataProvider.CheckSession())
            {
                return false;
            }

            string playerId = _backendDataProvider.PlayerId;
            await MergePendingGuestDataAsync(playerId, ct);

            ProfileData prefsProfile = await _prefsDataProvider.LoadProfileDataAsync(ct);
            if (prefsProfile != null && prefsProfile.UnityCloudSavePlayerId != playerId)
            {
                Debug.LogWarning($"Local data belongs to the player: {prefsProfile.UnityCloudSavePlayerId}, it is deleted.");
                _prefsDataProvider.Clear();
                _pendingSyncKeys.Clear();
                prefsProfile = null;
            }
            else
            {
                _pendingSyncKeys = _prefsDataProvider.LoadPendingSyncKeys();
            }

            var (profileOk, cloudProfile) = await _backendDataProvider.TryLoadProfileDataAsync(ct);
            ProfileData profile = SelectNewer(cloudProfile, prefsProfile, data => data.UtcTime)
                ?? new ProfileData { NativeLanguage = _languagesConfig.GetDeviceLanguage(UnityEngine.Application.systemLanguage) };
            profile.SetPlayerId(playerId);
            Languages language = profile.LearnLanguage;

            ProgressData<VocabularyQuestLog> prefsVocabulary = await _prefsDataProvider.LoadVocabularyProgressDataAsync(language, ct);
            ProgressData<SentenceQuestLog> prefsSentences = await _prefsDataProvider.LoadSentencesProgressDataAsync(language, ct);

            _playerProfile.ProfileData = profile;
            if (profileOk && profile == prefsProfile)
            {
                await _backendDataProvider.TrySaveProfileDataAsync(profile, ct);
            }

            var (progressOk, cloudVocabulary, cloudSentences) = await _backendDataProvider.LoadProgressAsync(language, ct);
            if (progressOk)
            {
                await MergeAndSyncProgressAsync(language, cloudVocabulary, cloudSentences, prefsVocabulary, prefsSentences, ct);
            }
            else
            {
                _playerProfile.VocabularyProgressDict[language] = prefsVocabulary ?? new ProgressData<VocabularyQuestLog>();
                _playerProfile.SentencesProgressDict[language] = prefsSentences ?? new ProgressData<SentenceQuestLog>();
            }

            await _prefsDataProvider.SaveProfileDataAsync(_playerProfile.ProfileData, ct);
            await _prefsDataProvider.SaveProgressDataAsync(language, _playerProfile.VocabularyProgress, _playerProfile.SentencesProgress, ct);
            _prefsDataProvider.SavePendingSyncKeys(_pendingSyncKeys);
            RefreshPrefsDataView();

            return true;
        }

        public async UniTask<bool> ReloadProgressAsync(CancellationToken ct = default)
        {
            if (!_backendDataProvider.CheckSession())
            {
                return false;
            }

            Languages language = LearnLanguage;
            var (progressOk, cloudVocabulary, cloudSentences) = await _backendDataProvider.LoadProgressAsync(language, ct);
            if (!progressOk)
            {
                return false;
            }

            _playerProfile.VocabularyProgressDict.TryGetValue(language, out var localVocabulary);
            _playerProfile.SentencesProgressDict.TryGetValue(language, out var localSentences);
            await MergeAndSyncProgressAsync(language, cloudVocabulary, cloudSentences, localVocabulary, localSentences, ct);

            await _prefsDataProvider.SaveProgressDataAsync(language, _playerProfile.VocabularyProgress, _playerProfile.SentencesProgress, ct);
            _prefsDataProvider.SavePendingSyncKeys(_pendingSyncKeys);
            RefreshPrefsDataView();
            return true;
        }

        public async UniTask SaveProfileDataAsync(CancellationToken ct)
        {
            _playerProfile.ProfileData.SetTime(DateTime.UtcNow);

            await _prefsDataProvider.SaveProfileDataAsync(_playerProfile.ProfileData, ct);
            await _backendDataProvider.TrySaveProfileDataAsync(_playerProfile.ProfileData, ct);
            RefreshPrefsDataView();
        }

        /// <summary>
        /// Saves only the progress keys changed since the last successful backend save
        /// </summary>
        public async UniTask SaveProgressAsync(CancellationToken ct)
        {
            Languages language = LearnLanguage;
            if (!_pendingSyncKeys.HasPending(language))
            {
                return;
            }

            ProgressData<VocabularyQuestLog> vocabulary = _playerProfile.VocabularyProgress;
            ProgressData<SentenceQuestLog> sentences = _playerProfile.SentencesProgress;
            await _prefsDataProvider.SaveProgressDataAsync(language, vocabulary, sentences, ct);
            _prefsDataProvider.SavePendingSyncKeys(_pendingSyncKeys);

            List<VocabularyQuestLog> wordsToSend = SnapshotPending(vocabulary.Log, _pendingSyncKeys.GetVocabulary(language), PlayerDataMerge.CloneVocabularyLog, out var sentWordTimes);
            List<SentenceQuestLog> sentencesToSend = SnapshotPending(sentences.Log, _pendingSyncKeys.GetSentences(language), PlayerDataMerge.CloneSentenceLog, out var sentSentenceTimes);

            var (ok, mergedWords, mergedSentences) = await _backendDataProvider.SaveChangedLogsAsync(language, wordsToSend, sentencesToSend, ct);
            if (ok)
            {
                ClearSyncedKeys(language, sentWordTimes, sentSentenceTimes, vocabulary.Log, sentences.Log);
                ApplyMergedLogs(vocabulary.Log, mergedWords, PlayerDataMerge.CloneVocabularyLog);
                ApplyMergedLogs(sentences.Log, mergedSentences, PlayerDataMerge.CloneSentenceLog);
                await _prefsDataProvider.SaveProgressDataAsync(language, vocabulary, sentences, ct);
                _prefsDataProvider.SavePendingSyncKeys(_pendingSyncKeys);
            }

            RefreshPrefsDataView();
        }

        public void AddVocabularyLog(string key, bool isCorrect, bool needIncrement = true)
        {
            Debug.Log($"Add vocabulary Log key: {key}, isCorrect {isCorrect}");
            Dictionary<string, VocabularyQuestLog> logs = _playerProfile.VocabularyProgress.Log;

            if (!logs.TryGetValue(key, out VocabularyQuestLog questLog))
            {
                questLog = new VocabularyQuestLog(key);
                logs[key] = questLog;
            }

            LogUnit logUnit = new LogUnit(PlayerDataMerge.UtcMillis(DateTime.UtcNow), isCorrect, needIncrement);
            _playerProfile.VocabularyProgress.SetTime(logUnit.UtcTime);
            questLog.SetTime(logUnit.UtcTime);
            questLog.AddLog(logUnit);
            _pendingSyncKeys.MarkVocabulary(LearnLanguage, key);
        }

        public void AddSentenceLog(string key, bool isCorrect, bool needIncrement = true)
        {
            Debug.Log($"Add sentence Log key: {key}, isCorrect {isCorrect}");
            Dictionary<string, SentenceQuestLog> logs = _playerProfile.SentencesProgress.Log;

            if (!logs.TryGetValue(key, out SentenceQuestLog questLog))
            {
                questLog = new SentenceQuestLog(key);
                logs[key] = questLog;
            }
            
            LogUnit logUnit = new LogUnit(PlayerDataMerge.UtcMillis(DateTime.UtcNow), isCorrect, needIncrement);
            _playerProfile.SentencesProgress.SetTime(logUnit.UtcTime);
            questLog.SetTime(logUnit.UtcTime);
            questLog.AddLog(logUnit);
            _pendingSyncKeys.MarkSentence(LearnLanguage, key);
        }

        public int GetVocabularyMark(string key)
        {
            Dictionary<string, VocabularyQuestLog> logs = _playerProfile.VocabularyProgress.Log;

            if (logs.TryGetValue(key, out VocabularyQuestLog questLog))
            {
                return questLog.Mark;
            }

            return 0;
        }

        public float GetSentencesMark(string key)
        {
            Dictionary<string, SentenceQuestLog> logs = _playerProfile.SentencesProgress.Log;

            if (logs.TryGetValue(key, out SentenceQuestLog questLog))
            {
                return questLog.Mark;
            }

            return 0;
        }
        
        public bool TryGetVocabularyLog(string key, out VocabularyQuestLog vocabularyQuestLog)
        {
            Dictionary<string, VocabularyQuestLog> logs = _playerProfile.VocabularyProgress.Log;
            return logs.TryGetValue(key, out vocabularyQuestLog);
        }

        private async UniTask MergeAndSyncProgressAsync(
            Languages language,
            ProgressData<VocabularyQuestLog> cloudVocabulary,
            ProgressData<SentenceQuestLog> cloudSentences,
            ProgressData<VocabularyQuestLog> localVocabulary,
            ProgressData<SentenceQuestLog> localSentences,
            CancellationToken ct)
        {
            ProgressData<VocabularyQuestLog> mergedVocabulary = PlayerDataMerge.WriterMergeProgress(
                cloudVocabulary,
                localVocabulary,
                _pendingSyncKeys.GetVocabulary(language),
                PlayerDataMerge.CloneVocabularyLog,
                out List<VocabularyQuestLog> wordsToPush);
            ProgressData<SentenceQuestLog> mergedSentences = PlayerDataMerge.WriterMergeProgress(
                cloudSentences,
                localSentences,
                _pendingSyncKeys.GetSentences(language),
                PlayerDataMerge.CloneSentenceLog,
                out List<SentenceQuestLog> sentencesToPush);

            _playerProfile.VocabularyProgressDict[language] = mergedVocabulary;
            _playerProfile.SentencesProgressDict[language] = mergedSentences;

            if (wordsToPush.Count == 0 && sentencesToPush.Count == 0)
            {
                return;
            }

            Dictionary<string, DateTime> sentWordTimes = wordsToPush.ToDictionary(log => log.FileName, log => PlayerDataMerge.UtcMillis(log.UtcTime), StringComparer.Ordinal);
            Dictionary<string, DateTime> sentSentenceTimes = sentencesToPush.ToDictionary(log => log.FileName, log => PlayerDataMerge.UtcMillis(log.UtcTime), StringComparer.Ordinal);

            var (ok, serverWords, serverSentences) = await _backendDataProvider.SaveChangedLogsAsync(language, wordsToPush, sentencesToPush, ct);
            if (!ok)
            {
                foreach (var log in wordsToPush)
                {
                    _pendingSyncKeys.MarkVocabulary(language, log.FileName);
                }

                foreach (var log in sentencesToPush)
                {
                    _pendingSyncKeys.MarkSentence(language, log.FileName);
                }

                return;
            }

            ClearSyncedKeys(language, sentWordTimes, sentSentenceTimes, mergedVocabulary.Log, mergedSentences.Log);
            ApplyMergedLogs(mergedVocabulary.Log, serverWords, PlayerDataMerge.CloneVocabularyLog);
            ApplyMergedLogs(mergedSentences.Log, serverSentences, PlayerDataMerge.CloneSentenceLog);
        }

        private static List<T> SnapshotPending<T>(
            Dictionary<string, T> logs,
            IReadOnlyCollection<string> pendingKeys,
            Func<T, T> clone,
            out Dictionary<string, DateTime> sentTimes) where T : class, IQuestLog
        {
            sentTimes = new Dictionary<string, DateTime>(StringComparer.Ordinal);
            var list = new List<T>();
            foreach (string key in pendingKeys)
            {
                if (logs.TryGetValue(key, out T log) && log != null)
                {
                    T copy = clone(log);
                    list.Add(copy);
                    sentTimes[key] = PlayerDataMerge.UtcMillis(copy.UtcTime);
                }
                else
                {
                    sentTimes[key] = DateTime.MaxValue;
                }
            }

            return list;
        }

        private static void ApplyMergedLogs<T>(Dictionary<string, T> target, List<T> serverLogs, Func<T, T> clone) where T : class, IQuestLog
        {
            if (serverLogs == null)
            {
                return;
            }

            foreach (T serverLog in serverLogs)
            {
                if (serverLog == null || string.IsNullOrEmpty(serverLog.FileName))
                {
                    continue;
                }

                if (target.TryGetValue(serverLog.FileName, out T current) && current != null)
                {
                    PlayerDataMerge.WriterMergeQuestLog(current, serverLog);
                }
                else
                {
                    target[serverLog.FileName] = clone(serverLog);
                }
            }
        }

        private void ClearSyncedKeys(
            Languages language,
            Dictionary<string, DateTime> sentWordTimes,
            Dictionary<string, DateTime> sentSentenceTimes,
            Dictionary<string, VocabularyQuestLog> currentWords,
            Dictionary<string, SentenceQuestLog> currentSentences)
        {
            var wordsToClear = sentWordTimes
                .Where(pair => pair.Value == DateTime.MaxValue || !currentWords.TryGetValue(pair.Key, out var cur) || cur == null || PlayerDataMerge.UtcMillis(cur.UtcTime) <= pair.Value)
                .Select(pair => pair.Key)
                .ToList();
            var sentencesToClear = sentSentenceTimes
                .Where(pair => pair.Value == DateTime.MaxValue || !currentSentences.TryGetValue(pair.Key, out var cur) || cur == null || PlayerDataMerge.UtcMillis(cur.UtcTime) <= pair.Value)
                .Select(pair => pair.Key)
                .ToList();
            _pendingSyncKeys.ClearKeys(language, wordsToClear, sentencesToClear);
        }

        /// <returns>the newer data, the first one on equal time</returns>
        private static T SelectNewer<T>(T first, T second, Func<T, DateTime> getUtcTime) where T : class
        {
            if (first == null || second == null)
            {
                return first ?? second;
            }

            return getUtcTime(second) > getUtcTime(first) ? second : first;
        }
    }
}