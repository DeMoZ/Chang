using System;
using System.Threading;
using Chang.Resources;
using Chang.Services;
using Cysharp.Threading.Tasks;
using DMZ.DebugSystem;
using Popup;
using UnityEngine;
using UnityEngine.SceneManagement;
using Zenject;

namespace Chang
{
    public class Reboot : IInitializable, IDisposable
    {
        private readonly AddressablesDownloader _assetDownloader;
        private readonly AuthorizationService _authorizationService;
        private readonly BuildVersionCheckService _buildVersionCheckService;
        private readonly PopupManager _popupManager;

        private CancellationTokenSource _cts;
        private PopupController<RetryPopupModel> _retryPopupController;
        private PopupController<UpdatePopupModel> _updatePopupController;

        [Inject]
        public Reboot(
            AddressablesDownloader addressablesDownloader,
            AuthorizationService authorizationService,
            BuildVersionCheckService buildVersionCheckService,
            PopupManager popupManager)
        {
            _assetDownloader = addressablesDownloader;
            _authorizationService = authorizationService;
            _buildVersionCheckService = buildVersionCheckService;
            _popupManager = popupManager;
        }

        public void Initialize()
        {
            LoadingSequenceAsync().Forget();
        }

        public void Dispose()
        {
            _cts?.Cancel();
            _cts?.Dispose();
            CloseRetryPopup();
            CloseUpdatePopup();
        }

        public async UniTaskVoid LoadingSequenceAsync()
        {
            DMZLogger.Log($"{nameof(LoadingSequenceAsync)}: Start");

            // todo chang on every step need to emulate error with disposing everything that supposed to
            try
            {
                _cts?.Cancel();
                _cts?.Dispose();

                _cts = new CancellationTokenSource();
                var loadingModel = new LoadingUiModel(LoadingElements.Background | LoadingElements.Bar | LoadingElements.Percent);
                var loadingUiController = _popupManager.ShowLoadingUi(loadingModel);
                loadingUiController.SimulateProgress(2f, from: 0, to: 0.1f).Forget();

                BuildVersionCheckResult versionCheck = await _buildVersionCheckService.CheckAsync(_cts.Token);
                if (versionCheck.IsMismatch)
                {
                    loadingUiController.SetPercents(0);
                    _popupManager.ShowLoadingUi(new LoadingUiModel(LoadingElements.Background));
                    ShowUpdatePopup(versionCheck.StoreUrl);
                    return;
                }

                //1 download addressables Base

                await _assetDownloader.PreloadAtGameStartAsync(percent => { loadingUiController.SetPercents(percent); }, _cts.Token);
                loadingUiController.SetPercents(1);

                //2 authorization   
                await _authorizationService.AuthenticateAsync();

                DMZLogger.Log($"{nameof(LoadingSequenceAsync)}: Finish");
                SceneManager.LoadScene(ProjectConstants.GAME_SCENE);
                _popupManager.DisposePopup(loadingUiController);
            }
            catch (OperationCanceledException)
            {
                DMZLogger.Log($"{nameof(LoadingSequenceAsync)}: Cancelled");
            }
            catch (Exception e)
            {
                DMZLogger.LogError(e, $"{nameof(LoadingSequenceAsync)}: Failed");
                ShowRetryPopup();
            }
        }

        private void ShowRetryPopup()
        {
            var model = new RetryPopupModel();
            model.LabelText.Value = "Failed to load the game. Check the internet connection and try again.";
            model.OnRetryClicked += OnRetryClicked;
            _retryPopupController = _popupManager.ShowRetryPopup(model);
        }

        private void OnRetryClicked()
        {
            CloseRetryPopup();
            LoadingSequenceAsync().Forget();
        }

        private void CloseRetryPopup()
        {
            if (_retryPopupController == null)
            {
                return;
            }

            _popupManager.DisposePopup(_retryPopupController);
            _retryPopupController = null;
        }

        private void ShowUpdatePopup(string storeUrl)
        {
            CloseUpdatePopup();

            var model = new UpdatePopupModel
            {
                HasStoreUrl = !string.IsNullOrEmpty(storeUrl),
            };
            model.LabelText.Value = LocalizationService.Localize(
                "Lobby.Popup.Update.Message",
                "A new version of KruChaang is available. Please update the app to continue.");

            if (model.HasStoreUrl)
            {
                model.OnUpdateClicked += () => Application.OpenURL(storeUrl);
            }

            _updatePopupController = _popupManager.ShowUpdatePopup(model);
        }

        private void CloseUpdatePopup()
        {
            if (_updatePopupController == null)
            {
                return;
            }

            _popupManager.DisposePopup(_updatePopupController);
            _updatePopupController = null;
        }
    }
}