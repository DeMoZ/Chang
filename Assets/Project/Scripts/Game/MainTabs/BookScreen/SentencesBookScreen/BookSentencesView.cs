using Chang.GameBook;
using Chang.Services;
using TMPro;
using UnityEngine;

namespace Chang.Sentences
{
    public class BookSentencesView : BookView
    {
        [Header("Phrase of the day (optional)")]
        [SerializeField] private GameObject phraseCardRoot;
        [SerializeField] private TMP_Text phraseLearnText;
        [SerializeField] private TMP_Text phrasePhoneticsText;
        [SerializeField] private TMP_Text phraseTranslationText;

        public void SetPhraseOfTheDay(PhraseOfTheDayData? phrase)
        {
            if (phraseCardRoot != null)
            {
                phraseCardRoot.SetActive(phrase.HasValue);
            }

            if (!phrase.HasValue)
            {
                return;
            }

            if (phraseLearnText != null)
            {
                phraseLearnText.text = phrase.Value.LearnText;
            }

            if (phrasePhoneticsText != null)
            {
                phrasePhoneticsText.text = phrase.Value.Phonetics;
            }

            if (phraseTranslationText != null)
            {
                phraseTranslationText.text = phrase.Value.Translation;
            }
        }
    }
}
