using System.Collections.Generic;
using KruChaang.Games;

namespace Chang.Games
{
    public static class PresetRules
    {
        public const int MinOptions = 2;
        public const int MaxOptions = 6;
        public const int MinWordsToPlace = 1;
        public const int MaxWordsToPlace = 4;
        public const int MinExtraWords = 0;
        public const int MaxExtraWords = 6;

        public static bool Validate(QuestionPreset preset)
        {
            return preset.Kind switch
            {
                QuestionKind.SelectWord => preset.Options >= MinOptions && preset.Options <= MaxOptions,
                QuestionKind.BuildSentence => preset.WordsToPlace >= MinWordsToPlace
                    && preset.WordsToPlace <= MaxWordsToPlace
                    && preset.ExtraWords >= MinExtraWords
                    && preset.ExtraWords <= MaxExtraWords,
                _ => false
            };
        }

        public static (bool needsWords, int minSentenceWords) RequiredContent(QuestionPreset preset)
        {
            return preset.Kind == QuestionKind.SelectWord
                ? (true, 0)
                : (false, preset.WordsToPlace);
        }

        public static List<int> SelectHiddenIndices(IReadOnlyList<int> displayIndices, int count)
        {
            List<int> positions = new();

            for (int i = 0; i < displayIndices.Count; i++)
            {
                positions.Add(i);
            }

            if (count >= positions.Count)
            {
                return positions;
            }

            positions.Sort((a, b) =>
            {
                int byIndex = displayIndices[a].CompareTo(displayIndices[b]);
                return byIndex != 0 ? byIndex : a.CompareTo(b);
            });

            List<int> result = positions.GetRange(0, count > 0 ? count : 0);
            result.Sort();
            return result;
        }
    }
}
