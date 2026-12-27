using System;
using System.Collections.Generic;
using Chang.Core;
using Chang.Services;
using NUnit.Framework;

namespace Chang.Editor.Tests
{
    public class PhraseOfTheDayServiceTests
    {
        private static Dictionary<string, Word> CreateWords()
        {
            return new Dictionary<string, Word>
            {
                [SentenceGenderHelper.PoliteMaleKey] = new() { LearnWord = "ครับ", Phonetics = "khrap", DefaultTranslation = "polite" },
                [SentenceGenderHelper.PoliteFemaleKey] = new() { LearnWord = "ค่ะ", Phonetics = "kha", DefaultTranslation = "polite" },
                [SentenceGenderHelper.ManIKey] = new() { LearnWord = "ผม", Phonetics = "phom", DefaultTranslation = "I" },
                [SentenceGenderHelper.WomanIKey] = new() { LearnWord = "ฉัน", Phonetics = "chan", DefaultTranslation = "I" },
                ["Thai/Vocabulary/Food/Coffee"] = new() { LearnWord = "กาแฟ", Phonetics = "kaafaae", DefaultTranslation = "coffee" },
                ["Thai/Vocabulary/Food/Want"] = new() { LearnWord = "เอา", Phonetics = "ao", DefaultTranslation = "want" },
                ["Thai/Vocabulary/Food/Tea"] = new() { LearnWord = "ชา", Phonetics = "chaa", DefaultTranslation = "tea" },
                ["Thai/Vocabulary/Food/Hello"] = new() { LearnWord = "สวัสดี", Phonetics = "sawatdii", DefaultTranslation = "hello" }
            };
        }

        private static Sentence MakeSentence(string key, string translation, params SentenceWord[] words)
        {
            return new Sentence
            {
                Language = Languages.Thai,
                SentenceKey = key,
                DefaultTranslation = translation,
                SentenceWords = new List<SentenceWord>(words)
            };
        }

        [Test]
        public void GetPhraseOfTheDay_EmptyOrInvalidCatalog_ReturnsNull()
        {
            var words = CreateWords();
            Assert.IsNull(PhraseOfTheDayService.GetPhraseOfTheDay(null, words, Languages.Thai, GenderType.Female, new DateTime(2026, 1, 1)));
            Assert.IsNull(PhraseOfTheDayService.GetPhraseOfTheDay(new Dictionary<string, Sentence>(), words, Languages.Thai, GenderType.Female, new DateTime(2026, 1, 1)));

            var invalid = new Dictionary<string, Sentence>
            {
                ["s1"] = MakeSentence("s1", "Missing", new SentenceWord { WordKey = "Thai/Vocabulary/Missing" })
            };
            Assert.IsNull(PhraseOfTheDayService.GetPhraseOfTheDay(invalid, words, Languages.Thai, GenderType.Female, new DateTime(2026, 1, 1)));
        }

        [Test]
        public void GetPhraseOfTheDay_SameDate_IsDeterministicAndOrderIndependent()
        {
            var words = CreateWords();
            var s1 = MakeSentence("Thai/Sentences/A/One", "Hello", new SentenceWord { WordKey = "Thai/Vocabulary/Food/Hello" });
            var s2 = MakeSentence("Thai/Sentences/B/Two", "Coffee", new SentenceWord { WordKey = "Thai/Vocabulary/Food/Coffee" });
            var date = new DateTime(2026, 5, 10);

            var dictA = new Dictionary<string, Sentence> { [s1.SentenceKey] = s1, [s2.SentenceKey] = s2 };
            var dictB = new Dictionary<string, Sentence> { [s2.SentenceKey] = s2, [s1.SentenceKey] = s1 };

            var first = PhraseOfTheDayService.GetPhraseOfTheDay(dictA, words, Languages.Thai, GenderType.No, date);
            var second = PhraseOfTheDayService.GetPhraseOfTheDay(dictB, words, Languages.Thai, GenderType.No, date);

            Assert.IsTrue(first.HasValue);
            Assert.IsTrue(second.HasValue);
            Assert.AreEqual(first.Value.SentenceKey, second.Value.SentenceKey);
            Assert.AreEqual(first.Value.LearnText, second.Value.LearnText);
            Assert.AreEqual(first.Value.Phonetics, second.Value.Phonetics);
            Assert.AreEqual(first.Value.Translation, second.Value.Translation);
        }

