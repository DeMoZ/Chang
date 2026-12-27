using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Chang.Core;
using Chang.Profile;
using Chang.Resources;
using Chang.Services;
using Cysharp.Threading.Tasks;
using UnityEngine;
using Zenject;
using Debug = DMZ.DebugSystem.DMZLogger;

namespace Chang
{
    public class WordDetailSheetController : IDisposable
    {
        private readonly WordDetailSheetView _view;
        private readonly GameBus _gameBus;
        private readonly ProfileService _profileService;
        private readonly IResourcesManager _resourcesManager;
        private readonly WordPathHelper _wordPathHelper;
        private readonly PagesSoundController _pagesSoundController;

        private readonly List<IDisposableAsset> _loadedAssets = new();
        private CancellationTokenSource _openCts;
        private CancellationTokenSource _sentenceSoundCts;

        private AudioClip _normalClip;
        private AudioClip _slowClip;
        private List<AudioClip> _sentenceClips;
        private string _registeredSoundKey;
        private Action<bool> _soundListener;
        private bool _isSentencePlaying;

        [Inject]
        public WordDetailSheetController(
            WordDetailSheetView view,
            GameBus gameBus,
            ProfileService profileService,
            IResourcesManager resourcesManager,
            WordPathHelper wordPathHelper,
            PagesSoundController pagesSoundController)
        {
            _view = view;
            _gameBus = gameBus;
            _profileService = profileService;
            _resourcesManager = resourcesManager;
            _wordPathHelper = wordPathHelper;
            _pagesSoundController = pagesSoundController;
        }

        public void Dispose()
        {
            Close();
        }

        public void OpenWord(string wordKey)
        {
            Close();

            if (string.IsNullOrEmpty(wordKey) ||
                !_gameBus.Words.TryGetValue(wordKey, out Word word) ||
                !_profileService.VocabularyProgress.Log.TryGetValue(wordKey, out VocabularyQuestLog log))
            {
                Debug.LogWarning($"WordDetailSheetController.OpenWord: missing word or log for '{wordKey}'");
                return;
            }

            List<bool> outcomes = log.Log.Select(entry => entry.IsCorrect).ToList();
            _view.SetCallbacks(Close, OnPlayNormalWord, OnPlaySlowWord);
            _view.ShowContent(
                word.LearnWord,
                word.Phonetics,
                !string.IsNullOrEmpty(word.Phonetics),
                word.Translation,
                log.Mark,
                ProjectConstants.MARK_MAX,
                outcomes);

            string soundKey = string.IsNullOrEmpty(word.SoundKey) ? word.WordKey : word.SoundKey;
            string normalPath = _wordPathHelper.GetSoundPath(soundKey);
            string slowPath = _wordPathHelper.GetSlowSoundPath(word.WordKey);

            bool hasNormal = !string.IsNullOrEmpty(normalPath) && _resourcesManager.IsAssetExists(normalPath);
            bool hasSlow = !string.IsNullOrEmpty(slowPath) && _resourcesManager.IsAssetExists(slowPath);

            _view.SetAudioButtons(hasNormal, false, hasSlow, false);
            _view.gameObject.SetActive(true);

            if (!hasNormal && !hasSlow)
            {
                return;
            }

            _openCts = new CancellationTokenSource();
            LoadWordAudioAsync(word.Key, hasNormal ? normalPath : null, hasSlow ? slowPath : null, _openCts.Token).Forget();
        }

