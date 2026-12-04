using System;
using System.Collections.Generic;
using System.Linq;
using Chang.Core;
using Chang.Games;
using Chang.Resources;
using Zenject;
using Debug = DMZ.DebugSystem.DMZLogger;

namespace Chang.Services
{
    public class SentenceQuestionPreparer
    {
        private const string EmptyWordKey = "";

        private readonly GameBus _gameBus;
        private readonly ProfileService _profileService;

        [Inject]
        public SentenceQuestionPreparer(GameBus gameBus, ProfileService profileService)
        {
            _gameBus = gameBus;
            _profileService = profileService;
        }

        public void Prepare(SentenceSelectWords sSelectWords)
        {
            if (!_gameBus.Sentences.TryGetValue(sSelectWords.Key, out Sentence sentence))
            {
                throw new Exception($"Sentence with key {sSelectWords.Key} not found in Bus.Sentences");
            }

            sSelectWords.Sentence = InitSentence(sentence);
            sSelectWords.CompareWordsKeys = sSelectWords.Sentence.SentenceWords.Select(word => word.WordKey).ToList();
            float sentenceMark = _profileService.GetSentencesMark(sentence.SentenceKey);

            sSelectWords.DisplayWordsKeys = new List<string>();
            sSelectWords.MixWordsKeys = new List<string>();
            bool forced = sSelectWords.HiddenWordsCount > 0;
            HashSet<int> hiddenPositions = forced
                ? PresetRules.SelectHiddenIndices(sSelectWords.Sentence.SentenceWords.Select(word => word.DisplayIndex).ToList(), sSelectWords.HiddenWordsCount).ToHashSet()
                : null;
            // words with display index within the sentence mark are hidden and go to the mix
            for (int i = 0; i < sSelectWords.Sentence.SentenceWords.Count; i++)
            {
                SentenceWord sWord = sSelectWords.Sentence.SentenceWords[i];
                if (forced ? hiddenPositions.Contains(i) : sWord.DisplayIndex <= sentenceMark)
                {
                    sSelectWords.DisplayWordsKeys.Add(EmptyWordKey);
                    sSelectWords.MixWordsKeys.Add(sWord.WordKey);
                }
                else
                {
                    sSelectWords.DisplayWordsKeys.Add(sWord.WordKey);
                }
            }

            if (forced)
            {
                AddExtraMixWords(sSelectWords);
            }
            else
            {
                AddAlternativeMixWords(sSelectWords, sentenceMark);
            }

            sSelectWords.SetTranslation(sSelectWords.Sentence.GetTranslation(_gameBus.Words));
        }

        private void AddExtraMixWords(SentenceSelectWords sSelectWords)
        {
            if (sSelectWords.ExtraMixWordsCount <= 0)
            {
                return;
            }

            HashSet<string> sentenceSpellings = sSelectWords.CompareWordsKeys.Select(key => _gameBus.Words[key].LearnWord).ToHashSet();
            HashSet<string> playedKeys = _profileService.VocabularyProgress.Log.Keys
                .Where(key => _gameBus.Words.ContainsKey(key) && !sSelectWords.CompareWordsKeys.Contains(key))
                .ToHashSet();

            HashSet<string> sectionKeys = new();
            foreach (string wordKey in sSelectWords.CompareWordsKeys)
            {
                string section = ElementsPaths.VocabularySectionKey(_profileService.ProfileData.LearnLanguage, _gameBus.Words[wordKey].Section);
                if (_gameBus.VocabularySections.TryGetValue(section, out VocabularySection vocabularySection))
                {
                    sectionKeys.UnionWith(vocabularySection.Lessons.SelectMany(lesson => lesson.Keys));
                }
            }

            List<string> sectionPlayed = playedKeys.Where(sectionKeys.Contains).ToList();
            List<string> otherPlayed = playedKeys.Where(key => !sectionKeys.Contains(key)).ToList();
            sectionPlayed.Shuffle();
            otherPlayed.Shuffle();

            int missingAmount = sSelectWords.ExtraMixWordsCount;
            foreach (string key in sectionPlayed.Concat(otherPlayed))
            {
                if (missingAmount <= 0)
                {
                    break;
                }

                if (!sentenceSpellings.Add(_gameBus.Words[key].LearnWord))
                {
                    continue;
                }

                sSelectWords.MixWordsKeys.Add(key);
                missingAmount--;
            }

            sSelectWords.MixWordsKeys.Shuffle();
        }

