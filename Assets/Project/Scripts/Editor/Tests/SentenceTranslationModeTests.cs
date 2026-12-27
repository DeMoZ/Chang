using System.Collections.Generic;
using System.Linq;
using Chang.Core;
using Chang.FSM;
using NUnit.Framework;

namespace Chang.Editor.Tests
{
    public class SentenceTranslationModeTests
    {
        private static Word MakeWord(string key, string learn, string translation, string phonetics, string section = "Food")
        {
            return new Word
            {
                Language = Languages.Thai,
                Section = section,
                WordKey = key,
                ImageKey = key,
                SoundKey = key,
                Key = key,
                LearnWord = learn,
                DefaultTranslation = translation,
                Phonetics = phonetics,
                DefaultDescription = string.Empty
            };
        }

        private static Sentence MakeSentence(string key, string section, string template, params SentenceWord[] words)
        {
            return new Sentence
            {
                Language = Languages.Thai,
                Section = section,
                Key = key,
                SentenceKey = key,
                ImageKey = key,
                SoundKey = key,
                DefaultTranslation = template,
                SentenceWords = words.ToList()
            };
        }

        private static string FakeFormat(Sentence sentence, IReadOnlyDictionary<string, Word> words)
        {
            object[] args = sentence.SentenceWords
                .Where(w => w.Modifiers.HasFlag(Modifier.Replaceable))
                .Select(w => (object)$"[{words[w.WordKey].DefaultTranslation}]")
                .ToArray();
            return args.Length > 0 ? string.Format(sentence.DefaultTranslation, args) : sentence.DefaultTranslation;
        }

        [TestCase(0, false)]
        [TestCase(1, false)]
        [TestCase(2, false)]
        [TestCase(3, true)]
        [TestCase(4, true)]
        public void GetQuestInTranslation_FollowsVocabularyThresholds(int mark, bool expected)
        {
            Assert.AreEqual(expected, WordHelper.GetQuestInTranslation(mark));
        }

        [TestCase(5)]
        [TestCase(7)]
        [TestCase(10)]
        public void GetQuestInTranslation_HighMarksReturnBothDirections(int mark)
        {
            bool sawTrue = false;
            bool sawFalse = false;
            for (int i = 0; i < 100 && !(sawTrue && sawFalse); i++)
            {
                bool value = WordHelper.GetQuestInTranslation(mark);
                if (value)
                {
                    sawTrue = true;
                }
                else
                {
                    sawFalse = true;
                }
            }

            Assert.IsTrue(sawTrue, $"Expected mark {mark} to return true at least once in 100 samples");
            Assert.IsTrue(sawFalse, $"Expected mark {mark} to return false at least once in 100 samples");
        }

        [TestCase(0, true)]
        [TestCase(6, true)]
        [TestCase(7, false)]
        [TestCase(10, false)]
        public void GetShowPhonetics_HidesAtMark7AndAbove(int mark, bool expected)
        {
            Assert.AreEqual(expected, WordHelper.GetShowPhonetics(mark));
        }

        [Test]
        public void FormatThaiSentence_JoinsWithoutSpacesAndSkipsNulls()
        {
            var words = new[]
            {
                MakeWord("w1", "ฉัน", "I", "chan"),
                null,
                MakeWord("w2", "กิน", "eat", "gin"),
                MakeWord("w3", "ข้าว", "rice", "khao")
            };

            Assert.AreEqual("ฉันกินข้าว", SentenceTranslationHelper.FormatThaiSentence(words));
        }

        [Test]
        public void FormatPhonetics_JoinsWithSpacesAndSkipsEmpty()
        {
            var words = new[]
            {
                MakeWord("w1", "ฉัน", "I", "chan"),
                MakeWord("w2", "กิน", "eat", "  "),
                null,
                MakeWord("w3", "ข้าว", "rice", "khao")
            };

            Assert.AreEqual("chan khao", SentenceTranslationHelper.FormatPhonetics(words));
        }

