using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Chang;
using Chang.Core;
using Chang.FSM;
using Chang.Profile;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;

public class LearningVectorsTests
{
    private const string UtcMillisFormat = "yyyy-MM-ddTHH:mm:ss.fffZ";

    private static readonly Regex VersionTagRegex = new(@"\Avectors-v\d+\.\d+\.\d+\z", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly string VectorsDir = Path.Combine(Application.dataPath, "Project/Tests/Editor/LearningVectors");
    private static readonly string[] RequiredFiles =
    {
        "VERSION",
        "vectors.schema.json",
        "mark-update.json",
        "log-append.json",
        "writer-merge.json",
        "guest-merge.json",
        "sentence-hidden-words.json",
        "sentence-check.json",
    };

    [Test]
    public void PinnedVectors_VersionAndFilesExist()
    {
        foreach (string file in RequiredFiles)
        {
            string path = Path.Combine(VectorsDir, file);
            Assert.IsTrue(File.Exists(path), $"Missing vector file: {path}");
        }

        string version = File.ReadAllText(Path.Combine(VectorsDir, "VERSION")).Trim();
        Assert.IsTrue(VersionTagRegex.IsMatch(version), $"Invalid VERSION tag: {version}");
    }

    [Test]
    public void MarkUpdate_AllCasesPass()
    {
        JArray cases = LoadCases("mark-update.json");
        Assert.IsNotEmpty(cases);

        foreach (JObject testCase in cases)
        {
            string name = testCase["name"].Value<string>();
            JObject input = (JObject)testCase["input"];
            JObject expected = (JObject)testCase["expected"];

            string kind = input["questionKind"].Value<string>();
            int mark = input["mark"].Value<int>();
            int seq = input["successSequence"].Value<int>();
            bool hintUsed = input["hintUsed"].Value<bool>();
            bool isCorrect = input["isCorrect"].Value<bool>();

            ChangTypes pageType = MapQuestionKind(kind);
            bool needIncrement = PagesState.ShouldIncrementMark(pageType, hintUsed);
            var unit = new LogUnit(DateTime.UtcNow, isCorrect, needIncrement);

            int actualMark;
            int actualSeq;
            if (pageType == ChangTypes.SentenceSelectWords)
            {
                var log = new SentenceQuestLog("k", mark, seq, new Queue<LogUnit>());
                log.AddLog(unit);
                actualMark = log.Mark;
                actualSeq = log.SuccessSequence;
            }
            else
            {
                var log = new VocabularyQuestLog("k", mark, seq, new Queue<LogUnit>());
                log.AddLog(unit);
                actualMark = log.Mark;
                actualSeq = log.SuccessSequence;
            }

            Assert.AreEqual(expected["mark"].Value<int>(), actualMark, $"{name}: mark");
            Assert.AreEqual(expected["successSequence"].Value<int>(), actualSeq, $"{name}: successSequence");
        }
    }

    [Test]
    public void LogAppend_AllCasesPass()
    {
        JArray cases = LoadCases("log-append.json");
        Assert.IsNotEmpty(cases);

        foreach (JObject testCase in cases)
        {
            string name = testCase["name"].Value<string>();
            JObject input = (JObject)testCase["input"];
            JObject expected = (JObject)testCase["expected"];

            var log = new VocabularyQuestLog("k", 0, 0, ParseAnswers((JArray)input["answers"]));
            JObject entry = (JObject)input["entry"];
            log.AddLog(new LogUnit(ParseUtc(entry["utcTime"].Value<string>()), entry["isCorrect"].Value<bool>(), false));

            AssertAnswersEqual((JArray)expected["answers"], log.Log, name);
        }
    }

    [Test]
    public void WriterMerge_AllCasesPass()
    {
        JArray cases = LoadCases("writer-merge.json");
        Assert.IsNotEmpty(cases);

        foreach (JObject testCase in cases)
        {
            string name = testCase["name"].Value<string>();
            JObject input = (JObject)testCase["input"];
            JObject expected = (JObject)testCase["expected"];

            VocabularyQuestLog stored = ParseWordLog("k", (JObject)input["stored"]);
            VocabularyQuestLog incoming = ParseWordLog("k", (JObject)input["incoming"]);

            PlayerDataMerge.WriterMergeQuestLog(stored, incoming);

            Assert.AreEqual(expected["mark"].Value<int>(), stored.Mark, $"{name}: mark");
            Assert.AreEqual(expected["successSequence"].Value<int>(), stored.SuccessSequence, $"{name}: successSequence");
            Assert.AreEqual(expected["utcTime"].Value<string>(), FormatUtcMillis(stored.UtcTime), $"{name}: utcTime");
            AssertAnswersEqual((JArray)expected["answers"], stored.Log, name);
        }
    }

    [Test]
    public void GuestMerge_AllCasesPass()
    {
        JArray cases = LoadCases("guest-merge.json");
        Assert.IsNotEmpty(cases);

        foreach (JObject testCase in cases)
        {
            string name = testCase["name"].Value<string>();
            JObject input = (JObject)testCase["input"];
            JObject expected = (JObject)testCase["expected"];

            var account = new ProgressData<VocabularyQuestLog>(DateTime.UnixEpoch, ParseLogDict((JArray)input["account"]));
            var guest = new ProgressData<VocabularyQuestLog>(DateTime.UnixEpoch, ParseLogDict((JArray)input["guest"]));

            ProgressData<VocabularyQuestLog> merged = PlayerDataMerge.MergeProgress(account, guest);
            List<VocabularyQuestLog> actualLogs = merged.Log
                .OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .Select(pair => pair.Value)
                .ToList();

            JArray expectedLogs = (JArray)expected["logs"];
            Assert.AreEqual(expectedLogs.Count, actualLogs.Count, $"{name}: log count");

            for (int i = 0; i < expectedLogs.Count; i++)
            {
                JObject exp = (JObject)expectedLogs[i];
                VocabularyQuestLog act = actualLogs[i];
                Assert.AreEqual(exp["key"].Value<string>(), act.FileName, $"{name}[{i}]: key");
                Assert.AreEqual(exp["mark"].Value<int>(), act.Mark, $"{name}[{i}]: mark");
                Assert.AreEqual(exp["successSequence"].Value<int>(), act.SuccessSequence, $"{name}[{i}]: successSequence");
                Assert.AreEqual(exp["utcTime"].Value<string>(), FormatUtcMillis(act.UtcTime), $"{name}[{i}]: utcTime");
                AssertAnswersEqual((JArray)exp["answers"], act.Log, $"{name}[{i}]");
            }
        }
    }

    [Test]
    public void SentenceHiddenWords_AllCasesPass()
    {
        JArray cases = LoadCases("sentence-hidden-words.json");
        Assert.IsNotEmpty(cases);

        foreach (JObject testCase in cases)
        {
            string name = testCase["name"].Value<string>();
            JObject input = (JObject)testCase["input"];
            JObject expected = (JObject)testCase["expected"];

            List<int> displayIndices = ((JArray)input["displayIndices"]).Select(t => t.Value<int>()).ToList();
            float mark = input["mark"].Value<float>();
            List<int> expectedHidden = ((JArray)expected["hiddenIndices"]).Select(t => t.Value<int>()).ToList();

            List<int> actualHidden = PagesState.GetHiddenWordIndices(displayIndices, mark);
            CollectionAssert.AreEqual(expectedHidden, actualHidden, name);
        }
    }

    [Test]
    public void SentenceCheck_AllCasesPass()
    {
        JArray cases = LoadCases("sentence-check.json");
        Assert.IsNotEmpty(cases);

        foreach (JObject testCase in cases)
        {
            string name = testCase["name"].Value<string>();
            JObject input = (JObject)testCase["input"];
            JObject expected = (JObject)testCase["expected"];

            List<Word> expectedWords = ParseWords((JArray)input["expected"]);
            List<Word> placedWords = ParseWords((JArray)input["placed"]);
            List<string> expectedWrongKeys = ((JArray)expected["wrongWordKeys"]).Select(t => t.Value<string>()).ToList();

            bool actualIsCorrect = SentenceSelectWordState.CheckSentence(expectedWords, placedWords, out List<Word> wrongWords, out _, out _);

            Assert.AreEqual(expected["isCorrect"].Value<bool>(), actualIsCorrect, $"{name}: isCorrect");
            CollectionAssert.AreEqual(expectedWrongKeys, wrongWords.Select(w => w.WordKey).ToList(), $"{name}: wrongWordKeys");
        }
    }

    private static JArray LoadCases(string fileName)
    {
        string path = Path.Combine(VectorsDir, fileName);
        using var textReader = new StringReader(File.ReadAllText(path));
        using var jsonReader = new JsonTextReader(textReader) { DateParseHandling = DateParseHandling.None };
        JObject root = JObject.Load(jsonReader);
        return (JArray)root["cases"];
    }

    private static ChangTypes MapQuestionKind(string kind)
    {
        return kind switch
        {
            "demonstration" => ChangTypes.DemonstrationWord,
            "selectWord" => ChangTypes.SelectWord,
            "matchWords" => ChangTypes.MatchWords,
            "sentenceSelectWord" => ChangTypes.SentenceSelectWords,
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
        };
    }

    private static DateTime ParseUtc(string value)
    {
        return DateTimeOffset.Parse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind).UtcDateTime;
    }

