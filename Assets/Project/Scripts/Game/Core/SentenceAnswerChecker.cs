using System.Collections.Generic;
using System.Linq;
using Chang.FSM;

namespace Chang.Core
{
    public static class SentenceAnswerChecker
    {
        public static bool Check(IReadOnlyList<Word> compare, IReadOnlyList<Word> display, out List<WordResult> wrongWords, bool isHintUsed = false)
        {
            string compareText = string.Join("", compare.Select(word => word.LearnWord));
            string displayText = string.Join("", display.Select(word => word.LearnWord));
            bool isCorrect = string.Equals(compareText, displayText);

            List<WordResult> inCorrectWords = new();

            for (int i = 0; i < display.Count && i < compare.Count; i++)
            {
                Word compareWord = compare[i];
                Word displayWord = display[i];

                // compare by spelling, a different word with the same spelling is not a mistake
                if (!string.Equals(compareWord.LearnWord, displayWord.LearnWord))
                {
                    inCorrectWords.Add(new WordResult(compareWord, false, isHintUsed));
                    inCorrectWords.Add(new WordResult(displayWord, false, isHintUsed));
                }
            }

            wrongWords = inCorrectWords;
            return isCorrect;
        }
    }
}
