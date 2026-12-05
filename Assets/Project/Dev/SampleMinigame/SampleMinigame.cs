#if UNITY_EDITOR || DEVELOPMENT_BUILD
using KruChaang.Games;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Chang.Dev
{
    public class SampleMinigame : MonoBehaviour, IMinigame
    {
        private const string ProductId = "mytharmy.full";
        private const float SquareSpeed = 400f;

        [SerializeField] private RectTransform field;
        [SerializeField] private RectTransform square;
        [SerializeField] private RectTransform questionArea;
        [SerializeField] private TMP_Text counterText;
        [SerializeField] private TMP_Text statusText;
        [SerializeField] private Button[] presetButtons;
        [SerializeField] private Button buyButton;
        [SerializeField] private Button signInButton;
        [SerializeField] private Button storeButton;
        [SerializeField] private Button flushButton;
        [SerializeField] private Button backButton;

        private static readonly QuestionPreset[] Presets =
        {
            new() { Kind = QuestionKind.SelectWord, Prompt = PromptMode.LearnWord, Options = 4, ShowTransliteration = true },
            new() { Kind = QuestionKind.SelectWord, Prompt = PromptMode.Translation, Options = 6, ShowTransliteration = true },
            new() { Kind = QuestionKind.SelectWord, Prompt = PromptMode.SoundOnly, Options = 6, ShowTransliteration = true },
            new() { Kind = QuestionKind.BuildSentence, WordsToPlace = 2, ExtraWords = 0, ShowTransliteration = true, ShowTranslation = true },
            new() { Kind = QuestionKind.BuildSentence, WordsToPlace = 3, ExtraWords = 2, ShowTransliteration = true, ShowTranslation = true },
            new() { Kind = QuestionKind.BuildSentence, WordsToPlace = 3, ExtraWords = 3, ShowTranslation = true },
            new() { Kind = QuestionKind.BuildSentence, WordsToPlace = 4, ExtraWords = 3, ShowTranslation = true },
            new() { Kind = QuestionKind.BuildSentence, WordsToPlace = 4, ExtraWords = 4 }
        };

        [System.Serializable]
        private class SaveData
        {
            public int Counter;
        }

        private IGameHost _host;
        private IQuestionSession _session;
        private int _counter;
        private float _direction = 1f;
        private bool _paused;

        public void Launch(IGameHost host, RectTransform root)
        {
            _host = host;
            _counter = LoadCounter();
            _paused = false;

            for (int i = 0; i < presetButtons.Length; i++)
            {
                QuestionPreset preset = Presets[i];
                presetButtons[i].onClick.AddListener(() => OpenQuestion(preset));
            }

            buyButton.onClick.AddListener(Buy);
            signInButton.onClick.AddListener(host.RequestSignIn);
            storeButton.onClick.AddListener(Store);
            flushButton.onClick.AddListener(host.Save.Flush);
            backButton.onClick.AddListener(host.RequestExit);
            host.Entitlements.Changed += OnEntitlementsChanged;

            Refresh();
            SetStatus(host.Localization.Get("Sample.Title", "Sample"));
        }

        public void SetPaused(bool paused)
        {
            _paused = paused;
        }

        public void End()
        {
            _session?.Close();
            _session = null;
            _host.Entitlements.Changed -= OnEntitlementsChanged;
        }

        private void Update()
        {
            if (_paused || field == null)
            {
                return;
            }

            float half = (field.rect.width - square.rect.width) * 0.5f;
            Vector2 position = square.anchoredPosition;
            position.x += _direction * SquareSpeed * Time.unscaledDeltaTime;

            if (position.x > half)
            {
                position.x = half;
                _direction = -1f;
            }
            else if (position.x < -half)
            {
                position.x = -half;
                _direction = 1f;
            }

            square.anchoredPosition = position;
        }

        private void OpenQuestion(QuestionPreset preset)
        {
            QuestionAvailability availability = _host.Questions.GetAvailability(preset);

            if (!availability.IsAvailable)
            {
                SetStatus($"{availability.State} {availability.MinWords}");
                return;
            }

            _session?.Close();
            _session = _host.Questions.Open(preset, questionArea);

            if (_session == null)
            {
                SetStatus("Nothing opened");
                return;
            }

            _session.Answered += OnAnswered;
            _session.Closed += OnClosed;
            SetStatus($"{preset.Kind} {preset.Prompt}");
        }

        private void OnAnswered(AnswerResult result)
        {
            _counter++;
            Refresh();
            SetStatus(result.IsCorrect ? "Correct" : "Wrong");
        }

        private void OnClosed()
        {
            _session = null;
            SetStatus("Closed");
        }

        private void Buy()
        {
            _host.Entitlements.Purchase(ProductId, result =>
            {
                SetStatus($"Purchase {result}");
                Refresh();
            });
        }

        private void OnEntitlementsChanged(string productId)
        {
            Refresh();
        }

        private void Store()
        {
            _host.Save.Store(new GameSaveSlot
            {
                Version = 1,
                MergeRank = _counter,
                Json = JsonUtility.ToJson(new SaveData { Counter = _counter })
            });
        }

        private int LoadCounter()
        {
            GameSaveSlot slot = _host.Save.Load();
            return string.IsNullOrEmpty(slot.Json) ? 0 : JsonUtility.FromJson<SaveData>(slot.Json).Counter;
        }

        private void Refresh()
        {
            ProductInfo product = _host.Entitlements.GetProduct(ProductId);
            bool owned = _host.Entitlements.Has(ProductId);
            counterText.text = $"Answers: {_counter}   {(owned ? "Owned" : product.PriceText)}";
            signInButton.gameObject.SetActive(product.NeedsSignIn);
        }

        private void SetStatus(string text)
        {
            statusText.text = text;
        }
    }
}
#endif
