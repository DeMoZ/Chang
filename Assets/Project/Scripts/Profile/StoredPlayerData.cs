using System;
using System.Collections.Generic;
using System.Linq;

namespace Chang.Profile
{
    /// <summary>
    /// All the stored data of a player: the profile and the progress of every language that has it
    /// </summary>
    public class StoredPlayerData
    {
        /// <summary>null if there is no stored profile</summary>
        public ProfileData Profile { get; set; }
        public Dictionary<Languages, ProgressData<VocabularyQuestLog>> Vocabulary { get; set; } = new();
        public Dictionary<Languages, ProgressData<SentenceQuestLog>> Sentences { get; set; } = new();

        public bool IsEmpty => Profile == null && Vocabulary.Count == 0 && Sentences.Count == 0;
    }

    /// <summary>
    /// The data of a guest who signed in to an existing account, kept locally until it is merged into the account
    /// </summary>
    public class PendingGuestData
    {
        public string GuestPlayerId { get; set; }
        public StoredPlayerData Data { get; set; }
    }

    public class PendingSyncKeys
    {
        public Dictionary<Languages, HashSet<string>> Vocabulary { get; set; } = new();
        public Dictionary<Languages, HashSet<string>> Sentences { get; set; } = new();

        public bool IsEmpty => !Vocabulary.Values.Any(keys => keys != null && keys.Count > 0)
                               && !Sentences.Values.Any(keys => keys != null && keys.Count > 0);

        public void MarkVocabulary(Languages language, string key) => Mark(Vocabulary, language, key);

        public void MarkSentence(Languages language, string key) => Mark(Sentences, language, key);

        public IReadOnlyCollection<string> GetVocabulary(Languages language) => Get(Vocabulary, language);

        public IReadOnlyCollection<string> GetSentences(Languages language) => Get(Sentences, language);

        public bool HasPending(Languages language) =>
            (Vocabulary.TryGetValue(language, out var words) && words != null && words.Count > 0)
            || (Sentences.TryGetValue(language, out var sentences) && sentences != null && sentences.Count > 0);

        public void ClearKeys(Languages language, IEnumerable<string> vocabularyKeys, IEnumerable<string> sentenceKeys)
        {
            ClearBucket(Vocabulary, language, vocabularyKeys);
            ClearBucket(Sentences, language, sentenceKeys);
        }

        public void Clear()
        {
            Vocabulary.Clear();
            Sentences.Clear();
        }

        private static void Mark(Dictionary<Languages, HashSet<string>> target, Languages language, string key)
        {
            if (string.IsNullOrEmpty(key))
            {
                return;
            }

            if (!target.TryGetValue(language, out var keys) || keys == null)
            {
                keys = new HashSet<string>(StringComparer.Ordinal);
                target[language] = keys;
            }

            keys.Add(key);
        }

        private static IReadOnlyCollection<string> Get(Dictionary<Languages, HashSet<string>> source, Languages language)
        {
            return source.TryGetValue(language, out var keys) && keys != null
                ? keys.ToArray()
                : Array.Empty<string>();
        }

        private static void ClearBucket(Dictionary<Languages, HashSet<string>> target, Languages language, IEnumerable<string> keysToRemove)
        {
            if (keysToRemove == null || !target.TryGetValue(language, out var keys) || keys == null)
            {
                return;
            }

            foreach (string key in keysToRemove)
            {
                keys.Remove(key);
            }

            if (keys.Count == 0)
            {
                target.Remove(language);
            }
        }
    }
}
