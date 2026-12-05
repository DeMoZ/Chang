using System;
using System.Collections.Generic;
using Chang.UI;
using Chang.UI.DesignSystem;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Chang.Games
{
    public class QuestionPanelView : MonoBehaviour
    {
        public readonly struct OptionData
        {
            public readonly string Text;
            public readonly string Phonetics;
            public readonly bool ShowPhonetics;

            public OptionData(string text, string phonetics, bool showPhonetics)
            {
                Text = text;
                Phonetics = phonetics;
                ShowPhonetics = showPhonetics;
            }
        }

        private const string WordState = "Word";
        private const string SentenceState = "Sentence";
        private const string CorrectState = "Correct";
        private const string WrongState = "Wrong";

        [Header("Panel")]
        [SerializeField] private RectTransform _panel;
        [SerializeField] private CanvasGroup _canvasGroup;
        [SerializeField] private DesignStates _panelStates;
        [SerializeField] private RawImage _blurImage;
        [SerializeField] private GameObject _scrim;

        [Header("Header")]
        [SerializeField] private TMP_Text _kindText;
        [SerializeField] private PlayStopButton _playStopButton;
        [SerializeField] private Button _closeButton;

        [Header("Loading")]
        [SerializeField] private GameObject _loadingRoot;
        [SerializeField] private TMP_Text _loadingText;

        [Header("Select Word")]
        [SerializeField] private GameObject _selectWordRoot;
        [SerializeField] private ChangText _prompt;
        [SerializeField] private CToggle _optionPrefab;
        [SerializeField] private Transform _optionsContent;
        [SerializeField] private ToggleGroup _optionsGroup;

        [Header("Build Sentence")]
        [SerializeField] private GameObject _sentenceRoot;
        [SerializeField] private TMP_Text _translationText;
        [SerializeField] private Transform _displayContent;
        [SerializeField] private Transform _mixContent;
        [SerializeField] private CToggle _displayChipPrefab;
        [SerializeField] private CToggle _emptyPlacePrefab;
        [SerializeField] private CToggle _mixChipPrefab;
        [SerializeField] private ToggleGroup _displayGroup;
        [SerializeField] private ToggleGroup _mixGroup;

        [Header("Footer")]
        [SerializeField] private Button _checkButton;
        [SerializeField] private TMP_Text _checkLabel;
        [SerializeField] private GameObject _feedbackRoot;
        [SerializeField] private DesignStates _feedbackStates;
        [SerializeField] private TMP_Text _feedbackTitle;
        [SerializeField] private TMP_Text _feedbackAnswer;
        [SerializeField] private Button _continueButton;
        [SerializeField] private TMP_Text _continueLabel;

        private readonly List<CToggle> _options = new();
        private Action<int, bool> _onOptionChanged;
        private Action<int, int> _onChipChanged;
        private bool _showChipPhonetics;

        public event Action CheckClicked;
        public event Action ContinueClicked;
        public event Action CloseClicked;
        public event Action PlayClicked;

        private void Awake()
        {
            _checkButton.onClick.AddListener(() => CheckClicked?.Invoke());
            _continueButton.onClick.AddListener(() => ContinueClicked?.Invoke());
            _closeButton.onClick.AddListener(() => CloseClicked?.Invoke());
            _playStopButton.OnClick += () => PlayClicked?.Invoke();
            _panel.gameObject.SetActive(false);
        }

        public void Place(RectTransform area)
        {
            RectTransform parent = (RectTransform)_panel.parent;
            Vector3[] corners = new Vector3[4];
            area.GetWorldCorners(corners);
            Vector2 min = parent.InverseTransformPoint(corners[0]);
            Vector2 max = parent.InverseTransformPoint(corners[2]);

            _panel.anchorMin = _panel.anchorMax = _panel.pivot = new Vector2(0.5f, 0.5f);
            _panel.sizeDelta = max - min;
            _panel.anchoredPosition = (min + max) * 0.5f - parent.rect.center;
        }

        public void Show()
        {
            _panel.gameObject.SetActive(true);
        }

        public void Hide()
        {
            Clear(_optionsContent);
            Clear(_displayContent);
            Clear(_mixContent);
            _options.Clear();
            _panel.gameObject.SetActive(false);
        }

        public void SetVisible(bool visible)
        {
            _canvasGroup.alpha = visible ? 1f : 0f;
        }

        public void ShowBackdrop(Texture texture, Rect uvRect)
        {
            _blurImage.texture = texture;
            _blurImage.uvRect = uvRect;
            _blurImage.gameObject.SetActive(true);
            _scrim.SetActive(true);
        }

        public void ShowScrimOnly()
        {
            _blurImage.texture = null;
            _blurImage.gameObject.SetActive(false);
            _scrim.SetActive(true);
        }

        public void SetLabels(string loading, string check, string next)
        {
            _loadingText.text = loading;
            _checkLabel.text = check;
            _continueLabel.text = next;
        }

        public void ShowLoading()
        {
            _loadingRoot.SetActive(true);
            _selectWordRoot.SetActive(false);
            _sentenceRoot.SetActive(false);
            _feedbackRoot.SetActive(false);
            _checkButton.gameObject.SetActive(false);
            _playStopButton.gameObject.SetActive(false);
            _kindText.text = string.Empty;
        }

        public void ShowSelectWord(string kind, bool showPrompt, string promptText, string promptPhonetics,
            bool showPromptPhonetics, List<OptionData> options, Action<int, bool> onOptionChanged)
        {
            _panelStates.Apply(WordState);
            BeginQuestion(kind);
            _selectWordRoot.SetActive(true);
            _sentenceRoot.SetActive(false);

            _prompt.gameObject.SetActive(showPrompt);
            _prompt.Set(promptText, promptPhonetics);
            _prompt.EnablePhonetic(showPromptPhonetics);

            Clear(_optionsContent);
            _options.Clear();
            _onOptionChanged = onOptionChanged;

            for (int i = 0; i < options.Count; i++)
            {
                int index = i;
                CToggle option = Instantiate(_optionPrefab, _optionsContent);
                option.Set(options[i].Text, options[i].Phonetics, _optionsGroup, isOn => _onOptionChanged(index, isOn));
                option.EnablePhonetics(options[i].ShowPhonetics);
                _options.Add(option);
            }
        }

        public void MarkOptions(int correctIndex, int selectedIndex)
        {
            foreach (CToggle option in _options)
            {
                option.SetInteractable(false);
            }

            _options[correctIndex].SetCorrect(true);
            if (selectedIndex >= 0 && selectedIndex != correctIndex)
            {
                _options[selectedIndex].SetCorrect(false);
            }
        }

        public void ShowSentence(string kind, string translation, List<SequencePhraseData> display,
            List<SequencePhraseData> mix, bool showPhonetics, Action<int, int> onChipChanged)
        {
            _panelStates.Apply(SentenceState);
            BeginQuestion(kind);
            _selectWordRoot.SetActive(false);
            _sentenceRoot.SetActive(true);

            _translationText.gameObject.SetActive(!string.IsNullOrEmpty(translation));
            _translationText.text = translation;
            _onChipChanged = onChipChanged;
            _showChipPhonetics = showPhonetics;

            UpdateSentence(display, mix);
        }

        public void UpdateSentence(List<SequencePhraseData> display, List<SequencePhraseData> mix)
        {
            Clear(_displayContent);
            Clear(_mixContent);

            for (int i = 0; i < display.Count; i++)
            {
                int index = i;
                CToggle chip = Instantiate(display[i].IsPlaceHolder ? _emptyPlacePrefab : _displayChipPrefab, _displayContent);
                chip.Set(display[i].Word.LearnWord, display[i].Word.Phonetics, null, _ => _onChipChanged(index, -1));
                chip.EnablePhonetics(_showChipPhonetics && !display[i].IsPlaceHolder);
                chip.SetGroup(_displayGroup);
                chip.SetInteractable(display[i].IsInteractable);
                chip.SetActive(display[i].IsInteractable);
            }

            for (int i = 0; i < mix.Count; i++)
            {
                int index = i;
                CToggle chip = Instantiate(_mixChipPrefab, _mixContent);
                chip.Set(mix[i].Word.LearnWord, mix[i].Word.Phonetics, null, _ => _onChipChanged(-1, index));
                chip.EnablePhonetics(_showChipPhonetics);
                chip.SetGroup(_mixGroup);
                chip.SetInteractable(mix[i].IsInteractable);
                chip.SetActive(mix[i].IsInteractable);
            }
        }

        public void LockSentence()
        {
            foreach (CToggle chip in _displayContent.GetComponentsInChildren<CToggle>())
            {
                chip.SetInteractable(false);
            }

            foreach (CToggle chip in _mixContent.GetComponentsInChildren<CToggle>())
            {
                chip.SetInteractable(false);
            }
        }

        public void SetCheckEnabled(bool enabled)
        {
            _checkButton.interactable = enabled;
        }

        public void SetSoundPlaying(bool isPlaying)
        {
            _playStopButton.SetPlay(!isPlaying);
        }

        public void ShowFeedback(bool isCorrect, string title, string answer, bool showContinue)
        {
            _checkButton.gameObject.SetActive(false);
            _feedbackRoot.SetActive(true);
            _feedbackStates.Apply(isCorrect ? CorrectState : WrongState);
            _feedbackTitle.text = title;
            _feedbackAnswer.text = answer;
            _continueButton.gameObject.SetActive(showContinue);
        }

        private void BeginQuestion(string kind)
        {
            _loadingRoot.SetActive(false);
            _feedbackRoot.SetActive(false);
            _checkButton.gameObject.SetActive(true);
            _checkButton.interactable = false;
            _playStopButton.gameObject.SetActive(true);
            _playStopButton.SetPlay(true);
            _kindText.text = kind;
        }

        private static void Clear(Transform parent)
        {
            foreach (Transform child in parent)
            {
                if (child.name.StartsWith("#"))
                {
                    continue;
                }

                Destroy(child.gameObject);
            }
        }
    }
}