        [Test]
        public void GetPhraseOfTheDay_ConsecutiveDays_SelectDifferentPhrases()
        {
            var words = CreateWords();
            var sentences = new Dictionary<string, Sentence>
            {
                ["Thai/Sentences/A/One"] = MakeSentence("Thai/Sentences/A/One", "Hello", new SentenceWord { WordKey = "Thai/Vocabulary/Food/Hello" }),
                ["Thai/Sentences/B/Two"] = MakeSentence("Thai/Sentences/B/Two", "Coffee", new SentenceWord { WordKey = "Thai/Vocabulary/Food/Coffee" }),
                ["Thai/Sentences/C/Three"] = MakeSentence("Thai/Sentences/C/Three", "Tea", new SentenceWord { WordKey = "Thai/Vocabulary/Food/Tea" })
            };

            var day1 = PhraseOfTheDayService.GetPhraseOfTheDay(sentences, words, Languages.Thai, GenderType.Female, new DateTime(2026, 5, 10));
            var day2 = PhraseOfTheDayService.GetPhraseOfTheDay(sentences, words, Languages.Thai, GenderType.Female, new DateTime(2026, 5, 11));

            Assert.IsTrue(day1.HasValue);
            Assert.IsTrue(day2.HasValue);
            Assert.AreNotEqual(day1.Value.SentenceKey, day2.Value.SentenceKey);
        }

        [Test]
        public void GetPhraseOfTheDay_ResolvesGenderWithoutMutatingOriginal_AndKeepsReplaceableBaseWord()
        {
            var words = CreateWords();
            var original = MakeSentence(
                "Thai/Sentences/Food/Order",
                "I want {0}",
                new SentenceWord { WordKey = SentenceGenderHelper.WomanIKey, Modifiers = Modifier.Gender },
                new SentenceWord { WordKey = "Thai/Vocabulary/Food/Want" },
                new SentenceWord { WordKey = "Thai/Vocabulary/Food/Coffee", Modifiers = Modifier.Replaceable },
                new SentenceWord { WordKey = SentenceGenderHelper.PoliteFemaleKey, Modifiers = Modifier.Gender });
            var sentences = new Dictionary<string, Sentence> { [original.SentenceKey] = original };
            var date = new DateTime(2026, 5, 10);

            var male = PhraseOfTheDayService.GetPhraseOfTheDay(sentences, words, Languages.Thai, GenderType.Male, date);
            var female = PhraseOfTheDayService.GetPhraseOfTheDay(sentences, words, Languages.Thai, GenderType.Female, date);
            var unset = PhraseOfTheDayService.GetPhraseOfTheDay(sentences, words, Languages.Thai, GenderType.No, date);

            Assert.AreEqual("ผมเอากาแฟครับ", male.Value.LearnText);
            Assert.AreEqual("phom ao kaafaae khrap", male.Value.Phonetics);
            Assert.AreEqual("I want [coffee]", male.Value.Translation);

            Assert.AreEqual("ฉันเอากาแฟค่ะ", female.Value.LearnText);
            Assert.AreEqual("chan ao kaafaae kha", female.Value.Phonetics);
            Assert.AreEqual(female.Value.LearnText, unset.Value.LearnText);
            Assert.AreEqual(female.Value.Phonetics, unset.Value.Phonetics);

            Assert.AreEqual(SentenceGenderHelper.WomanIKey, original.SentenceWords[0].WordKey);
            Assert.AreEqual(SentenceGenderHelper.PoliteFemaleKey, original.SentenceWords[3].WordKey);
        }
    }
}
