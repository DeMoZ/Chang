using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Chang.Resources;
using Chang.Services;
using Chang.Core;
using Cysharp.Threading.Tasks;
using DMZ.FSM;
using Popup;
using Project.Services.PagesContentProvider;
using Zenject;
using Debug = DMZ.DebugSystem.DMZLogger;

namespace Chang.FSM
{
    public class PagesState : ResultStateBase<StateType, GameBus>, IDisposable
    {
        public override StateType Type => StateType.PlayPages;

        [Inject] private readonly GameOverlayController _gameOverlayController;
        [Inject] private readonly ProfileService _profileService;
        [Inject] private readonly ScreenManager _screenManager;
        [Inject] private readonly IResourcesManager _assetManager;
        [Inject] private readonly WordPathHelper _wordPathHelper;
        [Inject] private readonly DiContainer _diContainer;
        [Inject] private readonly PopupManager _popupManager;
        [Inject] private readonly SentenceQuestionPreparer _sentenceQuestionPreparer;

        private PagesBus _pagesBus;
        private PagesFSM _pagesFsm;
        private IPagesContentProvider _pagesContentProvider;
        private CancellationTokenSource _cts;

        /// <summary>
        /// Lesson questions answered correctly: the top bar progress. Demonstrations and the generated match words are not lesson questions
        /// </summary>
        private readonly HashSet<IQuestion> _doneQuestions = new();

        public PagesState(GameBus gameBus, Action<StateType> onStateResult) : base(gameBus, onStateResult)
        {
        }

        public void Dispose()
        {
            _cts?.Cancel();
            _cts?.Dispose();

            _pagesFsm.Dispose();
            _pagesBus.Dispose();
        }

        public override void Enter()
        {
            base.Enter();

            _cts = new CancellationTokenSource();
            _pagesContentProvider =
                new PagesContentProvider(_assetManager, _wordPathHelper, _popupManager);
            EnterAsync(_cts.Token).Forget();
        }

        private async UniTask EnterAsync(CancellationToken ct)
        {
            var loadingModel = new LoadingUiModel(LoadingElements.Background | LoadingElements.Bar |
                                                  LoadingElements.Percent | LoadingElements.Bytes);
            var loadingUiController = _popupManager.ShowLoadingUi(loadingModel);
            loadingUiController.SetPercents(0);

            await PreloadContentAsync(loadingUiController.SetProgress, ct);

            _screenManager.SetActivePagesContainer(true);

            _gameOverlayController.OnCheck += OnCheck;
            _gameOverlayController.OnContinue += OnContinue;
            _gameOverlayController.OnReturnFromGame += ExitToLobby;
            _gameOverlayController.OnHint += OnHint;

            _gameOverlayController.EnableReturnButton(true);
            _gameOverlayController.EnableHintButton(true);
            _doneQuestions.Clear();
            _gameOverlayController.SetLessonProgress(0);

            _pagesBus = new PagesBus
            {
                Lesson = Bus.Lesson,
                GameType = Bus.GameType,
                Words = Bus.Words,
            };

            _pagesFsm = new PagesFSM(_diContainer, _pagesBus, _pagesContentProvider);
            _pagesFsm.Initialize();

            loadingUiController.SetPercents(1);
            _popupManager.DisposePopup(loadingUiController);

            OnContinueAsync(ct).Forget();
        }

        public override void Exit()
        {
            base.Exit();

            Dispose();
            _pagesContentProvider.Dispose();
            _screenManager.SetActivePagesContainer(false);
            _gameOverlayController.OnCheck -= OnCheck;
            _gameOverlayController.OnContinue -= OnContinue;
            _gameOverlayController.OnReturnFromGame -= ExitToLobby;
            _gameOverlayController.OnHint -= OnHint;
            _gameOverlayController.EnableHintButton(false);
            _gameOverlayController.OnExitToLobby();
        }