        public void OpenSentence(string sentenceKey)
        {
            Close();

            if (string.IsNullOrEmpty(sentenceKey) ||
                !_gameBus.Sentences.TryGetValue(sentenceKey, out Sentence sentence) ||
                !_profileService.SentencesProgress.Log.TryGetValue(sentenceKey, out SentenceQuestLog log))
            {
                Debug.LogWarning($"WordDetailSheetController.OpenSentence: missing sentence or log for '{sentenceKey}'");
                return;
            }

            string thaiText = string.Join("", sentence.SentenceWords
                .Where(w => _gameBus.Words.ContainsKey(w.WordKey))
                .Select(w => _gameBus.Words[w.WordKey].LearnWord));
            List<bool> outcomes = log.Log.Select(entry => entry.IsCorrect).ToList();

            _view.SetCallbacks(Close, OnToggleSentenceSound, null);
            _view.ShowContent(
                thaiText,
                string.Empty,
                false,
                sentence.GetTranslation(_gameBus.Words),
                log.Mark,
                ProjectConstants.MARK_MAX,
                outcomes);

            var orderedKeys = new List<string>();
            var uniquePaths = new Dictionary<string, string>();
            foreach (SentenceWord sentenceWord in sentence.SentenceWords)
            {
                orderedKeys.Add(sentenceWord.WordKey);
                if (uniquePaths.ContainsKey(sentenceWord.WordKey))
                {
                    continue;
                }

                if (!_gameBus.Words.TryGetValue(sentenceWord.WordKey, out Word word))
                {
                    continue;
                }

                string soundKey = string.IsNullOrEmpty(word.SoundKey) ? word.WordKey : word.SoundKey;
                string path = _wordPathHelper.GetSoundPath(soundKey);
                if (!string.IsNullOrEmpty(path) && _resourcesManager.IsAssetExists(path))
                {
                    uniquePaths[sentenceWord.WordKey] = path;
                }
            }

            _view.SetAudioButtons(uniquePaths.Count > 0, false, false, false);
            _view.gameObject.SetActive(true);

            if (uniquePaths.Count == 0)
            {
                return;
            }

            _openCts = new CancellationTokenSource();
            LoadSentenceAudioAsync(orderedKeys, uniquePaths, _openCts.Token).Forget();
        }

        public void Close()
        {
            CancelAndDispose(ref _openCts);
            CancelAndDispose(ref _sentenceSoundCts);
            _isSentencePlaying = false;

            _pagesSoundController.StopSound();

            if (_registeredSoundKey != null && _soundListener != null)
            {
                _pagesSoundController.UnregisterListener(_registeredSoundKey, _soundListener);
                _registeredSoundKey = null;
                _soundListener = null;
            }

            foreach (IDisposableAsset asset in _loadedAssets)
            {
                asset?.Dispose();
            }

            _loadedAssets.Clear();
            _normalClip = null;
            _slowClip = null;
            _sentenceClips = null;

            if (_view != null)
            {
                _view.ResetAudioButtons();
                _view.ClearCallbacks();
                if (_view.gameObject.activeSelf)
                {
                    _view.gameObject.SetActive(false);
                }
            }
        }

        private async UniTaskVoid LoadWordAudioAsync(string listenerKey, string normalPath, string slowPath, CancellationToken ct)
        {
            UniTask<DisposableAsset<AudioClip>> normalTask = normalPath != null
                ? LoadAudioSafeAsync(normalPath, ct)
                : UniTask.FromResult<DisposableAsset<AudioClip>>(null);
            UniTask<DisposableAsset<AudioClip>> slowTask = slowPath != null
                ? LoadAudioSafeAsync(slowPath, ct)
                : UniTask.FromResult<DisposableAsset<AudioClip>>(null);

            var (normalAsset, slowAsset) = await UniTask.WhenAll(normalTask, slowTask);

            if (ct.IsCancellationRequested)
            {
                normalAsset?.Dispose();
                slowAsset?.Dispose();
                return;
            }

            if (normalAsset?.Item != null)
            {
                _loadedAssets.Add(normalAsset);
                _normalClip = normalAsset.Item;
            }
            else
            {
                normalAsset?.Dispose();
            }

            if (slowAsset?.Item != null)
            {
                _loadedAssets.Add(slowAsset);
                _slowClip = slowAsset.Item;
            }
            else
            {
                slowAsset?.Dispose();
            }

            bool hasNormal = _normalClip != null;
            bool hasSlow = _slowClip != null;
            if (hasNormal || hasSlow)
            {
                _soundListener = OnWordSoundStateChanged;
                _registeredSoundKey = listenerKey;
                _pagesSoundController.RegisterListener(listenerKey, _soundListener);
            }

            _view.SetAudioButtons(hasNormal, hasNormal, hasSlow, hasSlow);
        }

