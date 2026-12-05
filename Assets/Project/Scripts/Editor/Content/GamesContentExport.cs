using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Chang.Games;
using Chang.GoogleSheets;
using Chang.Resources;
using Chang.Utilities.Localization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using Debug = DMZ.DebugSystem.DMZLogger;
using CoreVocabulary = Chang.Core.Vocabulary;
using Word = Chang.Core.Word;

namespace Chang.Editor.Content
{
    public static class GamesContentExport
    {
        public const int SchemaVersion = 1;
        public const string OutputFolder = "Builds/GamesContent";
        public const string LocalizationFolder = "Assets/Resources/Localization";
        private const string BaseFile = "base.json";

        public class Input
        {
            public Languages LearnLanguage;
            public List<Word> Words = new();
            public List<Sentence> Sentences = new();
            public List<VocabularyBookSection> VocabularyBook = new();
            public List<SentencesBookSection> SentencesBook = new();
            public Dictionary<string, Dictionary<string, string>> Translations = new();
            public Func<string, bool> MediaExists = _ => true;
        }

        public class Result
        {
            public string Directory;
            public string ContentVersion;
            public int WordCount;
            public int SentenceCount;
            public int MediaCount;
            public long BaseJsonBytes;
        }

        [MenuItem("Chang/Content/Export for games")]
        public static void ExportMenu()
        {
            Result result = Export(OutputFolder);
            Debug.Log($"[{nameof(GamesContentExport)}] [{nameof(ExportMenu)}] Exported {result.ContentVersion} to {result.Directory}: base.json {result.BaseJsonBytes} bytes, {result.WordCount} words, {result.SentenceCount} sentences, {result.MediaCount} media files");
        }

        public static Result Export(string outputRoot)
        {
            Input input = LoadInput(Languages.Thai);
            string mediaRoot = Path.GetFullPath(AssetPaths.Addressables.Root);
            input.MediaExists = relative => File.Exists(Path.Combine(mediaRoot, relative));

            JObject content = Build(input);
            string versionless = content.ToString(Formatting.None);
            string[] media = CollectMedia(content);
            var hashes = media.Select(relative => new KeyValuePair<string, string>(relative, HashFile(Path.Combine(mediaRoot, relative))));
            string version = ComputeVersion(versionless, hashes);

            string directory = Path.Combine(outputRoot, version);
            Directory.CreateDirectory(directory);

            string json = WithVersion(content, version).ToString(Formatting.None);
            File.WriteAllText(Path.Combine(directory, BaseFile), json, new UTF8Encoding(false));

            foreach (string relative in media)
            {
                string target = Path.Combine(directory, relative);
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                File.Copy(Path.Combine(mediaRoot, relative), target, true);
            }

            return new Result
            {
                Directory = directory,
                ContentVersion = version,
                WordCount = input.Words.Count,
                SentenceCount = input.Sentences.Count,
                MediaCount = media.Length,
                BaseJsonBytes = new FileInfo(Path.Combine(directory, BaseFile)).Length,
            };
        }

        public static JObject Build(Input input)
        {
            var helper = new WordPathHelper();
            var words = new JArray();

            foreach (Word word in input.Words)
            {
                var media = new JObject();
                AddMedia(media, "image", Relative(helper.GetTexturePath(word.ImageKey)), input);
                AddVoices(media, "sound", voice => helper.GetSoundPath(word.SoundKey, voice), input);
                AddVoices(media, "slow", voice => helper.GetSlowSoundPath(word.SoundKey, voice), input);
                AddVoices(media, "syllables", voice => helper.GetSyllablesSoundPath(word.SoundKey, voice), input);

                words.Add(new JObject
                {
                    ["key"] = word.WordKey,
                    ["learnWord"] = word.LearnWord ?? string.Empty,
                    ["phonetics"] = word.Phonetics ?? string.Empty,
                    ["translations"] = Sorted(Translations(input, word.WordKey)),
                    ["media"] = media,
                });
            }

            var sentences = new JArray();

            foreach (Sentence sentence in input.Sentences)
            {
                var translations = Translations(input, sentence.SentenceKey);

                if (!translations.ContainsKey(GameCatalogEntry.EnglishCode) && !string.IsNullOrEmpty(sentence.DefaultTranslation))
                {
                    translations[GameCatalogEntry.EnglishCode] = sentence.DefaultTranslation;
                }

                sentences.Add(new JObject
                {
                    ["key"] = sentence.SentenceKey,
                    ["translations"] = Sorted(translations),
                    ["words"] = new JArray((sentence.SentenceWords ?? new List<SentenceWord>()).Select(word => new JObject
                    {
                        ["wordKey"] = word.WordKey,
                        ["displayIndex"] = word.DisplayIndex,
                        ["modifiers"] = (int)word.Modifiers,
                    })),
                });
            }

            return new JObject
            {
                ["schema"] = SchemaVersion,
                ["learnLanguage"] = GameLanguageCodes.Get(input.LearnLanguage.ToString()),
                ["books"] = new JObject
                {
                    ["vocabulary"] = BookSections(input.VocabularyBook.Select(s => (s.SectionKey, s.Section, s.Lessons))),
                    ["sentences"] = BookSections(input.SentencesBook.Select(s => (s.SectionKey, s.Section, s.SectionLessons))),
                },
                ["words"] = words,
                ["sentences"] = sentences,
            };
        }