        /// <summary>
        /// fills the mix with not repeated alternative words, so the mix words amount is not less than the sentence mark
        /// </summary>
        private void AddAlternativeMixWords(SentenceSelectWords sSelectWords, float sentenceMark)
        {
            if (sentenceMark < ProjectConstants.SENTENCE_MIX_WORDS_FILL_MIN_MARK)
            {
                return;
            }

            int missingAmount = UnityEngine.Mathf.CeilToInt(sentenceMark) - sSelectWords.MixWordsKeys.Count;
            if (missingAmount <= 0)
            {
                return;
            }

            HashSet<string> usedKeys = new(sSelectWords.CompareWordsKeys.Concat(sSelectWords.MixWordsKeys));
            List<string> alternativeKeys = sSelectWords.Sentence.SentenceWords
                .Where(w => (w.Modifiers & (Modifier.Replaceable | Modifier.MixFiller)) != 0)
                .SelectMany(w => GetSectionWordKeys(_gameBus.Words[w.WordKey]))
                .Where(key => !usedKeys.Contains(key) && _gameBus.Words.ContainsKey(key))
                .Distinct()
                .ToList();

            alternativeKeys.Shuffle();
            sSelectWords.MixWordsKeys.AddRange(alternativeKeys.Take(missingAmount));
        }

        private List<string> GetSectionWordKeys(Word word)
        {
            string section = ElementsPaths.VocabularySectionKey(_profileService.ProfileData.LearnLanguage, word.Section);
            List<Lesson> sectionLessons = _gameBus.VocabularySections[section].Lessons;
            return Enumerable.ToHashSet(sectionLessons.SelectMany(lesson => lesson.Keys)).ToList();
        }

        private Sentence InitSentence(Sentence sentence)
        {
            Sentence result = new(sentence);

            foreach (SentenceWord sentenceWord in result.SentenceWords)
            {
                Debug.Log(
                    $"Sentence {sentence.SentenceKey} has word {sentenceWord.WordKey} with modifiers {sentenceWord.Modifiers}");

                if (!_gameBus.Words.ContainsKey(sentenceWord.WordKey))
                {
                    throw new Exception(
                        $"Sentence {sentence.SentenceKey} has word {sentenceWord.WordKey}, but the word is not in the _gameBus.Words");
                }

                if (sentenceWord.Modifiers == Modifier.None)
                {
                    continue;
                }

                if (sentenceWord.Modifiers.HasFlag(Modifier.Replaceable))
                {
                    SetReplaceableWord(sentenceWord);
                }

                if (sentenceWord.Modifiers.HasFlag(Modifier.Gender))
                {
                    SetGenderWord(sentenceWord);
                }
            }

            return result;

            void SetReplaceableWord(SentenceWord sentenceWord)
            {
                Debug.Log($"Sentence {sentence.SentenceKey} has word {sentenceWord.WordKey} with Replaceable modifier");
                List<string> wordKeys = GetSectionWordKeys(_gameBus.Words[sentenceWord.WordKey]);
                string randomWordKey = wordKeys[UnityEngine.Random.Range(0, wordKeys.Count)];
                sentenceWord.WordKey = randomWordKey;
            }

            void SetGenderWord(SentenceWord sentenceWord)
            {
                if (_profileService.LearnLanguage != Languages.Thai)
                {
                    Debug.LogError(
                        $"Sentence {sentence.SentenceKey} has word {sentenceWord.WordKey} with Gender modifier, but the language is not Thai");
                    return;
                }

                Debug.Log($"Sentence {sentence.SentenceKey} has word {sentenceWord.WordKey} with Gender modifier");

                /*  phom chan ka krap
                    Thai/Vocabulary/Gender/_Polite male_
                    Thai/Vocabulary/Gender/_Polite female_
                    Thai/Vocabulary/Gender/_Man I_
                    Thai/Vocabulary/Gender/_Woman I_
                 */
                switch (_profileService.ProfileData.Gender)
                {
                    case GenderType.No:
                    case GenderType.Female:
                        switch (sentenceWord.WordKey)
                        {
                            case "Thai/Vocabulary/Gender/_Polite male_":
                            case "Thai/Vocabulary/Gender/_Polite female_":
                                sentenceWord.WordKey = "Thai/Vocabulary/Gender/_Polite female_";
                                break;
                            case "Thai/Vocabulary/Gender/_Man I_":
                            case "Thai/Vocabulary/Gender/_Woman I_":
                                sentenceWord.WordKey = "Thai/Vocabulary/Gender/_Woman I_";
                                break;
                            default:
                                Debug.LogError(
                                    $"Sentence {sentence.SentenceKey} has word {sentenceWord.WordKey} with Gender modifier");
                                break;
                        }

                        break;
                    case GenderType.Male:
                        switch (sentenceWord.WordKey)
                        {
                            case "Thai/Vocabulary/Gender/_Polite male_":
                            case "Thai/Vocabulary/Gender/_Polite female_":
                                sentenceWord.WordKey = "Thai/Vocabulary/Gender/_Polite male_";
                                break;
                            case "Thai/Vocabulary/Gender/_Man I_":
                            case "Thai/Vocabulary/Gender/_Woman I_":
                                sentenceWord.WordKey = "Thai/Vocabulary/Gender/_Man I_";
                                break;
                            default:
                                Debug.LogError(
                                    $"Sentence {sentence.SentenceKey} has word {sentenceWord.WordKey} with Gender modifier");
                                break;
                        }

                        break;
                    default:
                        throw new ArgumentOutOfRangeException();
                }
            }
        }
    }
}
