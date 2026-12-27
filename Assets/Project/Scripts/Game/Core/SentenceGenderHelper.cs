namespace Chang.Core
{
    public static class SentenceGenderHelper
    {
        public const string PoliteMaleKey = "Thai/Vocabulary/Gender/_Polite male_";
        public const string PoliteFemaleKey = "Thai/Vocabulary/Gender/_Polite female_";
        public const string ManIKey = "Thai/Vocabulary/Gender/_Man I_";
        public const string WomanIKey = "Thai/Vocabulary/Gender/_Woman I_";

        public static bool TryResolveWordKey(string wordKey, GenderType gender, out string resolvedKey)
        {
            bool isMale = gender == GenderType.Male;
            switch (wordKey)
            {
                case PoliteMaleKey:
                case PoliteFemaleKey:
                    resolvedKey = isMale ? PoliteMaleKey : PoliteFemaleKey;
                    return true;
                case ManIKey:
                case WomanIKey:
                    resolvedKey = isMale ? ManIKey : WomanIKey;
                    return true;
                default:
                    resolvedKey = wordKey;
                    return false;
            }
        }
    }
}