        public static string[] CollectMedia(JObject content)
        {
            return content["words"]
                .SelectMany(word => ((JObject)word["media"]).Descendants().OfType<JValue>())
                .Select(value => (string)value.Value)
                .Distinct()
                .OrderBy(path => path, StringComparer.Ordinal)
                .ToArray();
        }

        public static string ComputeVersion(string versionlessJson, IEnumerable<KeyValuePair<string, string>> mediaHashes)
        {
            var text = new StringBuilder(versionlessJson);

            foreach (KeyValuePair<string, string> media in mediaHashes.OrderBy(m => m.Key, StringComparer.Ordinal))
            {
                text.Append('\n').Append(media.Key).Append(' ').Append(media.Value);
            }

            using SHA256 sha = SHA256.Create();
            return ToHex(sha.ComputeHash(Encoding.UTF8.GetBytes(text.ToString()))).Substring(0, 12);
        }

        public static JObject WithVersion(JObject content, string version)
        {
            var result = (JObject)content.DeepClone();
            result.Property("schema").AddAfterSelf(new JProperty("contentVersion", version));
            return result;
        }

        private static Input LoadInput(Languages language)
        {
            var vocabulary = AssetDatabase.LoadAssetAtPath<CoreVocabulary>(AssetPaths.Addressables.VocabularyPath(language));
            var sentences = AssetDatabase.LoadAssetAtPath<SentencesInfo>(AssetPaths.Addressables.SentencesPath(language));
            var vocabularyBook = AssetDatabase.LoadAssetAtPath<VocabularyBook>(AssetPaths.Addressables.VocabularyBookPath(language));
            var sentencesBook = AssetDatabase.LoadAssetAtPath<SentencesBook>(AssetPaths.Addressables.SentencesBookPath(language));

            return new Input
            {
                LearnLanguage = language,
                Words = vocabulary.Words,
                Sentences = sentences.Sentences,
                VocabularyBook = vocabularyBook.Sections,
                SentencesBook = sentencesBook.Sections,
                Translations = ReadTranslations(LocalizationFolder),
            };
        }

        private static Dictionary<string, Dictionary<string, string>> ReadTranslations(string folder)
        {
            var result = new Dictionary<string, Dictionary<string, string>>();

            foreach (string path in Directory.GetFiles(folder, "*.csv").OrderBy(p => p, StringComparer.Ordinal))
            {
                LocalizationSheetData sheet = LocalizationSheetData.Parse(File.ReadAllText(path), '/');

                foreach (LocalizationEntry entry in sheet.Entries)
                {
                    if (result.ContainsKey(entry.Key))
                    {
                        continue;
                    }

                    var texts = new Dictionary<string, string>();

                    for (var i = 0; i < sheet.Languages.Count; i++)
                    {
                        string text = entry.GetValue(i)?.Trim();

                        if (!string.IsNullOrEmpty(text) && Enum.TryParse(sheet.Languages[i], out Languages _))
                        {
                            texts[GameLanguageCodes.Get(sheet.Languages[i])] = text;
                        }
                    }

                    result[entry.Key] = texts;
                }
            }

            return result;
        }

        private static Dictionary<string, string> Translations(Input input, string key)
        {
            return input.Translations.TryGetValue(key, out Dictionary<string, string> texts)
                ? new Dictionary<string, string>(texts)
                : new Dictionary<string, string>();
        }

        private static JObject Sorted(Dictionary<string, string> texts)
        {
            var result = new JObject();

            foreach (KeyValuePair<string, string> text in texts.OrderBy(t => t.Key, StringComparer.Ordinal))
            {
                result[text.Key] = text.Value;
            }

            return result;
        }

        private static JArray BookSections(IEnumerable<(string Key, string Name, List<Lesson> Lessons)> sections)
        {
            return new JArray(sections.Select(section => new JObject
            {
                ["key"] = section.Key,
                ["name"] = section.Name,
                ["lessons"] = new JArray((section.Lessons ?? new List<Lesson>()).Select(lesson => new JArray(lesson.Keys ?? new List<string>()))),
            }));
        }

        private static void AddVoices(JObject media, string name, Func<SoundVoices, string> path, Input input)
        {
            var voices = new JObject();
            AddMedia(voices, "female", Relative(path(SoundVoices.Female)), input);
            AddMedia(voices, "male", Relative(path(SoundVoices.Male)), input);

            if (voices.HasValues)
            {
                media[name] = voices;
            }
        }

        private static void AddMedia(JObject target, string name, string relative, Input input)
        {
            if (!string.IsNullOrEmpty(relative) && input.MediaExists(relative))
            {
                target[name] = relative;
            }
        }

        private static string Relative(string addressablesPath)
        {
            return string.IsNullOrEmpty(addressablesPath) ? addressablesPath : addressablesPath.Substring(AssetPaths.Addressables.Root.Length);
        }

        private static string HashFile(string path)
        {
            using SHA256 sha = SHA256.Create();
            using FileStream stream = File.OpenRead(path);
            return ToHex(sha.ComputeHash(stream));
        }

        private static string ToHex(byte[] bytes)
        {
            return string.Concat(bytes.Select(b => b.ToString("x2")));
        }
    }
}
