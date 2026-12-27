using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Chang.Core;
using Chang.Profile;
using Chang.Services;
using Cysharp.Threading.Tasks;
using Zenject;
using Debug = DMZ.DebugSystem.DMZLogger;

namespace Chang
{
    /// <summary>
    /// Repetition screen: words and sentences log ordered by the last answer time, repetition buttons
    /// </summary>
    public class RepetitionController : IViewController
    {
        private const int ShowLogLimitAmount = 30;

        private readonly ProfileService _profileService;
        private readonly GameBus _gameBus;
        private readonly RepetitionView _view;
        private readonly RepetitionService _repetitionService;
        private readonly WordDetailSheetController _wordDetailSheetController;

        [Inject]
        public RepetitionController(
            ProfileService profileService,
            GameBus gameBus,
            RepetitionView view,
            RepetitionService repetitionService,
            WordDetailSheetController wordDetailSheetController)
        {
            _profileService = profileService;
            _gameBus = gameBus;
            _view = view;
            _repetitionService = repetitionService;
            _wordDetailSheetController = wordDetailSheetController;
        }

        public void Dispose()
        {
            _wordDetailSheetController.Close();
        }

        public void Init(Action onRepeatWordsClick, Action onRepeatSentencesClick, Action onRepeatMixedClick)
        {
            _view.Init(onRepeatWordsClick, onRepeatSentencesClick, onRepeatMixedClick, OnItemClick);
        }

        public async UniTask SetAsync(CancellationToken ct)
        {
            await UniTask.Yield(ct);

            List<RepetitionLogItem> items = _repetitionService.GetAllPlayed()
                .Select(candidate => candidate.Kind == RepetitionKind.Word
                    ? CreateWordItem(candidate.Key)
                    : CreateSentenceItem(candidate.Key))
                .OrderByDescending(item => item.UtcTime)
                .Take(ShowLogLimitAmount)
                .ToList();

            _view.Set(items);
            _view.SetSummary(_repetitionService.GetSummary());
            _view.SetInteractableRepeatButtons(
                _repetitionService.CanRepeatVocabulary(),
                _repetitionService.CanRepeatSentences(),
                _repetitionService.CanRepeatMixed());
        }

        public void SetViewActive(bool active)
        {
            if (!active)
            {
                _wordDetailSheetController.Close();
            }

            _view.gameObject.SetActive(active);
        }

        private RepetitionLogItem CreateWordItem(string key)
        {
            Word word = _gameBus.Words[key];
            VocabularyQuestLog log = _profileService.VocabularyProgress.Log[key];

            return new RepetitionLogItem(key, RepetitionKind.Word, word.LearnWord, word.Translation, log.Mark, log.Log.Count, log.UtcTime, log.SuccessSequence);
        }

        private RepetitionLogItem CreateSentenceItem(string key)
        {
            Sentence sentence = _gameBus.Sentences[key];
            SentenceQuestLog log = _profileService.SentencesProgress.Log[key];

            // the book sentence, not the player answer
            string learnSentence = string.Join("", sentence.SentenceWords.Select(word => _gameBus.Words[word.WordKey].LearnWord));

            return new RepetitionLogItem(key, RepetitionKind.Sentence, learnSentence, sentence.GetTranslation(_gameBus.Words), log.Mark, log.Log.Count, log.UtcTime, log.SuccessSequence);
        }

        private void OnItemClick(RepetitionLogItem item)
        {
            if (item.Kind == RepetitionKind.Word)
            {
                _wordDetailSheetController.OpenWord(item.Key);
            }
            else
            {
                _wordDetailSheetController.OpenSentence(item.Key);
            }
        }
    }
}
