using System;
using System.Collections.Generic;
using System.Linq;
using Chang.Games.Contracts;
using Newtonsoft.Json;

namespace Chang.Games
{
    public class GameCatalogEntry
    {
        public const string EnglishCode = "en";

        [JsonProperty("id")] public string Id;
        [JsonProperty("iconUrl")] public string IconUrl;
        [JsonProperty("title")] public Dictionary<string, string> Title;
        [JsonProperty("description")] public Dictionary<string, string> Description;
        [JsonProperty("url")] public string Url;
        [JsonProperty("protocol")] public int Protocol;
        [JsonProperty("minHostProtocol")] public int MinHostProtocol;
        [JsonProperty("platforms")] public List<string> Platforms;
        [JsonProperty("webLaunchMode")] public string WebLaunchMode;
        [JsonProperty("products")] public List<string> Products;

        public string GetTitle(string languageCode) => GetText(Title, languageCode);

        public string GetDescription(string languageCode) => GetText(Description, languageCode);

        public static string GetText(Dictionary<string, string> texts, string languageCode)
        {
            if (texts == null)
                return null;

            if (!string.IsNullOrEmpty(languageCode) && texts.TryGetValue(languageCode, out string text) && !string.IsNullOrEmpty(text))
                return text;

            return texts.TryGetValue(EnglishCode, out text) ? text : null;
        }
    }

    public class GameCatalog
    {
        [JsonProperty("schema")] public int Schema;
        [JsonProperty("games")] public List<GameCatalogEntry> Games;

        public static List<GameCatalogEntry> Filter(IEnumerable<GameCatalogEntry> entries, string platform, int hostProtocol)
        {
            var result = new List<GameCatalogEntry>();
            if (entries == null)
                return result;

            foreach (GameCatalogEntry entry in entries)
            {
                if (entry != null
                    && !string.IsNullOrEmpty(entry.Id)
                    && entry.Protocol >= 1
                    && entry.MinHostProtocol <= hostProtocol
                    && entry.Platforms != null
                    && entry.Platforms.Contains(platform, StringComparer.Ordinal))
                {
                    result.Add(entry);
                }
            }

            return result;
        }
    }

    public static class GameLanguageCodes
    {
        private static readonly Dictionary<Languages, string> Codes = new()
        {
            { Languages.English, "en" }, { Languages.Spanish, "es" }, { Languages.Russian, "ru" },
            { Languages.ChineseSimplified, "zh-CN" }, { Languages.Hindi, "hi" }, { Languages.French, "fr" },
            { Languages.Thai, "th" }, { Languages.German, "de" }, { Languages.ChineseTraditional, "zh-TW" },
            { Languages.Malay, "ms" }, { Languages.Indonesian, "id" }, { Languages.Korean, "ko" },
            { Languages.Japanese, "ja" }, { Languages.Lao, "lo" }, { Languages.Vietnamese, "vi" },
        };

        public static string Get(string sheetLanguage) =>
            Enum.TryParse(sheetLanguage, out Languages language) && Codes.TryGetValue(language, out string code)
                ? code
                : GameCatalogEntry.EnglishCode;
    }
}
