using System;
using System.Collections.Generic;
using System.Threading;
using Chang.Core;
using Chang.Profile;
using Chang.Services.Auth;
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

        private readonly HashSet<string> _changedVocabularyKeys = new();
        private readonly HashSet<string> _changedSentenceKeys = new();
        private bool _isVocabularyChanged;
        private bool _isSentencesChanged;

        public ProgressData<VocabularyQuestLog> VocabularyProgress => _playerProfile.VocabularyProgress;
        public ProgressData<SentenceQuestLog> SentencesProgress => _playerProfile.SentencesProgress;
        public ProfileData ProfileData => _playerProfile.ProfileData;
        public string PlayerId => _backendDataProvider.PlayerId;
        public Dictionary<string, VocabularySection> ReorderedVocabularySections => _playerProfile.ReorderedVocabularySections;
        public Dictionary<string, SentencesSection> ReorderedSentencesSections => _playerProfile.ReorderedSentencesSections;
        public Languages LearnLanguage => _playerProfile.ProfileData.LearnLanguage;
        public string ReorderedSectionKey(string section) => $"{LearnLanguage}/{section}";

        [Inject]
        public ProfileService(
            PlayerProfile playerProfile,
            ErrorHandler errorHandler,
            AuthorizationService authorizationService,
            LanguagesConfig languagesConfig,
            BackendClient backendClient,
            BackendSessionManager sessionManager)
        {
            _playerProfile = playerProfile;
            _languagesConfig = languagesConfig;
            _prefsDataProvider = new PrefsDataProvider();
            _backendDataProvider = new BackendDataProvider(backendClient, sessionManager, errorHandler, authorizationService.RequestAuthentication);
            authorizationService.SetGuestUpgradeHandlers(FlushLocalChangesAsync, ClearLocalDataOnSwitch);
            authorizationService.SetAccountDeleteHandlers(ClearLocalDataAfterDelete);
            authorizationService.SetLogoutCleanupHandler(ClearLocalDataAfterDelete);
        }

        private void ClearLocalDataOnSwitch()
        {
            _backendDataProvider.InvalidateCache();
            _changedVocabularyKeys.Clear();
            _changedSentenceKeys.Clear();
            _isVocabularyChanged = false;
            _isSentencesChanged = false;
            _prefsDataProvider.Clear();
            _prefsDataProvider.DeletePendingGuestData();
            Debug.Log("ClearLocalDataOnSwitch: local cache cleared for account switch.");
        }

        private void ClearLocalDataAfterDelete()
        {
            _backendDataProvider.InvalidateCache();
            _playerProfile.ProfileData = new ProfileData { NativeLanguage = _languagesConfig.GetDeviceLanguage(UnityEngine.Application.systemLanguage) };
            Languages language = _playerProfile.ProfileData.LearnLanguage;
            _playerProfile.VocabularyProgressDict.Clear();
            _playerProfile.SentencesProgressDict.Clear();
            _playerProfile.VocabularyProgressDict[language] = new ProgressData<VocabularyQuestLog>();
            _playerProfile.SentencesProgressDict[language] = new ProgressData<SentenceQuestLog>();
            _changedVocabularyKeys.Clear();
            _changedSentenceKeys.Clear();
            _isVocabularyChanged = false;
            _isSentencesChanged = false;
            _prefsDataProvider.Clear();
            _prefsDataProvider.DeletePendingGuestData();
            Debug.Log("ClearLocalDataAfterDelete: profile and progress cleared in memory and locally.");
        }

        public void Dispose()
        {
            _cts.Cancel();
            _cts.Dispose();
            _prefsDataProvider.Dispose();
            _backendDataProvider.Dispose();
        }

        public async UniTask<bool> LoadStoredData(CancellationToken ct)
        {
            if (!_backendDataProvider.CheckSession())
            {
                return false;
            }

            _backendDataProvider.InvalidateCache();
            string playerId = _backendDataProvider.PlayerId;

            ProfileData backendProfile = await _backendDataProvider.LoadProfileDataAsync(ct);
            ProfileData prefsProfile = await _prefsDataProvider.LoadProfileDataAsync(ct);

            if (prefsProfile != null && prefsProfile.UnityCloudSavePlayerId != playerId)
            {
                Debug.LogWarning($"Local data belongs to another player: {prefsProfile.UnityCloudSavePlayerId}, it is deleted.");
                _prefsDataProvider.Clear();
                prefsProfile = null;
            }

            ProfileData profile = SelectNewer(backendProfile, prefsProfile, data => UtcTimeUtil.TruncateToMillis(data.UtcTime))
                ?? new ProfileData { NativeLanguage = _languagesConfig.GetDeviceLanguage(UnityEngine.Application.systemLanguage) };
            profile.SetPlayerId(playerId);
            profile.SetTime(UtcTimeUtil.TruncateToMillis(profile.UtcTime));
            Languages language = profile.LearnLanguage;

            ProgressData<VocabularyQuestLog> backendVocabulary = await _backendDataProvider.LoadVocabularyProgressDataAsync(language, ct);
            ProgressData<SentenceQuestLog> backendSentences = await _backendDataProvider.LoadSentencesProgressDataAsync(language, ct);
            ProgressData<VocabularyQuestLog> prefsVocabulary = await _prefsDataProvider.LoadVocabularyProgressDataAsync(language, ct);
            ProgressData<SentenceQuestLog> prefsSentences = await _prefsDataProvider.LoadSentencesProgressDataAsync(language, ct);

            ProgressData<VocabularyQuestLog> vocabulary = SelectNewer(backendVocabulary, prefsVocabulary, data => UtcTimeUtil.TruncateToMillis(data.UtcTime));
            ProgressData<SentenceQuestLog> sentences = SelectNewer(backendSentences, prefsSentences, data => UtcTimeUtil.TruncateToMillis(data.UtcTime));

            _playerProfile.ProfileData = profile;
            _playerProfile.VocabularyProgressDict[language] = vocabulary ?? new ProgressData<VocabularyQuestLog>();
            _playerProfile.SentencesProgressDict[language] = sentences ?? new ProgressData<SentenceQuestLog>();
            _changedVocabularyKeys.Clear();
            _changedSentenceKeys.Clear();
            _isVocabularyChanged = false;
            _isSentencesChanged = false;

            if (profile == prefsProfile)
            {
                await _backendDataProvider.SaveProfileDataAsync(profile, ct);
            }

            if (vocabulary == prefsVocabulary || sentences == prefsSentences)
            {
                var merged = await _backendDataProvider.SaveChangedProgressAsync(language,
                    vocabulary == prefsVocabulary ? vocabulary?.Log?.Values : null,
                    sentences == prefsSentences ? sentences?.Log?.Values : null,
                    ct);
                ApplyMergedProgress(language, merged);
            }

            await _prefsDataProvider.SaveProfileDataAsync(_playerProfile.ProfileData, ct);
            await _prefsDataProvider.SaveProgressDataAsync(language, _playerProfile.VocabularyProgress, _playerProfile.SentencesProgress, ct);
            RefreshPrefsDataView();

            return true;
        }

        public async UniTask SaveProfileDataAsync(CancellationToken ct)
        {
            _playerProfile.ProfileData.SetTime(UtcTimeUtil.TruncateToMillis(DateTime.UtcNow));

            await _prefsDataProvider.SaveProfileDataAsync(_playerProfile.ProfileData, ct);
            await _backendDataProvider.SaveProfileDataAsync(_playerProfile.ProfileData, ct);
            RefreshPrefsDataView();
        }

        public async UniTask SaveProgressAsync(CancellationToken ct)
        {
            await SaveProgressWithResultAsync(ct);
        }

        public async UniTask<bool> SaveProgressWithResultAsync(CancellationToken ct)
        {
            if (!_isVocabularyChanged && !_isSentencesChanged)
            {
                return true;
            }

            var savedVocabKeys = new List<string>(_changedVocabularyKeys);
            var savedSentenceKeys = new List<string>(_changedSentenceKeys);
            bool vocabWasChanged = _isVocabularyChanged;
            bool sentencesWasChanged = _isSentencesChanged;

            var changedVocab = new List<VocabularyQuestLog>();
            if (vocabWasChanged)
            {
                foreach (string key in savedVocabKeys)
                {
                    if (_playerProfile.VocabularyProgress.Log.TryGetValue(key, out VocabularyQuestLog log))
                    {
                        changedVocab.Add(log);
                    }
                }
            }

            var changedSentences = new List<SentenceQuestLog>();
            if (sentencesWasChanged)
            {
                foreach (string key in savedSentenceKeys)
                {
                    if (_playerProfile.SentencesProgress.Log.TryGetValue(key, out SentenceQuestLog log))
                    {
                        changedSentences.Add(log);
                    }
                }
            }

            ProgressData<VocabularyQuestLog> vocabulary = vocabWasChanged ? _playerProfile.VocabularyProgress : null;
            ProgressData<SentenceQuestLog> sentences = sentencesWasChanged ? _playerProfile.SentencesProgress : null;
            _changedVocabularyKeys.Clear();
            _changedSentenceKeys.Clear();
            _isVocabularyChanged = false;
            _isSentencesChanged = false;

            await _prefsDataProvider.SaveProgressDataAsync(LearnLanguage, vocabulary, sentences, ct);

            if (changedVocab.Count == 0 && changedSentences.Count == 0)
            {
                RefreshPrefsDataView();
                return true;
            }

            BackendProgressPayload merged = await _backendDataProvider.SaveChangedProgressAsync(LearnLanguage, changedVocab, changedSentences, ct);
            if (merged == null)
            {
                foreach (string key in savedVocabKeys)
                {
                    _changedVocabularyKeys.Add(key);
                }

                foreach (string key in savedSentenceKeys)
                {
                    _changedSentenceKeys.Add(key);
                }

                _isVocabularyChanged |= vocabWasChanged;
                _isSentencesChanged |= sentencesWasChanged;
                RefreshPrefsDataView();
                return false;
            }

            ApplyMergedProgress(LearnLanguage, merged);
            await _prefsDataProvider.SaveProgressDataAsync(LearnLanguage,
                _playerProfile.VocabularyProgressDict.TryGetValue(LearnLanguage, out var mv) ? mv : null,
                _playerProfile.SentencesProgressDict.TryGetValue(LearnLanguage, out var ms) ? ms : null,
                ct);
            RefreshPrefsDataView();
            return true;
        }

        private void ApplyMergedProgress(Languages language, BackendProgressPayload merged)
        {
            if (merged == null)
            {
                return;
            }

            if (merged.Words != null && merged.Words.Count > 0)
            {
                if (!_playerProfile.VocabularyProgressDict.TryGetValue(language, out var vocab) || vocab == null)
                {
                    vocab = new ProgressData<VocabularyQuestLog>();
                    _playerProfile.VocabularyProgressDict[language] = vocab;
                }

                BackendDataProvider.UpsertVocabulary(vocab, merged.Words);
            }

            if (merged.Sentences != null && merged.Sentences.Count > 0)
            {
                if (!_playerProfile.SentencesProgressDict.TryGetValue(language, out var sentences) || sentences == null)
                {
                    sentences = new ProgressData<SentenceQuestLog>();
                    _playerProfile.SentencesProgressDict[language] = sentences;
                }

                BackendDataProvider.UpsertSentences(sentences, merged.Sentences);
            }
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

            LogUnit logUnit = new LogUnit(UtcTimeUtil.TruncateToMillis(DateTime.UtcNow), isCorrect, needIncrement);
            _playerProfile.VocabularyProgress.SetTime(logUnit.UtcTime);
            questLog.SetTime(logUnit.UtcTime);
            questLog.AddLog(logUnit);
            _changedVocabularyKeys.Add(key);
            _isVocabularyChanged = true;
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

            LogUnit logUnit = new LogUnit(UtcTimeUtil.TruncateToMillis(DateTime.UtcNow), isCorrect, needIncrement);
            _playerProfile.SentencesProgress.SetTime(logUnit.UtcTime);
            questLog.SetTime(logUnit.UtcTime);
            questLog.AddLog(logUnit);
            _changedSentenceKeys.Add(key);
            _isSentencesChanged = true;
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
