using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Chang.Core;
using Chang.FSM;
using Chang.Resources;
using Chang.Services;
using Cysharp.Threading.Tasks;
using KruChaang.Games;
using Popup;
using Project.Services.PagesContentProvider;
using UnityEngine;

namespace Chang.Games
{
    public class QuestionSession : IQuestionSession
    {
        private sealed class Prepared
        {
            public IQuestion Question;
            public string Key;
            public PagesContentProvider Provider;
        }

        private readonly QuestionPreset _preset;
        private readonly RectTransform _area;
        private readonly QuestionPanelView _view;
        private readonly QuestionPresetBuilder _builder;
        private readonly GameBus _bus;
        private readonly ProfileService _profileService;
        private readonly PagesSoundController _soundController;
        private readonly IResourcesManager _assetManager;
        private readonly WordPathHelper _wordPathHelper;
        private readonly PopupManager _popupManager;
        private readonly float _correctFeedbackSeconds;

        private readonly BlurSnapshot _blur = new();
        private CancellationTokenSource _cts;
        private CancellationTokenSource _soundCts;
        private PagesContentProvider _provider;
        private UniTask<Prepared>? _nextTask;
        private IQuestion _question;
        private string _questionKey;
        private bool _isChecked;
        private string _listenedClipName;

        private Word _correctWord;
        private List<Word> _options;
        private int _selectedIndex;

        private QuestSentenceSelectWordData _sentenceData;
        private SentenceSelectWords _sentenceQuestion;

        public event Action<AnswerResult> Answered;
        public event Action Closed;

        public bool IsOpen { get; private set; }

        public QuestionSession(QuestionPreset preset, RectTransform area, QuestionPanelView view,
            QuestionPresetBuilder builder, GameBus bus, ProfileService profileService,
            PagesSoundController soundController, IResourcesManager assetManager, WordPathHelper wordPathHelper,
            PopupManager popupManager, float correctFeedbackSeconds)
        {
            _preset = preset;
            _area = area;
            _view = view;
            _builder = builder;
            _bus = bus;
            _profileService = profileService;
            _soundController = soundController;
            _assetManager = assetManager;
            _wordPathHelper = wordPathHelper;
            _popupManager = popupManager;
            _correctFeedbackSeconds = correctFeedbackSeconds;
        }

        public void Start()
        {
            IsOpen = true;
            _cts = new CancellationTokenSource();

            _view.CheckClicked += OnCheck;
            _view.ContinueClicked += OnContinue;
            _view.CloseClicked += Close;
            _view.PlayClicked += OnPlayClicked;

            _view.Place(_area);
            _view.SetLabels(Localize("Question.Loading", "Loading..."), Localize("Lesson.Check", "Check"),
                Localize("Lesson.Continue", "Continue"));
            _view.ShowLoading();
            _view.Show();
            StartAsync(_cts.Token).Forget();
        }

        public void Close()
        {
            if (!IsOpen)
            {
                return;
            }

            IsOpen = false;
            _view.CheckClicked -= OnCheck;
            _view.ContinueClicked -= OnContinue;
            _view.CloseClicked -= Close;
            _view.PlayClicked -= OnPlayClicked;

            _cts.Cancel();
            _cts.Dispose();
            if (_nextTask.HasValue)
            {
                DisposePreparedAsync(_nextTask.Value).Forget();
                _nextTask = null;
            }

            StopSentenceSound();
            UnregisterWordSound();
            _provider?.Dispose();
            _provider = null;
            _blur.Release();
            _view.Hide();

            Closed?.Invoke();
        }

        private async UniTaskVoid StartAsync(CancellationToken ct)
        {
            _view.SetVisible(false);
            await CaptureBlurAsync(ct);
            _view.SetVisible(true);

            Prepared first = await PrepareAsync(null, ct);
            if (first == null)
            {
                Close();
                return;
            }

            Present(first);
        }

        private async UniTask CaptureBlurAsync(CancellationToken ct)
        {
            if (await _blur.CaptureAsync(_area, ct))
            {
                _view.ShowBackdrop(_blur.Texture, _blur.UvRect);
            }
            else
            {
                _view.ShowScrimOnly();
            }
        }

