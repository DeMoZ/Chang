using System;
using System.Collections.Generic;
using Chang.Core;
using TriInspector;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Chang.UI
{
    public class SentenceSelectWordView : CScreen
    {
        [SerializeField] private Image _questionImage;
        [SerializeField] private TMP_Text _translation;
        [SerializeField] private GameObject _thaiPromptRoot;
        [SerializeField] private TMP_Text _thaiPromptText;
        [SerializeField] private TMP_Text _thaiPromptPhonetics;
        [SerializeField] private Transform _displaySequenceContent;
        [SerializeField] private GameObject _tapWordsLabel;
        [SerializeField] private Transform _mixSequenceContent;
        [SerializeField] private Transform _translationOptionsContent;
        [SerializeField] private CToggle _displayWordPrefab;
        [SerializeField] private CToggle _mixWordPrefab;
        [SerializeField] private CToggle _translationOptionPrefab;
        [SerializeField] private ToggleGroup _displayTogglesGroup;
        [SerializeField] private ToggleGroup _mixTogglesGroup;
        [SerializeField] private ToggleGroup _translationOptionsGroup;
        [SerializeField] private PlayStopButton _playStopBtn;

        [ShowInInspector, ReadOnly] public override ChangTypes ScreenType { get; } = ChangTypes.SentenceSelectWords;

        private bool _isQuestInTranslation;
        private Action<int, int> OnToggleValueChanged;
        private Action<int, bool> _onTranslationOptionChanged;
        private Action _onClickPlaySound;

        public void Init(bool isQuestInTranslation,
            List<SequencePhraseData> displaySequence,
            List<SequencePhraseData> mixWords,
            string translation,
            Sprite sprite,
            Action<int, int> onToggleValueChanged,
            Action onClickPlaySound)
        {
            _isQuestInTranslation = true;
            Clear(_displaySequenceContent);
            Clear(_mixSequenceContent);
            Clear(_translationOptionsContent);

            SetModeActive(true);

            _translation.SetText(translation);
            _questionImage.sprite = sprite;
            OnToggleValueChanged = onToggleValueChanged;
            _onTranslationOptionChanged = null;
            _onClickPlaySound = onClickPlaySound;
            UpdateDisplaySequence(displaySequence);
            UpdateMixSequence(mixWords);

            BindPlayButton();
        }

        public void InitTranslationMode(
            string thaiSentence,
            string phonetics,
            bool showPhonetics,
            List<SentenceTranslationOption> options,
            Sprite sprite,
            Action<int, bool> onOptionChanged,
            Action onClickPlaySound)
        {
            _isQuestInTranslation = false;
            Clear(_displaySequenceContent);
            Clear(_mixSequenceContent);
            Clear(_translationOptionsContent);

            SetModeActive(false);

            if (_thaiPromptText != null)
            {
                _thaiPromptText.SetText(thaiSentence ?? string.Empty);
            }

            if (_thaiPromptPhonetics != null)
            {
                _thaiPromptPhonetics.SetText(phonetics ?? string.Empty);
                _thaiPromptPhonetics.gameObject.SetActive(showPhonetics);
            }

            _questionImage.sprite = sprite;
            OnToggleValueChanged = null;
            _onTranslationOptionChanged = onOptionChanged;
            _onClickPlaySound = onClickPlaySound;

            if (options != null && _translationOptionPrefab != null && _translationOptionsContent != null)
            {
                for (int i = 0; i < options.Count; i++)
                {
                    CToggle optionToggle = Instantiate(_translationOptionPrefab, _translationOptionsContent);
                    int index = i;
                    optionToggle.Set(options[i].Text, null, _translationOptionsGroup,
                        isOn => _onTranslationOptionChanged?.Invoke(index, isOn));
                    optionToggle.EnablePhonetics(false);
                    optionToggle.SetInteractable(true);
                    optionToggle.SetActive(true);
                }
            }

            BindPlayButton();
        }

        private void SetModeActive(bool isBuildMode)
        {
            if (_translation != null)
            {
                _translation.gameObject.SetActive(isBuildMode);
            }

            if (_thaiPromptRoot != null)
            {
                _thaiPromptRoot.SetActive(!isBuildMode);
            }

            if (_displaySequenceContent != null)
            {
                _displaySequenceContent.gameObject.SetActive(isBuildMode);
            }

            if (_tapWordsLabel != null)
            {
                _tapWordsLabel.SetActive(isBuildMode);
            }

            if (_mixSequenceContent != null)
            {
                _mixSequenceContent.gameObject.SetActive(isBuildMode);
            }

            if (_translationOptionsContent != null)
            {
                _translationOptionsContent.gameObject.SetActive(!isBuildMode);
            }
        }

        private void BindPlayButton()
        {
            SetSoundPlaying(false);
            if (_playStopBtn != null)
            {
                _playStopBtn.OnClick -= OnClickPlaySound;
                _playStopBtn.OnClick += OnClickPlaySound;
            }
        }

        public void SetSoundPlaying(bool isPlaying)
        {
            if (_playStopBtn != null)
            {
                _playStopBtn.SetPlay(!isPlaying);
            }
        }

        private void OnClickPlaySound()
        {
            _onClickPlaySound?.Invoke();
        }

        private void OnDisable()
        {
            if (_playStopBtn != null)
            {
                _playStopBtn.OnClick -= OnClickPlaySound;
            }

            Clear(_displaySequenceContent);
            Clear(_mixSequenceContent);
            Clear(_translationOptionsContent);
        }

        private void Clear(Transform parent)
        {
            if (parent == null)
            {
                return;
            }

            foreach (Transform child in parent)
            {
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
        }

        public void ShowHint()
        {
            if (_isQuestInTranslation)
            {
                return;
            }

            if (_thaiPromptPhonetics != null)
            {
                _thaiPromptPhonetics.gameObject.SetActive(true);
            }
        }

        public void UpdateDisplaySequence(List<SequencePhraseData> sequence)
        {
            Clear(_displaySequenceContent);

            for (var i = 0; i < sequence.Count; i++)
            {
                CToggle displayWord = Instantiate(_displayWordPrefab, _displaySequenceContent);

                string word = sequence[i].Word.LearnWord;
                int index = i;
                displayWord.Set(word, sequence[i].Word.Phonetics, null, isOn => OnToggleValueChanged(index, -1));
                displayWord.SetGroup(_displayTogglesGroup);
                displayWord.SetInteractable(sequence[i].IsInteractable);
                displayWord.SetActive(sequence[i].IsInteractable);
            }
        }

        public void UpdateMixSequence(List<SequencePhraseData> sequence)
        {
            Clear(_mixSequenceContent);

            for (var i = 0; i < sequence.Count; i++)
            {
                CToggle mixWord = Instantiate(_mixWordPrefab, _mixSequenceContent);
                string word = sequence[i].Word.LearnWord;
                int index = i;
                mixWord.Set(word, sequence[i].Word.Phonetics, null, isOn => OnToggleValueChanged(-1, index));
                mixWord.SetGroup(_mixTogglesGroup);
                mixWord.SetInteractable(sequence[i].IsInteractable);
                mixWord.SetActive(sequence[i].IsInteractable);
            }
        }
    }
}