        private async UniTask PreloadContentAsync(Action<float, float> progress, CancellationToken ct)
        {
            IEnumerable<IQuestion> wQuests = Bus.Lesson.Questions.Where(q => IsWordQuest(q.Type));
            IEnumerable<IQuestion> sQuests = Bus.Lesson.Questions.Where(q => IsSentenceQuest(q.Type));

            HashSet<string> wWKeys = Enumerable.ToHashSet(wQuests.Select(q => q.GetWordsKeys)
                .SelectMany(hashSet => hashSet));

            if (sQuests.Any())
            {
                foreach (IQuestion sQuest in sQuests)
                {
                    _sentenceQuestionPreparer.Prepare((SentenceSelectWords)sQuest);
                }
            }

            HashSet<string> sWordKeys = Enumerable.ToHashSet(sQuests.Select(q => q.GetWordsKeys)
                .SelectMany(hashSet => hashSet));

            // sentence words are shown and played as separate words, so preload them together with the words quests
            List<Word> words = wWKeys.Union(sWordKeys).Select(key => Bus.Words[key]).ToList();
            await _pagesContentProvider.PreloadWordsContentAsync(words, _profileService.ProfileData.NativeLanguage, progress, ct);
        }

        private bool IsWordQuest(ChangTypes argType)
        {
            return argType == ChangTypes.DemonstrationWord || argType == ChangTypes.SelectWord ||
                   argType == ChangTypes.MatchWords;
        }

        private bool IsSentenceQuest(ChangTypes argType)
        {
            return argType == ChangTypes.SentenceSelectWords;
        }

        private void ExitToLobby()
        {
            OnStateResult.Invoke(StateType.Lobby);
        }

        private void OnHint()
        {
            Debug.Log($"{nameof(OnHint)}");
            _pagesBus.OnHintUsed.Value = true;
        }

        private void OnCheck()
        {
            OnCheckAsync(_cts.Token).Forget();
        }