        private async UniTask<Prepared> PrepareAsync(string excludeKey, CancellationToken ct)
        {
            if (!_builder.TryBuild(_preset, excludeKey, out IQuestion question, out string key))
            {
                return null;
            }

            PagesContentProvider provider = new(_assetManager, _wordPathHelper, _popupManager);

            try
            {
                List<Word> words = question.GetWordsKeys.Select(wordKey => _bus.Words[wordKey]).ToList();
                await provider.PreloadWordsContentAsync(words, _profileService.ProfileData.NativeLanguage, null, ct);
            }
            catch
            {
                provider.Dispose();
                throw;
            }

            return new Prepared { Question = question, Key = key, Provider = provider };
        }

        private async UniTask ReplaceQuestionAsync(Prepared prepared, CancellationToken ct)
        {
            try
            {
                _view.SetVisible(false);
                await CaptureBlurAsync(ct);
            }
            catch (OperationCanceledException)
            {
                prepared.Provider.Dispose();
                throw;
            }

            Present(prepared);
            _view.SetVisible(true);
        }

        private void Present(Prepared prepared)
        {
            StopSentenceSound();
            UnregisterWordSound();
            _provider?.Dispose();
            _provider = prepared.Provider;
            _question = prepared.Question;
            _questionKey = prepared.Key;
            _isChecked = false;
            _nextTask = null;
            _selectedIndex = -1;

            if (_question is QuestSelectWord selectWord)
            {
                PresentSelectWord(selectWord);
            }
            else
            {
                PresentSentence((SentenceSelectWords)_question);
            }
        }

        private void PresentSelectWord(QuestSelectWord question)
        {
            bool inTranslation = _preset.Prompt == PromptMode.Translation;
            _correctWord = _bus.Words[question.Key];
            _options = question.WordsKeys.Where(_bus.Words.ContainsKey).Select(key => _bus.Words[key]).ToList();
            _options.Add(_correctWord);
            _options.Shuffle();

            List<QuestionPanelView.OptionData> options = _options
                .Select(word => inTranslation
                    ? new QuestionPanelView.OptionData(word.LearnWord, word.Phonetics, word.IsShowPhonetics)
                    : new QuestionPanelView.OptionData(word.Translation, string.Empty, false))
                .ToList();

            _view.ShowSelectWord(GetKindText(),
                _preset.Prompt != PromptMode.SoundOnly,
                inTranslation ? _correctWord.Translation : _correctWord.LearnWord,
                _correctWord.Phonetics,
                !inTranslation && _correctWord.IsShowPhonetics,
                options,
                OnOptionChanged);

            PlayWordSound();
        }

        private void PresentSentence(SentenceSelectWords question)
        {
            _sentenceQuestion = question;
            _sentenceData = new QuestSentenceSelectWordData
            {
                CompareSequence = GetPhrases(question.CompareWordsKeys),
                DisplaySequence = GetPhrases(question.DisplayWordsKeys),
                MixWords = GetPhrases(question.MixWordsKeys)
            };

            _sentenceData.MixWords.Shuffle();
            _sentenceData.MixWords.ForEach(phrase => phrase.SetInteractable(true));

            _view.ShowSentence(GetKindText(),
                _preset.ShowTranslation ? question.Translation : string.Empty,
                _sentenceData.DisplaySequence,
                _sentenceData.MixWords,
                _preset.ShowTransliteration,
                OnChipChanged);

            PlaySentenceSound();
        }

        private List<SequencePhraseData> GetPhrases(List<string> keys)
        {
            List<SequencePhraseData> phrases = new();

            for (int i = 0; i < keys.Count; i++)
            {
                if (string.IsNullOrEmpty(keys[i]))
                {
                    phrases.Add(CreatePlaceholder(i));
                }
                else if (_bus.Words.TryGetValue(keys[i], out Word word))
                {
                    phrases.Add(new SequencePhraseData(word));
                }
            }

            return phrases;
        }

        private SequencePhraseData CreatePlaceholder(int index)
        {
            string replacedWord = index < _sentenceQuestion.CompareWordsKeys.Count
                                  && _bus.Words.TryGetValue(_sentenceQuestion.CompareWordsKeys[index], out Word replaced)
                ? replaced.LearnWord
                : null;

            SequencePhraseData placeholder = new(Word.CreateEmptyPlaceholder(replacedWord));
            placeholder.SetIsPlaceHolder(true);
            placeholder.SetInteractable(true);
            return placeholder;
        }

