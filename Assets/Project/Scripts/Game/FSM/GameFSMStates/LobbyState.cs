using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Chang.Core;
using Chang.Resources;
using Chang.Services;
using Cysharp.Threading.Tasks;
using DMZ.FSM;
using Popup;
using UnityEngine;
using Zenject;
using Debug = DMZ.DebugSystem.DMZLogger;
using SentencesBook = Chang.Core.SentencesBook;
using VocabularyBook = Chang.Core.VocabularyBook;

namespace Chang.FSM
{
    public class LobbyState : ResultStateBase<StateType, GameBus>
    {
        public override StateType Type => StateType.Lobby;
        private Languages Language => _profileService.LearnLanguage;
        private string VocabularyPath => AssetPaths.Addressables.VocabularyPath(Language);
        private string SentencesPath => AssetPaths.Addressables.SentencesPath(Language);
        private string VocabularyBookPath => AssetPaths.Addressables.VocabularyBookPath(Language);
        private string SentencesBookPath => AssetPaths.Addressables.SentencesBookPath(Language);

        [Inject] private readonly LobbyController _lobbyController;
        [Inject] private readonly AddressablesAssetManager _assetManager;
        [Inject] private readonly ProfileService _profileService;
        [Inject] private readonly LocalizationService _localizationService;
        [Inject] private readonly PopupManager _popupManager;

        private LoadingUiController _loadingUiController;
        private CancellationTokenSource _cts;

        public LobbyState(GameBus gameBus, Action<StateType> onStateResult) : base(gameBus, onStateResult)
        {
        }

        public void Init()
        {
            _lobbyController.Init(OnExitState, OnMinigame);
        }

        public override void Enter()
        {
            base.Enter();
            _cts?.Cancel();
            _cts = new CancellationTokenSource();
            EnterAsync().Forget();
        }

        private async UniTask EnterAsync()
        {
            _loadingUiController = _popupManager.ShowLoadingUi(
                new LoadingUiModel(LoadingElements.Background | LoadingElements.Bar | LoadingElements.Percent));
            _loadingUiController.SimulateProgress(2f).Forget();

            bool isLoaded = await _profileService.LoadStoredData(_cts.Token);
            if (!isLoaded)
            {
                // not authenticated, the reboot scene with authorization is loading
                return;
            }

            _localizationService.ApplyProfileLanguage();

            List<UniTask> loads = new()
            {
                LoadVocabularyBookAsync(_cts.Token),
                LoadVocabularyAsync(_cts.Token),
                LoadSentencesBookAsync(_cts.Token),
                LoadSentencesAsync(_cts.Token),
            };

            await UniTask.WhenAll(loads);
            
            if (_loadingUiController != null)
            {
                _loadingUiController.SetPercents(1f);
                _popupManager.DisposePopup(_loadingUiController);
                _loadingUiController = null;
            }

            if (Bus.LobbyTab != MainTabType.None || Bus.OpenGuestSignIn)
            {
                MainTabType tab = Bus.LobbyTab != MainTabType.None ? Bus.LobbyTab : MainTabType.Profile;
                _lobbyController.ReturnToTab(tab, Bus.OpenGuestSignIn);
                Bus.LobbyTab = MainTabType.None;
                Bus.OpenGuestSignIn = false;
            }

            _lobbyController.Enter();

            if (Bus.ReopenMinigame)
            {
                Bus.ReopenMinigame = false;
                OnStateResult.Invoke(StateType.Minigame);
            }
        }