        private async UniTaskVoid OnCheckAsync(CancellationToken ct)
        {
            // get current state result, may be show the hint.... (as hint I will show the correct answer)
            Debug.Log($"{nameof(OnCheck)}");
            await UniTask.Yield(ct);

            switch (_pagesFsm.CurrentStateType)
            {
                case ChangTypes.DemonstrationWord:
                case ChangTypes.SelectWord:
                    OnCheckSelectWordAsync(ct).Forget();
                    break;
                case ChangTypes.MatchWords:
                    OnCheckMatchWordsAsync(ct).Forget();
                    break;
                case ChangTypes.SentenceSelectWords:
                    OnCheckSentenceSelectWordsAsync(ct).Forget();
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }

        private async UniTaskVoid OnCheckSelectWordAsync(CancellationToken ct)
        {
            Debug.Log($"{nameof(OnCheckSelectWordAsync)}");

            var isCorrect = _pagesBus.QuestionResult.IsCorrect;
            var isCorrectColor = isCorrect ? "Yellow" : "Red";
            Debug.Log(
                $"The answer is <color={isCorrectColor}>{isCorrect}</color>; {_pagesBus.QuestionResult.Presentation}");
            var needIncrement = !_pagesBus.QuestionResult.IsHintUsed;
            _profileService.AddVocabularyLog(_pagesBus.QuestionResult.Key, isCorrect, needIncrement);

            if (!isCorrect)
            {
                _pagesBus.Lesson.EnqueueCurrentQuestion();
            }

            UpdateLessonProgress(isCorrect);

            var info = new ContinueButtonInfo();
            info.IsCorrect = isCorrect;
            Word word = _pagesBus.Words[_pagesBus.QuestionResult.Key];
            info.InfoText = $"{word.LearnWord}\n{word.Translation}";

            AddWordToLessonLog(_pagesBus.QuestionResult);

            _gameOverlayController.SetContinueButtonInfo(info);
            _gameOverlayController.EnableContinueButton(true);
            await _profileService.SaveProgressAsync(ct);
        }

        private async UniTaskVoid OnCheckMatchWordsAsync(CancellationToken ct)
        {
            Debug.Log($"{nameof(OnCheckMatchWordsAsync)}");

            MatchWordsResult stateResult = _pagesBus.QuestionResult as MatchWordsResult;
            if (stateResult == null)
            {
                throw new NullReferenceException($"{nameof(MatchWordsResult)} is null");
            }

            foreach (WordResult result in stateResult.WordResults)
            {
                _profileService.AddVocabularyLog(result.Key, result.IsCorrect, false);
                AddWordToLessonLog(result);
            }

            await _profileService.SaveProgressAsync(ct);
            OnContinueAsync(ct).Forget();
        }

        private async UniTaskVoid OnCheckSentenceSelectWordsAsync(CancellationToken ct)
        {
            Debug.Log($"{nameof(OnCheckSentenceSelectWordsAsync)}");

            var isCorrect = _pagesBus.QuestionResult.IsCorrect;
            var isCorrectColor = isCorrect ? "Yellow" : "Red";
            var answer = string.Join(" / ", _pagesBus.QuestionResult.Presentation);
            Debug.Log($"The answer is <color={isCorrectColor}>{isCorrect}</color>; {answer}");

            SentenceSelectWordStateResult stateResult = _pagesBus.QuestionResult as SentenceSelectWordStateResult;
            if (stateResult == null)
            {
                throw new NullReferenceException($"{nameof(MatchWordsResult)} is null");
            }

            bool needIncrement = !_pagesBus.QuestionResult.IsHintUsed;

            if (stateResult.Info[2] is List<WordResult> vocabularyResults)
            {
                foreach (WordResult vocabularyResult in vocabularyResults)
                {
                    _profileService.AddVocabularyLog(vocabularyResult.Key, vocabularyResult.IsCorrect, needIncrement);
                    AddWordToLessonLog(vocabularyResult);
                }
            }

            _profileService.AddSentenceLog(stateResult.Key, stateResult.IsCorrect, needIncrement);

            if (!isCorrect)
            {
                _pagesBus.Lesson.EnqueueCurrentQuestion();
            }

            UpdateLessonProgress(isCorrect);

            ContinueButtonInfo info = new()
            {
                IsCorrect = isCorrect,
                InfoText = _pagesBus.QuestionResult.Presentation
            };

            AddSentenceToLessonLog(stateResult);

            _gameOverlayController.SetContinueButtonInfo(info);
            _gameOverlayController.EnableContinueButton(true);
            await _profileService.SaveProgressAsync(ct);
        }

        private void UpdateLessonProgress(bool isCorrect)
        {
            Lesson lesson = _pagesBus.Lesson;
            if (!isCorrect || !lesson.Questions.Contains(lesson.CurrentQuestion))
            {
                return;
            }

            _doneQuestions.Add(lesson.CurrentQuestion);
            _gameOverlayController.SetLessonProgress((float)_doneQuestions.Count / lesson.Questions.Count);
        }

        /// <summary>
        /// Call after the profile log is added: the mark is captured after the answer
        /// </summary>
        private void AddWordToLessonLog(IQuestionResult result)
        {
            Word word = _pagesBus.Words[result.Key];
            int mark = _profileService.GetVocabularyMark(result.Key);
            _pagesBus.LessonLog.Add(new ResultItem(result.Key, false, result.Presentation, word.Translation, mark, result.IsCorrect));
        }

        /// <summary>
        /// Call after the profile log is added: the mark is captured after the answer
        /// </summary>
        private void AddSentenceToLessonLog(IQuestionResult result)
        {
            Sentence sentence = Bus.Sentences[result.Key];
            int mark = (int)_profileService.GetSentencesMark(result.Key);
            _pagesBus.LessonLog.Add(new ResultItem(result.Key, true, result.Presentation, sentence.GetTranslation(Bus.Words), mark, result.IsCorrect));
        }

        private void OnContinue()
        {
            OnContinueAsync(_cts.Token).Forget();
        }

        private async UniTaskVoid OnContinueAsync(CancellationToken ct)
        {
            await UniTask.Yield(ct);

            if (_pagesFsm.CurrentStateType == ChangTypes.Result)
            {
                ExitToLobby();
                return;
            }

            Lesson lesson = _pagesBus.Lesson;

            // Add generated match words quest at the end of the lesson
            if (lesson.QuestionQueue.Count == 0)
            {
                if (TryGenerateQuestMatchWordsData(lesson, out var matchWordsQuest))
                {
                    // queue only, lesson.Questions keeps the lesson's own questions (marks, replay init)
                    lesson.InsertNextQuest(matchWordsQuest);
                    lesson.IsGeneratedMathWordsQuestPlayed = true;
                }
            }

            // If the lesson has finished
            if (lesson.QuestionQueue.Count == 0)
            {
                _gameOverlayController.SetLessonProgress(1);
                SwitchState(ChangTypes.Result);
                return;
            }

            IQuestion nextQuestion = lesson.PeekNextQuestion();
            ChangTypes nextQuestionType = nextQuestion.Type;

            // If demonstration word is required
            if (nextQuestion.Type != ChangTypes.DemonstrationWord)
            {
                HashSet<string> keys = nextQuestion.GetNeedDemonstrationKeys;

                foreach (string key in keys)
                {
                    if (IsNeedDemonstration(key))
                    {
                        var demonstration = new QuestSelectWord
                        {
                            Key = key
                        };
                        lesson.InsertNextQuest(demonstration);
                        nextQuestionType = ChangTypes.DemonstrationWord;
                        break;
                    }
                }
            }

            lesson.DequeueAndSetSipmlQuestion();
            SwitchState(nextQuestionType);
        }

        private void SwitchState(ChangTypes questionType)
        {
            _pagesFsm.SwitchState(questionType);
            _pagesBus.OnHintUsed.SetSilent(false);
        }

        private bool TryGenerateQuestMatchWordsData(Lesson lesson, out QuestMatchWords questMatchWords)
        {
            questMatchWords = new QuestMatchWords();
            HashSet<string> matchWords = new();

            if (lesson.IsGeneratedMathWordsQuestPlayed)
            {
                return false;
            }

            // sentence keys are not words, match the words that were picked from the sentences mix instead.
            // a repetition lesson may have both words and sentences
            IEnumerable<string> wordKeys = lesson.Questions.OfType<QuestSelectWord>().Select(quest => quest.Key)
                .Concat(lesson.Questions.OfType<SentenceSelectWords>().SelectMany(quest => quest.SelectWordsKeys));

            matchWords.UnionWith(wordKeys.Where(key => _pagesBus.Words.ContainsKey(key)));

            if (matchWords.Count < 2)
            {
                string lessonPath = string.Join("/",
                    new List<string> { lesson.Language.ToString(), "Vocabulary", lesson.Section });
                Debug.LogWarning(
                    $"matchWords not generated for lesson : {lessonPath}, count select words {matchWords.Count}");
                return false;
            }

            matchWords = _pagesBus.GameType == GameType.Learn
                ? Enumerable.ToHashSet(matchWords.Take(ProjectConstants.MAX_WORDS_IN_LEARN_MATCH_WORD_PAGE))
                : Enumerable.ToHashSet(matchWords.Take(ProjectConstants.MAX_WORDS_IN_REPEAT_MATCHT_WORDS_PAGE));

            matchWords.Shuffle();
            questMatchWords.MatchWordsKeys = matchWords;

            return true;
        }

        private bool IsNeedDemonstration(string key)
        {
            bool logExists = _profileService.TryGetVocabularyLog(key, out var questLog);

            if (!logExists)
            {
                Debug.Log($"Demonstration required. No log for: {key}");
                return true;
            }

            bool isSmallMark = questLog.Mark < 1;

            if (isSmallMark)
            {
                Debug.Log($"Demonstration required. Mark: {questLog.Mark} for: {key}");
            }

            return isSmallMark;
        }
    }
}