        private void OnOptionChanged(int index, bool isOn)
        {
            if (_isChecked)
            {
                return;
            }

            if (isOn)
            {
                _selectedIndex = index;
            }
            else if (_selectedIndex == index)
            {
                _selectedIndex = -1;
            }

            _view.SetCheckEnabled(_selectedIndex >= 0);
        }

        private void OnChipChanged(int displayIndex, int mixIndex)
        {
            if (_isChecked)
            {
                return;
            }

            List<SequencePhraseData> display = _sentenceData.DisplaySequence;
            List<SequencePhraseData> mix = _sentenceData.MixWords;

            if (displayIndex > -1)
            {
                if (!display[displayIndex].IsPlaceHolder)
                {
                    mix.Add(display[displayIndex]);
                    display[displayIndex] = CreatePlaceholder(displayIndex);
                }
                else
                {
                    display[displayIndex].SetHighlighted(!display[displayIndex].IsHighlighted);
                }
            }

            if (mixIndex > -1)
            {
                PlayClipOfWord(mix[mixIndex].Word);

                SequencePhraseData place = display.FirstOrDefault(phrase => phrase.IsHighlighted)
                                           ?? display.FirstOrDefault(phrase => phrase.IsPlaceHolder);
                if (place == null)
                {
                    return;
                }

                display[display.IndexOf(place)] = mix[mixIndex];
                mix.RemoveAt(mixIndex);
            }

            bool hasPlace = display.Any(phrase => phrase.IsPlaceHolder);
            mix.ForEach(phrase => phrase.SetInteractable(hasPlace));
            _view.UpdateSentence(display, mix);
            _view.SetCheckEnabled(!hasPlace);
        }

        private void OnCheck()
        {
            if (!IsOpen || _isChecked)
            {
                return;
            }

            _isChecked = true;
            _view.SetCheckEnabled(false);

            bool isCorrect;
            string answer;

            if (_question is QuestSelectWord)
            {
                isCorrect = _options[_selectedIndex].Key == _correctWord.Key;
                _profileService.AddVocabularyLog(_correctWord.WordKey, isCorrect, true);
                _view.MarkOptions(_options.IndexOf(_correctWord), _selectedIndex);
                answer = $"{_correctWord.LearnWord}\n{_correctWord.Translation}";
            }
            else
            {
                List<Word> compare = _sentenceData.CompareSequence.Select(phrase => phrase.Word).ToList();
                List<Word> display = _sentenceData.DisplaySequence.Select(phrase => phrase.Word).ToList();
                isCorrect = SentenceAnswerChecker.Check(compare, display, out List<WordResult> wrongWords);

                foreach (WordResult wrongWord in wrongWords)
                {
                    _profileService.AddVocabularyLog(wrongWord.Key, wrongWord.IsCorrect, true);
                }

                _profileService.AddSentenceLog(_questionKey, isCorrect, true);
                _view.LockSentence();
                answer = $"{string.Join(string.Empty, compare.Select(word => word.LearnWord))}\n{_sentenceQuestion.Translation}";
            }

            _profileService.SaveProgressAsync(CancellationToken.None).Forget();
            Answered?.Invoke(new AnswerResult(isCorrect, _preset.Kind));

            if (!IsOpen)
            {
                return;
            }

            _view.ShowFeedback(isCorrect,
                isCorrect ? Localize("Question.Correct", "Correct!") : Localize("Question.Wrong", "Wrong"),
                answer,
                !isCorrect);

            _nextTask = PrepareAsync(_questionKey, _cts.Token);

            if (isCorrect)
            {
                ShowNextAfterCorrectAsync(_cts.Token).Forget();
            }
        }

        private async UniTaskVoid ShowNextAfterCorrectAsync(CancellationToken ct)
        {
            UniTask delay = UniTask.Delay(TimeSpan.FromSeconds(_correctFeedbackSeconds), DelayType.UnscaledDeltaTime, cancellationToken: ct);
            Prepared next = await TakeNextAsync();

            try
            {
                await delay;
            }
            catch (OperationCanceledException)
            {
                next?.Provider.Dispose();
                throw;
            }

            await ShowNextAsync(next, ct);
        }

        private static async UniTaskVoid DisposePreparedAsync(UniTask<Prepared> task)
        {
            try
            {
                (await task)?.Provider.Dispose();
            }
            catch (OperationCanceledException)
            {
            }
        }

