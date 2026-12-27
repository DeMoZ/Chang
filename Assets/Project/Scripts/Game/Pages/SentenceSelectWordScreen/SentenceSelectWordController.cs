using System;
using System.Collections.Generic;
using Chang.Core;
using Chang.UI;
using UnityEngine;
using Zenject;

namespace Chang
{
    public class SentenceSelectWordController : IViewController
    {
        private readonly SentenceSelectWordView _view;

        [Inject]
        public SentenceSelectWordController(SentenceSelectWordView view, PagesSoundController pagesSoundController)
        {
            _view = view;
            _view.SetPagesSoundController(pagesSoundController);
        }

        public void Dispose()
        {
        }

        public void Init(bool isQuestInTranslation,
            List<SequencePhraseData> displaySequence,
            List<SequencePhraseData> mixWords,
            string translation,
            Sprite sprite,
            Action<int, int> onToggleValueChanged,
            Action onClickPlaySound)
        {
            _view.Init(isQuestInTranslation, displaySequence, mixWords, translation, sprite, onToggleValueChanged, onClickPlaySound);
        }

        public void InitTranslationMode(string thaiSentence,
            string phonetics,
            bool showPhonetics,
            List<SentenceTranslationOption> options,
            Sprite sprite,
            Action<int, bool> onOptionChanged,
            Action onClickPlaySound)
        {
            _view.InitTranslationMode(thaiSentence, phonetics, showPhonetics, options, sprite, onOptionChanged, onClickPlaySound);
        }

        public void SetViewActive(bool active)
        {
            _view.gameObject.SetActive(active);
        }

        public void ShowHint()
        {
            _view.ShowHint();
        }

        public void Clear()
        {
        }

        public void UpdateDisplaySequence(List<SequencePhraseData> sequence)
        {
            _view.UpdateDisplaySequence(sequence);
        }

        public void SetSoundPlaying(bool isPlaying)
        {
            _view.SetSoundPlaying(isPlaying);
        }

        public void UpdateMixSequence(List<SequencePhraseData> sequence)
        {
            _view.UpdateMixSequence(sequence);
        }
    }
}