using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Chang.Core;
using Chang.FSM;

namespace Chang
{
    public static class SentenceTranslationHelper
    {
        private static readonly Regex PlaceholderRegex = new(@"\{\d+\}", RegexOptions.Compiled);

        public static string FormatThaiSentence(IEnumerable<Word> words)
        {
            if (words == null)
            {
                return string.Empty;
            }

            return string.Join("", words.Where(w => w != null).Select(w => w.LearnWord));
        }

        public static string FormatPhonetics(IEnumerable<Word> words)
        {
            if (words == null)
            {
                return string.Empty;
            }

            return string.Join(" ", words
                .Where(w => w != null && !string.IsNullOrWhiteSpace(w.Phonetics))
                .Select(w => w.Phonetics));
        }

        public static bool HasUnresolvedPlaceholder(string text)
        {
            return !string.IsNullOrEmpty(text) && PlaceholderRegex.IsMatch(text);
        }

        public static SentenceSelectWordStateResult CreateTranslationResult(
            string key,
            string thaiSentence,
            bool isCorrect,
            bool isHintUsed)
        {
            object[] info = { thaiSentence, isHintUsed, new List<WordResult>() };
            return new SentenceSelectWordStateResult(key, thaiSentence, isCorrect, isHintUsed, info);
        }

        public static List<SentenceTranslationOption> BuildTranslationOptions(
            SentenceSelectWords target,
            IReadOnlyList<SentenceSelectWords> lessonQuestions,
            IReadOnlyList<string> sameSectionSentenceKeys,
            IReadOnlyDictionary<string, Sentence> allSentences,
            IReadOnlyDictionary<string, Word> words,
            Func<Word, IReadOnlyList<string>> getSectionWordKeys,
            Func<Sentence, IReadOnlyDictionary<string, Word>, string> formatTranslation = null,
            int maxOptions = ProjectConstants.SENTENCE_TRANSLATION_OPTIONS_AMOUNT,
            int maxReplaceableDistractors = ProjectConstants.SENTENCE_TRANSLATION_MAX_REPLACEABLE_DISTRACTORS)
        {
            if (target == null || words == null)
            {
                return new List<SentenceTranslationOption>();
            }

            formatTranslation ??= (sentence, dict) => sentence.GetTranslation(dict);

            string correctText = !string.IsNullOrEmpty(target.Translation)
                ? target.Translation
                : target.Sentence != null ? formatTranslation(target.Sentence, words) : string.Empty;

            var options = new List<SentenceTranslationOption>();
            var seen = new HashSet<string>(StringComparer.Ordinal);

            if (!string.IsNullOrEmpty(correctText))
            {
                options.Add(new SentenceTranslationOption(correctText, true));
                seen.Add(correctText);
            }

            bool TryAddDistractor(string text)
            {
                if (options.Count >= maxOptions)
                {
                    return false;
                }

                if (string.IsNullOrWhiteSpace(text) || HasUnresolvedPlaceholder(text))
                {
                    return false;
                }

                if (!seen.Add(text))
                {
                    return false;
                }

                options.Add(new SentenceTranslationOption(text, false));
                return true;
            }

            AddReplaceableDistractors(target.Sentence, words, getSectionWordKeys, formatTranslation,
                maxReplaceableDistractors, TryAddDistractor);

            var lessonKeys = new HashSet<string>(StringComparer.Ordinal);
            if (lessonQuestions != null)
            {
                foreach (SentenceSelectWords q in lessonQuestions)
                {
                    if (q != null && !string.IsNullOrEmpty(q.Key))
                    {
                        lessonKeys.Add(q.Key);
                    }
                }

                if (options.Count < maxOptions)
                {
                    List<SentenceSelectWords> siblings = lessonQuestions
                        .Where(q => q != null && q != target && q.Key != target.Key)
                        .ToList();
                    siblings.Shuffle();

                    foreach (SentenceSelectWords sibling in siblings)
                    {
                        if (options.Count >= maxOptions)
                        {
                            break;
                        }

                        TryAddDistractor(sibling.Translation);
                    }
                }
            }

            var triedKeys = new HashSet<string>(lessonKeys, StringComparer.Ordinal);
            if (!string.IsNullOrEmpty(target.Key))
            {
                triedKeys.Add(target.Key);
            }

            if (options.Count < maxOptions && sameSectionSentenceKeys != null && allSentences != null)
            {
                List<Sentence> sectionCandidates = sameSectionSentenceKeys
                    .Where(key => !string.IsNullOrEmpty(key) && triedKeys.Add(key) && allSentences.ContainsKey(key))
                    .Select(key => allSentences[key])
                    .Where(s => s != null)
                    .ToList();
                sectionCandidates.Shuffle();

                foreach (Sentence candidate in sectionCandidates)
                {
                    if (options.Count >= maxOptions)
                    {
                        break;
                    }

                    TryAddSentenceDistractor(candidate, words, getSectionWordKeys, formatTranslation, TryAddDistractor);
                }
            }

            if (options.Count < maxOptions && allSentences != null)
            {
                List<Sentence> catalogCandidates = allSentences.Values
                    .Where(s => s != null && !string.IsNullOrEmpty(s.SentenceKey) && triedKeys.Add(s.SentenceKey))
                    .ToList();
                catalogCandidates.Shuffle();

                foreach (Sentence candidate in catalogCandidates)
                {
                    if (options.Count >= maxOptions)
                    {
                        break;
                    }

                    TryAddSentenceDistractor(candidate, words, getSectionWordKeys, formatTranslation, TryAddDistractor);
                }
            }

            return options;
        }