        private void OnContinue()
        {
            if (!IsOpen || !_nextTask.HasValue)
            {
                return;
            }

            ContinueAsync(_cts.Token).Forget();
        }

        private async UniTaskVoid ContinueAsync(CancellationToken ct)
        {
            Prepared next = await TakeNextAsync();
            await ShowNextAsync(next, ct);
        }

        private async UniTask<Prepared> TakeNextAsync()
        {
            UniTask<Prepared> task = _nextTask.Value;
            _nextTask = null;
            return await task;
        }

        private async UniTask ShowNextAsync(Prepared next, CancellationToken ct)
        {
            if (next == null)
            {
                Close();
                return;
            }

            await ReplaceQuestionAsync(next, ct);
        }

        private void OnPlayClicked()
        {
            if (_question is QuestSelectWord)
            {
                PlayWordSound();
            }
            else
            {
                PlaySentenceSound();
            }
        }

        private void PlayWordSound()
        {
            if (_preset.Prompt != PromptMode.Translation)
            {
                PlayClip(GetClip(_correctWord.WordKey));
                return;
            }

            string nativeKey = _wordPathHelper.GetNativeSoundKey(_correctWord.WordKey, _profileService.ProfileData.NativeLanguage);
            string path = _wordPathHelper.GetSoundPath(nativeKey);
            if (_assetManager.IsAssetExists(path))
            {
                PlayClip(_provider.GetCachedAsset<AudioClip>(path));
            }
        }

        private void PlayClipOfWord(Word word)
        {
            StopSentenceSound();
            PlayClip(GetClip(word.WordKey));
        }

        private AudioClip GetClip(string key)
        {
            return _provider.GetCachedAsset<AudioClip>(_wordPathHelper.GetSoundPath(key));
        }

        private void PlayClip(AudioClip clip)
        {
            if (!clip)
            {
                return;
            }

            if (_listenedClipName != clip.name)
            {
                UnregisterWordSound();
                _soundController.RegisterListener(clip.name, OnWordSoundState);
                _listenedClipName = clip.name;
            }

            _soundController.PlaySound(clip);
        }

        private void OnWordSoundState(bool isPlaying)
        {
            _view.SetSoundPlaying(isPlaying);
        }

        private void UnregisterWordSound()
        {
            if (_listenedClipName == null)
            {
                return;
            }

            _soundController.UnregisterListener(_listenedClipName, OnWordSoundState);
            _listenedClipName = null;
        }

        private void PlaySentenceSound()
        {
            bool wasPlaying = _soundCts != null;
            StopSentenceSound();

            if (wasPlaying)
            {
                return;
            }

            List<AudioClip> clips = _sentenceData.CompareSequence
                .Select(phrase => GetClip(phrase.Word.WordKey))
                .Where(clip => clip)
                .ToList();

            _soundCts = new CancellationTokenSource();
            PlaySentenceSoundAsync(clips, _soundCts.Token).Forget();
        }

        private async UniTaskVoid PlaySentenceSoundAsync(List<AudioClip> clips, CancellationToken ct)
        {
            _view.SetSoundPlaying(true);
            await _soundController.PlaySoundsAsync(clips, ct);

            if (ct.IsCancellationRequested)
            {
                return;
            }

            _soundCts.Dispose();
            _soundCts = null;
            _view.SetSoundPlaying(false);
        }

        private void StopSentenceSound()
        {
            if (_soundCts == null)
            {
                return;
            }

            _soundCts.Cancel();
            _soundCts.Dispose();
            _soundCts = null;
            _view.SetSoundPlaying(false);
        }

        private string GetKindText()
        {
            if (_preset.Kind == QuestionKind.BuildSentence)
            {
                return _preset.ShowTranslation
                    ? string.Format(Localize("Question.Kind.PlaceWords", "Place {0} words"), _preset.WordsToPlace)
                    : Localize("Question.Kind.ListenPlace", "Listen and place the words");
            }

            return _preset.Prompt switch
            {
                PromptMode.Translation => Localize("Question.Kind.FindThai", "Find the Thai word"),
                PromptMode.SoundOnly => Localize("Question.Kind.ListenChoose", "Listen and choose"),
                _ => Localize("Question.Kind.TranslateWord", "Translate the word")
            };
        }

        private static string Localize(string key, string fallback)
        {
            return LocalizationService.Localize(key, fallback);
        }
    }
}
