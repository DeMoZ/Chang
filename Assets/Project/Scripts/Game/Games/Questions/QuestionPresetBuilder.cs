using System.Collections.Generic;
using System.Linq;
using Chang.Core;
using Chang.Services;
using KruChaang.Games;
using Zenject;

namespace Chang.Games
{
    public class QuestionPresetBuilder
    {
        private readonly RepetitionService _repetitionService;
        private readonly RepetitionLessonBuilder _lessonBuilder;
        private readonly SentenceQuestionPreparer _sentenceQuestionPreparer;
        private readonly GameBus _gameBus;

        [Inject]
        public QuestionPresetBuilder(RepetitionService repetitionService, RepetitionLessonBuilder lessonBuilder,
            SentenceQuestionPreparer sentenceQuestionPreparer, GameBus gameBus)
        {
            _repetitionService = repetitionService;
            _lessonBuilder = lessonBuilder;
            _sentenceQuestionPreparer = sentenceQuestionPreparer;
            _gameBus = gameBus;
        }

        public bool TryBuild(QuestionPreset preset, string excludeKey, out IQuestion question, out string key)
        {
            question = null;
            key = null;

            List<RepetitionCandidate> candidates = preset.Kind == QuestionKind.SelectWord
                ? _repetitionService.GetVocabularyRepetition()
                : _repetitionService.GetSentencesRepetition(null, preset.WordsToPlace);

            if (candidates.Count == 0)
            {
                return false;
            }

            RepetitionCandidate candidate = candidates.FirstOrDefault(c => c.Key != excludeKey);
            if (candidate.Key == null)
            {
                candidate = candidates[0];
            }

            question = _lessonBuilder.Build(new List<RepetitionCandidate> { candidate }).Questions[0];
            key = candidate.Key;

            if (question is QuestSelectWord selectWord)
            {
                PrepareSelectWord(selectWord, preset);
            }
            else if (question is SentenceSelectWords sentence)
            {
                sentence.HiddenWordsCount = preset.WordsToPlace;
                sentence.ExtraMixWordsCount = preset.ExtraWords;
                _sentenceQuestionPreparer.Prepare(sentence);
            }

            return true;
        }

        private void PrepareSelectWord(QuestSelectWord question, QuestionPreset preset)
        {
            List<string> mixKeys = question.WordsKeys.ToList();
            mixKeys.Shuffle();
            question.WordsKeys = mixKeys.Take(preset.Options - 1).ToHashSet();

            _gameBus.Words[question.Key].SetShowPhonetics(preset.ShowTransliteration);
            foreach (string mixKey in question.WordsKeys)
            {
                _gameBus.Words[mixKey].SetShowPhonetics(preset.ShowTransliteration);
            }
        }
    }
}