        private async UniTaskVoid LoadSentenceAudioAsync(
            List<string> orderedKeys,
            Dictionary<string, string> uniquePaths,
            CancellationToken ct)
        {
            var keys = uniquePaths.Keys.ToList();
            var tasks = keys.Select(k => LoadAudioSafeAsync(uniquePaths[k], ct)).ToArray();
            DisposableAsset<AudioClip>[] results = await UniTask.WhenAll(tasks);

            if (ct.IsCancellationRequested)
            {
                foreach (DisposableAsset<AudioClip> asset in results)
                {
                    asset?.Dispose();
                }

                return;
            }

            var clipsByKey = new Dictionary<string, AudioClip>();
            for (int i = 0; i < keys.Count; i++)
            {
                DisposableAsset<AudioClip> asset = results[i];
                if (asset?.Item != null)
                {
                    _loadedAssets.Add(asset);
                    clipsByKey[keys[i]] = asset.Item;
                }
                else
                {
                    asset?.Dispose();
                }
            }

            _sentenceClips = new List<AudioClip>(orderedKeys.Count);
            foreach (string key in orderedKeys)
            {
                if (clipsByKey.TryGetValue(key, out AudioClip clip))
                {
                    _sentenceClips.Add(clip);
                }
            }

            bool hasAudio = _sentenceClips.Count > 0;
            _view.SetAudioButtons(hasAudio, hasAudio, false, false);
        }

        private async UniTask<DisposableAsset<AudioClip>> LoadAudioSafeAsync(string path, CancellationToken ct)
        {
            try
            {
                return await _resourcesManager.LoadAssetAsync<AudioClip>(path, ct);
            }
            catch (OperationCanceledException)
            {
                return null;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"WordDetailSheetController: failed to load audio '{path}': {e.Message}");
                return null;
            }
        }

        private void OnPlayNormalWord()
        {
            if (_normalClip != null)
            {
                _pagesSoundController.PlaySound(_normalClip);
            }
        }

        private void OnPlaySlowWord()
        {
            if (_slowClip != null)
            {
                _pagesSoundController.PlaySound(_slowClip);
            }
        }

        private void OnToggleSentenceSound()
        {
            if (_sentenceClips == null || _sentenceClips.Count == 0)
            {
                return;
            }

            if (_isSentencePlaying)
            {
                CancelAndDispose(ref _sentenceSoundCts);
                _pagesSoundController.StopSound();
                _isSentencePlaying = false;
                _view.SetSoundPlaying(false, false);
                return;
            }

            CancelAndDispose(ref _sentenceSoundCts);
            _sentenceSoundCts = new CancellationTokenSource();
            PlaySentenceSequenceAsync(_sentenceClips, _sentenceSoundCts.Token).Forget();
        }

        private async UniTaskVoid PlaySentenceSequenceAsync(List<AudioClip> clips, CancellationToken ct)
        {
            _isSentencePlaying = true;
            _view.SetSoundPlaying(false, true);

            try
            {
                await _pagesSoundController.PlaySoundsAsync(clips, ct);
            }
            finally
            {
                if (!ct.IsCancellationRequested)
                {
                    CancelAndDispose(ref _sentenceSoundCts);
                    _isSentencePlaying = false;
                    _view.SetSoundPlaying(false, false);
                }
            }
        }

        private void OnWordSoundStateChanged(bool isPlaying)
        {
            _view.SetActiveSoundPlaying(isPlaying);
        }

        private static void CancelAndDispose(ref CancellationTokenSource cts)
        {
            if (cts == null)
            {
                return;
            }

            cts.Cancel();
            cts.Dispose();
            cts = null;
        }
    }
}
