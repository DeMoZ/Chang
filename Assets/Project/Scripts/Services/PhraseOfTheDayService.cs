using System;
using System.Collections.Generic;
using System.Linq;
using Chang.Core;
using Zenject;

namespace Chang.Services
{
    public struct PhraseOfTheDayData
    {
        public string SentenceKey;
        public string LearnText;
        public string Phonetics;
        public string Translation;
    }

    public class PhraseOfTheDayService
    {
        private static readonly DateTime Epoch = new(2026, 1, 1);

        private readonly GameBus _gameBus;
        private readonly ProfileService _profileService;

        [Inject]
        public PhraseOfTheDayService(GameBus gameBus, ProfileService profileService)
        {
            _gameBus = gameBus;
            _profileService = profileService;
        }

        public PhraseOfTheDayData? GetPhraseOfTheDay() => GetPhraseOfTheDay(DateTime.Now.Date);

        public PhraseOfTheDayData? GetPhraseOfTheDay(DateTime localDate)
        {
            return GetPhraseOfTheDay(
                _gameBus?.Sentences,
                _gameBus?.Words,
                _profileService?.LearnLanguage ?? Languages.Thai,
                _profileService?.ProfileData?.Gender ?? GenderType.No,
                localDate);
        }

        public static PhraseOfTheDayData? GetPhraseOfTheDay(
            IReadOnlyDictionary<string, Sentence> sentences,
            IReadOnlyDictionary<string, Word> words,
            Languages learnLanguage,
            GenderType gender,
            DateTime localDate)
        {
            if (sentences == null || words == null || sentences.Count == 0 || words.Count == 0)
            {
                return null;
            }

            List<Sentence> candidates = sentences.Values
                .Where(s => s != null
                            && s.SentenceWords != null
                            && s.SentenceWords.Count > 0
                            && s.SentenceWords.All(sw => sw != null && !string.IsNullOrEmpty(sw.WordKey) && words.ContainsKey(sw.WordKey)))
                .OrderBy(s => ComputeFnv1a(s.SentenceKey))
                .ThenBy(s => s.SentenceKey, StringComparer.Ordinal)
                .ToList();

            if (candidates.Count == 0)
            {
                return null;
            }

            int dayIndex = (localDate.Date - Epoch).Days;
            int index = ((dayIndex % candidates.Count) + candidates.Count) % candidates.Count;
            Sentence resolved = new(candidates[index]);

            if (learnLanguage == Languages.Thai)
            {
                foreach (SentenceWord sentenceWord in resolved.SentenceWords)
                {
                    if (sentenceWord.Modifiers.HasFlag(Modifier.Gender)
                        && SentenceGenderHelper.TryResolveWordKey(sentenceWord.WordKey, gender, out string resolvedKey)
                        && words.ContainsKey(resolvedKey))
                    {
                        sentenceWord.WordKey = resolvedKey;
                    }
                }
            }

            string learnText = string.Join("", resolved.SentenceWords.Select(sw => words[sw.WordKey].LearnWord));
            string phonetics = string.Join(" ", resolved.SentenceWords
                .Select(sw => words[sw.WordKey].Phonetics)
                .Where(p => !string.IsNullOrWhiteSpace(p)));
            string translation = resolved.GetTranslation(words);

            return new PhraseOfTheDayData
            {
                SentenceKey = resolved.SentenceKey,
                LearnText = learnText,
                Phonetics = phonetics,
                Translation = translation
            };
        }

        private static uint ComputeFnv1a(string value)
        {
            const uint offsetBasis = 2166136261u;
            const uint prime = 16777619u;
            uint hash = offsetBasis;
            if (string.IsNullOrEmpty(value))
            {
                return hash;
            }

            for (int i = 0; i < value.Length; i++)
            {
                hash ^= value[i];
                hash *= prime;
            }

            return hash;
        }
    }
}