        private async UniTask LoadVocabularyBookAsync(CancellationToken ct)
        {
            string methodName = nameof(LoadVocabularyBookAsync);
            Debug.Log($"[{methodName}] Start");
            DisposableAsset<GoogleSheets.VocabularyBook> asset = await _assetManager
                .LoadAssetAsync<GoogleSheets.VocabularyBook>(VocabularyBookPath, ct);

            if (!asset.Item)
            {
                Debug.LogError($"[{nameof(LobbyState)}] [{methodName}] asset is null, BookKey: {VocabularyBookPath}");
                return;
            }

            if (asset.Item.Sections == null || asset.Item.Sections.Count == 0)
            {
                Debug.LogError(
                    $"[{nameof(LobbyState)}] [{methodName}] no sections in asset, BookKey: {VocabularyBookPath}");
                return;
            }

            VocabularyBook book = GoogleSheetsToCore.GetVocabularyBook(asset.Item);
            Bus.SetVocabularyBook(book);
            asset.Dispose();
            Debug.Log($"[{methodName}] End");
        }

        private async UniTask LoadVocabularyAsync(CancellationToken ct)
        {
            string methodName = nameof(LoadVocabularyAsync);
            Debug.Log($"[{methodName}] Start");

            DisposableAsset<Core.Vocabulary> asset =
                await _assetManager.LoadAssetAsync<Core.Vocabulary>(VocabularyPath, ct);

            if (!asset.Item)
            {
                Debug.LogError($"[{nameof(LobbyState)}] [{methodName}] asset is null, BookKey: " +
                               $"{VocabularyPath}");
                return;
            }

            Dictionary<string, Word> words = asset.Item.Words.ToDictionary(word => word.WordKey, word => word);
            Bus.SetWords(words);
            asset.Dispose();
            Debug.Log($"[{methodName}] End");
        }

        private async UniTask LoadSentencesAsync(CancellationToken ct)
        {
            string methodName = nameof(LoadSentencesAsync);
            Debug.Log($"[{methodName}] Start");
            DisposableAsset<GoogleSheets.SentencesInfo> asset =
                await _assetManager.LoadAssetAsync<GoogleSheets.SentencesInfo>(SentencesPath, ct);

            if (!asset.Item)
            {
                Debug.LogError($"[{nameof(LobbyState)}] [{methodName}] asset is null, BookKey: " +
                               $"{SentencesPath}");
                return;
            }

            List<Sentence> sentences = GoogleSheetsToCore.GetSentences(asset.Item.Sentences);
            Bus.SetSentences(sentences);
            asset.Dispose();
            Debug.Log($"[{methodName}] End");
        }

        private async UniTask LoadSentencesBookAsync(CancellationToken ct)
        {
            string methodName = nameof(LoadSentencesBookAsync);
            Debug.Log($"[{methodName}] Start");
            DisposableAsset<GoogleSheets.SentencesBook> asset = await _assetManager
                .LoadAssetAsync<GoogleSheets.SentencesBook>(SentencesBookPath, ct);

            if (!asset.Item)
            {
                Debug.LogError($"[{nameof(LobbyState)}] [{methodName}] asset is null, BookKey: {SentencesBookPath}");
                return;
            }

            SentencesBook book = GoogleSheetsToCore.GetSentencesBook(asset.Item);
            Bus.SetSentencesBook(book);
            Debug.Log($"[{methodName}] End");
        }

        public override void Exit()
        {
            _lobbyController.Exit();
            _cts?.Cancel();
        }

        private void OnMinigame(string gameId)
        {
            if (Application.isEditor)
            {
                ShowOpenInBuildPopup();
                return;
            }

            Bus.MinigameId = gameId;
            OnStateResult.Invoke(StateType.Minigame);
        }

        private void ShowOpenInBuildPopup()
        {
            var model = new ErrorPopupModel();
            model.LabelText.Value = LocalizationService.Localize("Games.OpenInBuild", "Games open in WebGL and Android builds");
            PopupController<ErrorPopupModel> controller = null;
            model.OnOkClicked += () =>
            {
                if (controller != null)
                    _popupManager.DisposePopup(controller);
            };
            controller = _popupManager.ShowErrorPopup(model);
        }

        private void OnExitState()
        {
            OnStateResult.Invoke(StateType.PlayPages);
        }
    }
}