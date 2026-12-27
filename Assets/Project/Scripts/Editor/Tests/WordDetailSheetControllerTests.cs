using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Threading;
using Chang.Core;
using Chang.Profile;
using Chang.Resources;
using Chang.Services;
using Chang.UI;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.UI;

namespace Chang.Editor.Tests
{
    public class WordDetailSheetControllerTests
    {
        private readonly List<UnityEngine.Object> _created = new();

        private WordDetailSheetView _view;
        private TMP_Text _thaiText;
        private TMP_Text _phoneticsText;
        private TMP_Text _translationText;
        private TMP_Text _masteryText;
        private Image[] _meterSegments;
        private GameObject _historyRoot;
        private TMP_Text _historyText;
        private Image[] _historyDots;
        private PlayStopButton _playBtn;
        private PlayStopButton _playSlowBtn;
        private Button _scrimBtn;
        private Button _grabberBtn;
        private AudioSource _audioSource;

        private GameBus _gameBus;
        private ProfileService _profileService;
        private PlayerProfile _playerProfile;
        private FakeResourcesManager _resourcesManager;
        private WordPathHelper _wordPathHelper;
        private PagesSoundController _soundController;
        private WordDetailSheetController _controller;

        private readonly Color _meterOn = new(0.85f, 0.6f, 0.12f, 1f);
        private readonly Color _meterOff = new(0.96f, 0.93f, 0.87f, 1f);
        private readonly Color _historyCorrect = new(0.08f, 0.57f, 0.42f, 1f);
        private readonly Color _historyWrong = new(0.88f, 0.31f, 0.29f, 1f);