        [TestCase("I want to buy {0}", true)]
        [TestCase("Buy {0} and {1}", true)]
        [TestCase("I want to buy [mango]", false)]
        [TestCase("", false)]
        public void HasUnresolvedPlaceholder_DetectsFormatTokens(string text, bool expected)
        {
            Assert.AreEqual(expected, SentenceTranslationHelper.HasUnresolvedPlaceholder(text));
        }

        [Test]
        public void BuildTranslationOptions_PrioritizesUpToTwoReplaceableVariants()
        {
            var words = new Dictionary<string, Word>
            {
                ["w_want"] = MakeWord("w_want", "อยาก", "want", "yak", "Core"),
                ["w_mango"] = MakeWord("w_mango", "มะม่วง", "mango", "mamuang", "Fruit"),
                ["w_apple"] = MakeWord("w_apple", "แอปเปิล", "apple", "apple", "Fruit"),
                ["w_banana"] = MakeWord("w_banana", "กล้วย", "banana", "kluai", "Fruit"),
                ["w_orange"] = MakeWord("w_orange", "ส้ม", "orange", "som", "Fruit")
            };

            var targetSentence = MakeSentence("s1", "Market", "I want {0}",
                new SentenceWord { WordKey = "w_want", Modifiers = Modifier.None },
                new SentenceWord { WordKey = "w_mango", Modifiers = Modifier.Replaceable });

            var sibling = new SentenceSelectWords { Key = "s2", Sentence = MakeSentence("s2", "Market", "Hello") };
            sibling.SetTranslation("Hello");

            var target = new SentenceSelectWords { Key = "s1", Sentence = targetSentence };
            target.SetTranslation(FakeFormat(targetSentence, words));

            var fruitKeys = new[] { "w_mango", "w_apple", "w_banana", "w_orange" };
            var options = SentenceTranslationHelper.BuildTranslationOptions(
                target,
                new[] { target, sibling },
                new[] { "s1", "s2" },
                new Dictionary<string, Sentence> { ["s1"] = targetSentence, ["s2"] = sibling.Sentence },
                words,
                w => w.Section == "Fruit" ? fruitKeys : new[] { w.WordKey },
                FakeFormat);

            Assert.AreEqual(4, options.Count);
            Assert.AreEqual(1, options.Count(o => o.IsCorrect));
            Assert.AreEqual("I want [mango]", options.Single(o => o.IsCorrect).Text);

            var distractors = options.Where(o => !o.IsCorrect).Select(o => o.Text).ToList();
            Assert.AreEqual(2, distractors.Count(d => d.StartsWith("I want [")));
            Assert.Contains("Hello", distractors);
            Assert.AreEqual(options.Count, options.Select(o => o.Text).Distinct().Count());
        }

        [Test]
        public void BuildTranslationOptions_FallsBackFromLessonToSectionToCatalog()
        {
            var words = new Dictionary<string, Word>
            {
                ["w1"] = MakeWord("w1", "ก", "a", "a")
            };

            var sTarget = MakeSentence("s_target", "SecA", "Target");
            var sLesson = MakeSentence("s_lesson", "SecA", "From lesson");
            var sSection = MakeSentence("s_section", "SecA", "From section");
            var sCatalog = MakeSentence("s_catalog", "SecB", "From catalog");

            var target = new SentenceSelectWords { Key = sTarget.Key, Sentence = sTarget };
            target.SetTranslation("Target");
            var lessonSibling = new SentenceSelectWords { Key = sLesson.Key, Sentence = sLesson };
            lessonSibling.SetTranslation("From lesson");

            var allSentences = new Dictionary<string, Sentence>
            {
                [sTarget.Key] = sTarget,
                [sLesson.Key] = sLesson,
                [sSection.Key] = sSection,
                [sCatalog.Key] = sCatalog
            };

            var options = SentenceTranslationHelper.BuildTranslationOptions(
                target,
                new[] { target, lessonSibling },
                new[] { sTarget.Key, sLesson.Key, sSection.Key },
                allSentences,
                words,
                _ => new List<string>(),
                FakeFormat);

            Assert.AreEqual(4, options.Count);
            var texts = options.Select(o => o.Text).ToList();
            CollectionAssert.AreEquivalent(
                new[] { "Target", "From lesson", "From section", "From catalog" },
                texts);
        }