    private static string FormatUtcMillis(DateTime dt)
    {
        Assert.AreEqual(DateTimeKind.Utc, dt.Kind, $"Expected UTC DateTime, got {dt.Kind}");
        Assert.AreEqual(0, dt.Ticks % TimeSpan.TicksPerMillisecond, $"Expected millisecond precision, got ticks={dt.Ticks}");
        return dt.ToString(UtcMillisFormat, CultureInfo.InvariantCulture);
    }

    private static Queue<LogUnit> ParseAnswers(JArray answers)
    {
        var queue = new Queue<LogUnit>();
        foreach (JObject answer in answers)
        {
            queue.Enqueue(new LogUnit(ParseUtc(answer["utcTime"].Value<string>()), answer["isCorrect"].Value<bool>(), false));
        }

        return queue;
    }

    private static VocabularyQuestLog ParseWordLog(string key, JObject obj)
    {
        var log = new VocabularyQuestLog(
            key,
            obj["mark"].Value<int>(),
            obj["successSequence"].Value<int>(),
            ParseAnswers((JArray)obj["answers"]));
        log.SetTime(ParseUtc(obj["utcTime"].Value<string>()));
        return log;
    }

    private static Dictionary<string, VocabularyQuestLog> ParseLogDict(JArray logs)
    {
        var dict = new Dictionary<string, VocabularyQuestLog>(StringComparer.Ordinal);
        foreach (JObject item in logs)
        {
            string key = item["key"].Value<string>();
            dict[key] = ParseWordLog(key, item);
        }

        return dict;
    }

    private static List<Word> ParseWords(JArray words)
    {
        return words.Select(w => new Word
        {
            WordKey = w["key"].Value<string>(),
            LearnWord = w["learnWord"].Value<string>(),
        }).ToList();
    }

    private static void AssertAnswersEqual(JArray expectedAnswers, Queue<LogUnit> actualAnswers, string name)
    {
        List<LogUnit> list = actualAnswers.ToList();
        Assert.AreEqual(expectedAnswers.Count, list.Count, $"{name}: answers count");

        for (int i = 0; i < expectedAnswers.Count; i++)
        {
            JObject exp = (JObject)expectedAnswers[i];
            LogUnit act = list[i];
            Assert.AreEqual(exp["utcTime"].Value<string>(), FormatUtcMillis(act.UtcTime), $"{name}: answer[{i}].utcTime");
            Assert.AreEqual(exp["isCorrect"].Value<bool>(), act.IsCorrect, $"{name}: answer[{i}].isCorrect");
        }
    }
}
