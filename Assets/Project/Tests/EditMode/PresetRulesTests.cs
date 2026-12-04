using System.Collections.Generic;
using KruChaang.Games;
using NUnit.Framework;

namespace Chang.Games.Tests
{
    public class PresetRulesTests
    {
        private static QuestionPreset SelectWord(int options)
        {
            return new QuestionPreset { Kind = QuestionKind.SelectWord, Prompt = PromptMode.LearnWord, Options = options };
        }

        private static QuestionPreset BuildSentence(int places, int extra)
        {
            return new QuestionPreset { Kind = QuestionKind.BuildSentence, WordsToPlace = places, ExtraWords = extra };
        }

        [TestCase(2)]
        [TestCase(4)]
        [TestCase(6)]
        public void SelectWord_ValidOptions(int options)
        {
            Assert.IsTrue(PresetRules.Validate(SelectWord(options)));
        }

        [TestCase(1)]
        [TestCase(7)]
        public void SelectWord_InvalidOptions(int options)
        {
            Assert.IsFalse(PresetRules.Validate(SelectWord(options)));
        }

        [TestCase(0)]
        [TestCase(5)]
        public void BuildSentence_InvalidPlaces(int places)
        {
            Assert.IsFalse(PresetRules.Validate(BuildSentence(places, 0)));
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void BuildSentence_ValidPlaces(int places)
        {
            Assert.IsTrue(PresetRules.Validate(BuildSentence(places, 0)));
        }

        [TestCase(0, true)]
        [TestCase(6, true)]
        [TestCase(7, false)]
        public void BuildSentence_ExtraWords(int extra, bool expected)
        {
            Assert.AreEqual(expected, PresetRules.Validate(BuildSentence(2, extra)));
        }

        [Test]
        public void RequiredContent_SelectWordNeedsWords()
        {
            var (needsWords, minSentenceWords) = PresetRules.RequiredContent(SelectWord(4));
            Assert.IsTrue(needsWords);
            Assert.AreEqual(0, minSentenceWords);
        }

        [Test]
        public void RequiredContent_BuildSentenceNeedsSentenceWithPlaces()
        {
            var (needsWords, minSentenceWords) = PresetRules.RequiredContent(BuildSentence(3, 1));
            Assert.IsFalse(needsWords);
            Assert.AreEqual(3, minSentenceWords);
        }

        [Test]
        public void SelectHiddenIndices_LowestDisplayIndices()
        {
            CollectionAssert.AreEqual(new[] { 2, 3 }, PresetRules.SelectHiddenIndices(new List<int> { 7, 5, 0, 4 }, 2));
        }

        [Test]
        public void SelectHiddenIndices_TiesKeepEarlierPosition()
        {
            CollectionAssert.AreEqual(new[] { 0, 1 }, PresetRules.SelectHiddenIndices(new List<int> { 3, 3, 3, 3 }, 2));
            CollectionAssert.AreEqual(new[] { 1, 2 }, PresetRules.SelectHiddenIndices(new List<int> { 5, 1, 1, 1 }, 2));
        }

        [Test]
        public void SelectHiddenIndices_CountAtLeastLengthReturnsAll()
        {
            CollectionAssert.AreEqual(new[] { 0, 1, 2 }, PresetRules.SelectHiddenIndices(new List<int> { 2, 0, 1 }, 3));
            CollectionAssert.AreEqual(new[] { 0, 1, 2 }, PresetRules.SelectHiddenIndices(new List<int> { 2, 0, 1 }, 5));
        }
    }
}