        [Test]
        public void BuildTranslationOptions_ResolvesPlaceholdersAndDeduplicates()
        {
            var words = new Dictionary<string, Word>
            {
                ["w_mango"] = MakeWord("w_mango", "มะม่วง", "mango", "mamuang", "Fruit")
            };

            var sTarget = MakeSentence("s_target", "SecA", "Target");
            var sDup = MakeSentence("s_dup", "SecA", "Target");
            var sReplaceable = MakeSentence("s_rep", "SecB", "Buy {0}",
                new SentenceWord { WordKey = "w_mango", Modifiers = Modifier.Replaceable });

            var target = new SentenceSelectWords { Key = sTarget.Key, Sentence = sTarget };
            target.SetTranslation("Target");

            var options = SentenceTranslationHelper.BuildTranslationOptions(
                target,
                new[] { target },
                new[] { sTarget.Key, sDup.Key },
                new Dictionary<string, Sentence>
                {
                    [sTarget.Key] = sTarget,
                    [sDup.Key] = sDup,
                    [sReplaceable.Key] = sReplaceable
                },
                words,
                _ => new[] { "w_mango" },
                FakeFormat);

            Assert.AreEqual(2, options.Count);
            CollectionAssert.AreEquivalent(new[] { "Target", "Buy [mango]" }, options.Select(o => o.Text).ToList());
            Assert.IsFalse(options.Any(o => SentenceTranslationHelper.HasUnresolvedPlaceholder(o.Text)));
        }

        [Test]
        public void BuildTranslationOptions_SmallCatalogDegradesGracefully()
        {
            var words = new Dictionary<string, Word>();
            var sTarget = MakeSentence("s_only", "SecA", "Only sentence");
            var target = new SentenceSelectWords { Key = sTarget.Key, Sentence = sTarget };
            target.SetTranslation("Only sentence");

            var options = SentenceTranslationHelper.BuildTranslationOptions(
                target,
                new[] { target },
                new[] { sTarget.Key },
                new Dictionary<string, Sentence> { [sTarget.Key] = sTarget },
                words,
                _ => new List<string>(),
                FakeFormat);

            Assert.AreEqual(1, options.Count);
            Assert.IsTrue(options[0].IsCorrect);
            Assert.AreEqual("Only sentence", options[0].Text);
        }

        [Test]
        public void CreateTranslationResult_SetsHintAndEmptyWordPenalties()
        {
            SentenceSelectWordStateResult withoutHint =
                SentenceTranslationHelper.CreateTranslationResult("s1", "ฉันกินข้าว", true, false);
            SentenceSelectWordStateResult withHint =
                SentenceTranslationHelper.CreateTranslationResult("s1", "ฉันกินข้าว", true, true);

            Assert.AreEqual("s1", withoutHint.Key);
            Assert.AreEqual("ฉันกินข้าว", withoutHint.Presentation);
            Assert.IsTrue(withoutHint.IsCorrect);
            Assert.IsFalse(withoutHint.IsHintUsed);
            Assert.AreEqual(false, withoutHint.Info[1]);
            Assert.IsInstanceOf<List<WordResult>>(withoutHint.Info[2]);
            Assert.AreEqual(0, ((List<WordResult>)withoutHint.Info[2]).Count);

            Assert.IsTrue(withHint.IsHintUsed);
            Assert.AreEqual(true, withHint.Info[1]);
            Assert.AreEqual(0, ((List<WordResult>)withHint.Info[2]).Count);
        }
    }
}