        [SetUp]
        public void SetUp()
        {
            _view = CreateView();
            _audioSource = CreateGo("AudioSource").AddComponent<AudioSource>();

            _gameBus = new GameBus();
            _gameBus.SetWords(new Dictionary<string, Word>());
            _gameBus.SetSentences(new List<Sentence>());

            _playerProfile = new PlayerProfile();
            _playerProfile.ProfileData = new ProfileData { LearnLanguage = Languages.Thai, NativeLanguage = Languages.English };
            _playerProfile.VocabularyProgressDict[Languages.Thai] = new ProgressData<VocabularyQuestLog>();
            _playerProfile.SentencesProgressDict[Languages.Thai] = new ProgressData<SentenceQuestLog>();

            _profileService = (ProfileService)FormatterServices.GetUninitializedObject(typeof(ProfileService));
            typeof(ProfileService)
                .GetField("_playerProfile", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(_profileService, _playerProfile);

            _resourcesManager = new FakeResourcesManager();
            _wordPathHelper = new WordPathHelper();
            _soundController = new PagesSoundController(_audioSource);

            _controller = new WordDetailSheetController(
                _view,
                _gameBus,
                _profileService,
                _resourcesManager,
                _wordPathHelper,
                _soundController);
        }

        [TearDown]
        public void TearDown()
        {
            _controller?.Dispose();
            _soundController?.Dispose();
            foreach (UnityEngine.Object obj in _created)
            {
                if (obj != null)
                {
                    UnityEngine.Object.DestroyImmediate(obj);
                }
            }

            _created.Clear();
        }

        [Test]
        public void OpenWord_DisplaysTextMasteryAndCapsHistoryAtSeven()
        {
            const string wordKey = "Thai/Vocabulary/Food/Rice";
            _gameBus.Words[wordKey] = new Word
            {
                Key = "Rice",
                WordKey = wordKey,
                SoundKey = wordKey,
                LearnWord = "ข้าว",
                Phonetics = "khao",
                DefaultTranslation = "rice"
            };

            bool[] outcomes = { false, false, false, true, false, true, true, false, true, true };
            var log = new VocabularyQuestLog(wordKey) { Mark = 6 };
            foreach (bool outcome in outcomes)
            {
                log.Log.Enqueue(new LogUnit(DateTime.UtcNow, outcome, false));
            }

            _playerProfile.VocabularyProgress.Log[wordKey] = log;

            _controller.OpenWord(wordKey);

            Assert.IsTrue(_view.gameObject.activeSelf);
            Assert.AreEqual("ข้าว", _thaiText.text);
            Assert.IsTrue(_phoneticsText.gameObject.activeSelf);
            Assert.AreEqual("khao", _phoneticsText.text);
            Assert.AreEqual("rice", _translationText.text);
            Assert.AreEqual("Mastery 6 / 10", _masteryText.text);

            for (int i = 0; i < 10; i++)
            {
                Assert.AreEqual(i < 6 ? _meterOn : _meterOff, _meterSegments[i].color);
            }

            Assert.IsTrue(_historyRoot.activeSelf);
            Assert.AreEqual("Last 7 answers", _historyText.text);
            bool[] expected = outcomes.Skip(3).ToArray();
            for (int i = 0; i < 7; i++)
            {
                Assert.IsTrue(_historyDots[i].gameObject.activeSelf);
                Assert.AreEqual(expected[i] ? _historyCorrect : _historyWrong, _historyDots[i].color);
            }
        }

        [Test]
        public void OpenWord_WithEmptyHistory_HidesHistoryRoot()
        {
            const string wordKey = "Thai/Vocabulary/Food/Water";
            _gameBus.Words[wordKey] = new Word
            {
                Key = "Water",
                WordKey = wordKey,
                LearnWord = "น้ำ",
                Phonetics = "nam",
                DefaultTranslation = "water"
            };
            _playerProfile.VocabularyProgress.Log[wordKey] = new VocabularyQuestLog(wordKey) { Mark = 2 };

            _controller.OpenWord(wordKey);

            Assert.IsTrue(_view.gameObject.activeSelf);
            Assert.IsFalse(_historyRoot.activeSelf);
            Assert.AreEqual("Mastery 2 / 10", _masteryText.text);
        }

        [Test]
        public void OpenSentence_HidesPhoneticsAndSlowButton_AndJoinsWords()
        {
            const string w1 = "Thai/Vocabulary/Food/Drink";
            const string w2 = "Thai/Vocabulary/Food/Water";
            const string sKey = "Thai/Sentences/Food/Drink_water";

            _gameBus.Words[w1] = new Word { Key = "Drink", WordKey = w1, LearnWord = "ดื่ม", DefaultTranslation = "drink" };
            _gameBus.Words[w2] = new Word { Key = "Water", WordKey = w2, LearnWord = "น้ำ", DefaultTranslation = "water" };
            _gameBus.Sentences[sKey] = new Sentence
            {
                Key = "Drink_water",
                SentenceKey = sKey,
                DefaultTranslation = "Drink water",
                SentenceWords = new List<SentenceWord>
                {
                    new() { WordKey = w1 },
                    new() { WordKey = w2 }
                }
            };

            var log = new SentenceQuestLog(sKey) { Mark = 4 };
            log.Log.Enqueue(new LogUnit(DateTime.UtcNow, true, false));
            _playerProfile.SentencesProgress.Log[sKey] = log;

            _controller.OpenSentence(sKey);

            Assert.IsTrue(_view.gameObject.activeSelf);
            Assert.AreEqual("ดื่มน้ำ", _thaiText.text);
            Assert.IsFalse(_phoneticsText.gameObject.activeSelf);
            Assert.IsFalse(_playSlowBtn.gameObject.activeSelf);
            Assert.AreEqual("Mastery 4 / 10", _masteryText.text);
            Assert.AreEqual("Last 1 answers", _historyText.text);
            Assert.IsTrue(_historyDots[0].gameObject.activeSelf);
            Assert.IsFalse(_historyDots[1].gameObject.activeSelf);
        }

        [Test]
        public void Close_CancelsInFlightAudioLoadAndDisposesReturnedAsset()
        {
            const string wordKey = "Thai/Vocabulary/Food/Tea";
            _gameBus.Words[wordKey] = new Word
            {
                Key = "Tea",
                WordKey = wordKey,
                SoundKey = wordKey,
                LearnWord = "ชา",
                Phonetics = "cha",
                DefaultTranslation = "tea"
            };
            _playerProfile.VocabularyProgress.Log[wordKey] = new VocabularyQuestLog(wordKey) { Mark = 3 };

            string normalPath = _wordPathHelper.GetSoundPath(wordKey);
            var tcs = new UniTaskCompletionSource<DisposableAsset<AudioClip>>();
            var clip = CreateClip("Tea");
            var asset = new DisposableAsset<AudioClip>(clip);

            _resourcesManager.Existing.Add(normalPath);
            _resourcesManager.Pending[normalPath] = tcs;

            _controller.OpenWord(wordKey);
            Assert.IsTrue(_view.gameObject.activeSelf);

            _controller.Close();
            Assert.IsFalse(_view.gameObject.activeSelf);

            tcs.TrySetResult(asset);

            Assert.IsTrue(asset.IsDisposed);
            Assert.IsNull(_audioSource.clip);
        }

        [Test]
        public void CloseAndReopen_DisposesLoadedAssetsAndUnregistersListener()
        {
            const string wordKey1 = "Thai/Vocabulary/Food/Coffee";
            const string wordKey2 = "Thai/Vocabulary/Food/Milk";

            _gameBus.Words[wordKey1] = new Word { Key = "Coffee", WordKey = wordKey1, SoundKey = wordKey1, LearnWord = "กาแฟ", Phonetics = "kafae", DefaultTranslation = "coffee" };
            _gameBus.Words[wordKey2] = new Word { Key = "Milk", WordKey = wordKey2, SoundKey = wordKey2, LearnWord = "นม", Phonetics = "nom", DefaultTranslation = "milk" };
            _playerProfile.VocabularyProgress.Log[wordKey1] = new VocabularyQuestLog(wordKey1) { Mark = 5 };
            _playerProfile.VocabularyProgress.Log[wordKey2] = new VocabularyQuestLog(wordKey2) { Mark = 7 };

            string path1 = _wordPathHelper.GetSoundPath(wordKey1);
            string slowPath1 = _wordPathHelper.GetSlowSoundPath(wordKey1);
            string path2 = _wordPathHelper.GetSoundPath(wordKey2);

            var asset1 = new DisposableAsset<AudioClip>(CreateClip("Coffee"));
            var slowAsset1 = new DisposableAsset<AudioClip>(CreateClip("Coffee"));
            var asset2 = new DisposableAsset<AudioClip>(CreateClip("Milk"));

            _resourcesManager.Existing.Add(path1);
            _resourcesManager.Existing.Add(slowPath1);
            _resourcesManager.Existing.Add(path2);
            _resourcesManager.Immediate[path1] = asset1;
            _resourcesManager.Immediate[slowPath1] = slowAsset1;
            _resourcesManager.Immediate[path2] = asset2;

            _controller.OpenWord(wordKey1);
            Assert.IsFalse(asset1.IsDisposed);
            Assert.IsFalse(slowAsset1.IsDisposed);
            Assert.IsTrue(_playBtn.gameObject.activeSelf);
            Assert.IsTrue(_playSlowBtn.gameObject.activeSelf);
            Assert.AreEqual(1, GetListenerCount(_soundController, "Coffee"));

            _controller.OpenWord(wordKey2);
            Assert.IsTrue(asset1.IsDisposed);
            Assert.IsTrue(slowAsset1.IsDisposed);
            Assert.IsFalse(asset2.IsDisposed);
            Assert.AreEqual(0, GetListenerCount(_soundController, "Coffee"));
            Assert.AreEqual(1, GetListenerCount(_soundController, "Milk"));

            _controller.Dispose();
            Assert.IsTrue(asset2.IsDisposed);
            Assert.AreEqual(0, GetListenerCount(_soundController, "Milk"));
            Assert.IsFalse(_view.gameObject.activeSelf);
        }

        [Test]
        public void SwitchNormalToSlow_WhilePlaying_KeepsSlowButtonPlaying()
        {
            const string wordKey = "Thai/Vocabulary/Food/Soup";
            _gameBus.Words[wordKey] = new Word
            {
                Key = "Soup",
                WordKey = wordKey,
                SoundKey = wordKey,
                LearnWord = "ซุป",
                Phonetics = "sup",
                DefaultTranslation = "soup"
            };
            _playerProfile.VocabularyProgress.Log[wordKey] = new VocabularyQuestLog(wordKey) { Mark = 5 };

            string normalPath = _wordPathHelper.GetSoundPath(wordKey);
            string slowPath = _wordPathHelper.GetSlowSoundPath(wordKey);
            var normalAsset = new DisposableAsset<AudioClip>(CreateClip("Soup"));
            var slowAsset = new DisposableAsset<AudioClip>(CreateClip("Soup"));

            _resourcesManager.Existing.Add(normalPath);
            _resourcesManager.Existing.Add(slowPath);
            _resourcesManager.Immediate[normalPath] = normalAsset;
            _resourcesManager.Immediate[slowPath] = slowAsset;

            _controller.OpenWord(wordKey);

            var playIcon = _playBtn.transform.Find("PlayIcon").gameObject;
            var slowPlayIcon = _playSlowBtn.transform.Find("PlayIcon").gameObject;

            InvokeViewClick(_view, "OnPlayNormalClick");
            _view.SetActiveSoundPlaying(true);
            Assert.IsFalse(playIcon.activeSelf);
            Assert.IsTrue(slowPlayIcon.activeSelf);

            InvokeViewClick(_view, "OnPlaySlowClick");
            _view.SetActiveSoundPlaying(false);
            _view.SetActiveSoundPlaying(true);
            Assert.IsTrue(playIcon.activeSelf);
            Assert.IsFalse(slowPlayIcon.activeSelf);
        }

        [Test]
        public void OpenSentence_LoadsAndDeduplicatesAudio_AndDisposesOnClose()
        {
            const string w1 = "Thai/Vocabulary/Food/Very";
            const string w2 = "Thai/Vocabulary/Food/Good";
            const string sKey = "Thai/Sentences/Food/Very_good";

            _gameBus.Words[w1] = new Word { Key = "Very", WordKey = w1, SoundKey = w1, LearnWord = "มาก", DefaultTranslation = "very" };
            _gameBus.Words[w2] = new Word { Key = "Good", WordKey = w2, SoundKey = w2, LearnWord = "ดี", DefaultTranslation = "good" };
            _gameBus.Sentences[sKey] = new Sentence
            {
                Key = "Very_good",
                SentenceKey = sKey,
                DefaultTranslation = "Very very good",
                SentenceWords = new List<SentenceWord>
                {
                    new() { WordKey = w1 },
                    new() { WordKey = w1 },
                    new() { WordKey = w2 }
                }
            };
            _playerProfile.SentencesProgress.Log[sKey] = new SentenceQuestLog(sKey) { Mark = 3 };

            string path1 = _wordPathHelper.GetSoundPath(w1);
            string path2 = _wordPathHelper.GetSoundPath(w2);
            var asset1 = new DisposableAsset<AudioClip>(CreateClip("Very"));
            var asset2 = new DisposableAsset<AudioClip>(CreateClip("Good"));

            _resourcesManager.Existing.Add(path1);
            _resourcesManager.Existing.Add(path2);
            _resourcesManager.Immediate[path1] = asset1;
            _resourcesManager.Immediate[path2] = asset2;

            _controller.OpenSentence(sKey);

            Assert.AreEqual(2, _resourcesManager.LoadCalls);
            Assert.IsTrue(_playBtn.gameObject.activeSelf);
            Assert.IsFalse(_playSlowBtn.gameObject.activeSelf);
            Assert.IsFalse(asset1.IsDisposed);
            Assert.IsFalse(asset2.IsDisposed);

            _controller.Close();
            Assert.IsTrue(asset1.IsDisposed);
            Assert.IsTrue(asset2.IsDisposed);
        }

        [Test]
        public void OpenWord_EmptyPhonetics_HidesPhoneticsText()
        {
            const string wordKey = "Thai/Vocabulary/Food/Salt";
            _gameBus.Words[wordKey] = new Word
            {
                Key = "Salt",
                WordKey = wordKey,
                LearnWord = "เกลือ",
                Phonetics = "",
                DefaultTranslation = "salt"
            };
            _playerProfile.VocabularyProgress.Log[wordKey] = new VocabularyQuestLog(wordKey) { Mark = 1 };

            _controller.OpenWord(wordKey);

            Assert.IsTrue(_view.gameObject.activeSelf);
            Assert.IsFalse(_phoneticsText.gameObject.activeSelf);
        }

        [Test]
        public void Open_WithNullKey_DoesNotThrow()
        {
            Assert.DoesNotThrow(() => _controller.OpenWord(null));
            Assert.DoesNotThrow(() => _controller.OpenSentence(null));
            Assert.IsFalse(_view.gameObject.activeSelf);
        }

        private WordDetailSheetView CreateView()
        {
            GameObject root = CreateGo("WordDetailSheetView");
            root.SetActive(false);

            _thaiText = CreateText("Thai", root.transform);
            _phoneticsText = CreateText("Phonetics", root.transform);
            _translationText = CreateText("Translation", root.transform);
            _masteryText = CreateText("MasteryText", root.transform);

            _meterSegments = new Image[10];
            for (int i = 0; i < 10; i++)
            {
                _meterSegments[i] = CreateGo($"seg{i + 1}", root.transform).AddComponent<Image>();
            }

            _historyRoot = CreateGo("HistoryRoot", root.transform);
            _historyText = CreateText("HistoryText", _historyRoot.transform);
            _historyDots = new Image[7];
            for (int i = 0; i < 7; i++)
            {
                _historyDots[i] = CreateGo($"h{i}", _historyRoot.transform).AddComponent<Image>();
            }

            _playBtn = CreatePlayStop("Play", root.transform);
            _playSlowBtn = CreatePlayStop("PlaySlow", root.transform);
            _scrimBtn = CreateGo("Scrim", root.transform).AddComponent<Button>();
            _grabberBtn = CreateGo("Grabber", root.transform).AddComponent<Button>();

            var view = root.AddComponent<WordDetailSheetView>();
            SetField(view, "thaiText", _thaiText);
            SetField(view, "phoneticsText", _phoneticsText);
            SetField(view, "translationText", _translationText);
            SetField(view, "masteryText", _masteryText);
            SetField(view, "meterSegments", _meterSegments);
            SetField(view, "meterOnColor", _meterOn);
            SetField(view, "meterOffColor", _meterOff);
            SetField(view, "historyRoot", _historyRoot);
            SetField(view, "historyText", _historyText);
            SetField(view, "historyDots", _historyDots);
            SetField(view, "historyCorrectColor", _historyCorrect);
            SetField(view, "historyWrongColor", _historyWrong);
            SetField(view, "playBtn", _playBtn);
            SetField(view, "playSlowBtn", _playSlowBtn);
            SetField(view, "scrimCloseBtn", _scrimBtn);
            SetField(view, "grabberCloseBtn", _grabberBtn);
            return view;
        }

        private GameObject CreateGo(string name, Transform parent = null)
        {
            var go = new GameObject(name);
            if (parent != null)
            {
                go.transform.SetParent(parent, false);
            }

            _created.Add(go);
            return go;
        }

        private TMP_Text CreateText(string name, Transform parent)
        {
            return CreateGo(name, parent).AddComponent<TextMeshProUGUI>();
        }

        private PlayStopButton CreatePlayStop(string name, Transform parent)
        {
            GameObject go = CreateGo(name, parent);
            var btn = go.AddComponent<Button>();
            var playObj = CreateGo("PlayIcon", go.transform);
            var control = go.AddComponent<PlayStopButton>();
            SetField(control, "button", btn);
            SetField(control, "playObject", playObj);
            return control;
        }

        private AudioClip CreateClip(string name)
        {
            AudioClip clip = AudioClip.Create(name, 4410, 1, 44100, false);
            _created.Add(clip);
            return clip;
        }

        private static void SetField(object target, string name, object value)
        {
            FieldInfo field = null;
            for (Type type = target.GetType(); type != null && field == null; type = type.BaseType)
            {
                field = type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
            }

            Assert.IsNotNull(field, $"Field '{name}' not found on {target.GetType().Name}");
            field.SetValue(target, value);
        }

        private static int GetListenerCount(PagesSoundController controller, string clipName)
        {
            var dict = (Dictionary<string, DMZ.Events.DMZState<bool>>)typeof(PagesSoundController)
                .GetField("_listeners", BindingFlags.Instance | BindingFlags.NonPublic)
                .GetValue(controller);
            if (!dict.TryGetValue(clipName, out var state))
            {
                return 0;
            }

            var subscribers = (List<Action<bool>>)typeof(DMZ.Events.DMZState<bool>)
                .GetField("_subscribers", BindingFlags.Instance | BindingFlags.NonPublic)
                .GetValue(state);
            return subscribers.Count;
        }

        private static void InvokeViewClick(WordDetailSheetView view, string methodName)
        {
            MethodInfo method = typeof(WordDetailSheetView).GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(method, methodName);
            method.Invoke(view, null);
        }

        private sealed class FakeResourcesManager : IResourcesManager
        {
            public readonly HashSet<string> Existing = new();
            public readonly Dictionary<string, DisposableAsset<AudioClip>> Immediate = new();
            public readonly Dictionary<string, UniTaskCompletionSource<DisposableAsset<AudioClip>>> Pending = new();
            public int LoadCalls;

            public bool IsAssetExists(string key) => Existing.Contains(key);

            public T LoadAssetSync<T>(AssetReference key) where T : UnityEngine.Object => null;

            public T LoadAssetSync<T>(string key) where T : UnityEngine.Object => null;

            public UniTask<DisposableAsset<T>> LoadAssetAsync<T>(string key, CancellationToken ct = default, IProgress<float> progress = null)
                where T : UnityEngine.Object
            {
                LoadCalls++;
                if (typeof(T) == typeof(AudioClip))
                {
                    if (Pending.TryGetValue(key, out var tcs))
                    {
                        return WaitAsync<T>(tcs.Task);
                    }

                    if (Immediate.TryGetValue(key, out var asset))
                    {
                        return UniTask.FromResult(asset as DisposableAsset<T>);
                    }
                }

                return UniTask.FromResult(DisposableAsset<T>.Empty());
            }

            private static async UniTask<DisposableAsset<T>> WaitAsync<T>(UniTask<DisposableAsset<AudioClip>> task) where T : class
            {
                DisposableAsset<AudioClip> result = await task;
                return result as DisposableAsset<T>;
            }

            public Sprite LoadMissingSprite() => null;

            public void Dispose()
            {
            }
        }
    }
}