        private static void AddReplaceableDistractors(
            Sentence targetSentence,
            IReadOnlyDictionary<string, Word> words,
            Func<Word, IReadOnlyList<string>> getSectionWordKeys,
            Func<Sentence, IReadOnlyDictionary<string, Word>, string> formatTranslation,
            int maxReplaceableDistractors,
            Func<string, bool> tryAddDistractor)
        {
            if (maxReplaceableDistractors <= 0 || targetSentence?.SentenceWords == null || getSectionWordKeys == null)
            {
                return;
            }

            var slots = new List<(int index, List<string> alternatives)>();
            for (int i = 0; i < targetSentence.SentenceWords.Count; i++)
            {
                SentenceWord sw = targetSentence.SentenceWords[i];
                if (!sw.Modifiers.HasFlag(Modifier.Replaceable))
                {
                    continue;
                }

                if (!words.TryGetValue(sw.WordKey, out Word currentWord))
                {
                    continue;
                }

                IReadOnlyList<string> sectionKeys = getSectionWordKeys(currentWord);
                if (sectionKeys == null)
                {
                    continue;
                }

                List<string> alternatives = sectionKeys
                    .Where(k => !string.IsNullOrEmpty(k) && k != sw.WordKey && words.ContainsKey(k))
                    .Distinct(StringComparer.Ordinal)
                    .ToList();

                if (alternatives.Count > 0)
                {
                    alternatives.Shuffle();
                    slots.Add((i, alternatives));
                }
            }

            slots.Shuffle();
            int added = 0;

            foreach (var (index, alternatives) in slots)
            {
                foreach (string altKey in alternatives)
                {
                    if (added >= maxReplaceableDistractors)
                    {
                        return;
                    }

                    var variant = new Sentence(targetSentence);
                    variant.SentenceWords[index].WordKey = altKey;
                    string text = formatTranslation(variant, words);
                    if (tryAddDistractor(text))
                    {
                        added++;
                    }
                }
            }
        }

        private static void TryAddSentenceDistractor(
            Sentence candidate,
            IReadOnlyDictionary<string, Word> words,
            Func<Word, IReadOnlyList<string>> getSectionWordKeys,
            Func<Sentence, IReadOnlyDictionary<string, Word>, string> formatTranslation,
            Func<string, bool> tryAddDistractor)
        {
            Sentence resolved = ResolveSentenceForDistractor(candidate, words, getSectionWordKeys);
            if (resolved == null)
            {
                return;
            }

            string text = formatTranslation(resolved, words);
            tryAddDistractor(text);
        }

        public static Sentence ResolveSentenceForDistractor(
            Sentence source,
            IReadOnlyDictionary<string, Word> words,
            Func<Word, IReadOnlyList<string>> getSectionWordKeys)
        {
            if (source == null || words == null)
            {
                return null;
            }

            var clone = new Sentence(source);
            if (clone.SentenceWords == null)
            {
                return clone;
            }

            foreach (SentenceWord sw in clone.SentenceWords)
            {
                if (!sw.Modifiers.HasFlag(Modifier.Replaceable))
                {
                    continue;
                }

                if (!words.TryGetValue(sw.WordKey, out Word defaultWord))
                {
                    return null;
                }

                IReadOnlyList<string> sectionKeys = getSectionWordKeys?.Invoke(defaultWord);
                List<string> validKeys = sectionKeys?
                    .Where(k => !string.IsNullOrEmpty(k) && words.ContainsKey(k))
                    .Distinct(StringComparer.Ordinal)
                    .ToList();

                if (validKeys != null && validKeys.Count > 0)
                {
                    sw.WordKey = validKeys[UnityEngine.Random.Range(0, validKeys.Count)];
                }
            }

            return clone;
        }
    }
}
