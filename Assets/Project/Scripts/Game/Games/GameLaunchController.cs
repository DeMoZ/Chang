using System;
using System.Threading;
using Assets.SimpleLocalization.Scripts;
using Chang.Games.Contracts;
using Chang.Games.Surfaces;
using Chang.Resources;
using Chang.Services;
using Cysharp.Threading.Tasks;
using Popup;
using UnityEngine;
using Zenject;
using Debug = DMZ.DebugSystem.DMZLogger;

namespace Chang.Games
{
    public class GameLaunchController
    {
        private const float ReadyTimeoutSeconds = 20f;

        private readonly PopupManager _popupManager;
        private readonly ProfileService _profileService;
        private readonly GameTokenProvider _tokenProvider;
        private readonly HostPause _hostPause = new();

        private IGameSurface _surface;
        private GameBridge _bridge;
        private CancellationTokenSource _cts;
        private Action<MainTabType> _onClosed;
        private bool _isLaunched;
        private bool _isMuted;

        [Inject]
        public GameLaunchController(PopupManager popupManager, ProfileService profileService, GameTokenProvider tokenProvider)
        {
            _popupManager = popupManager;
            _profileService = profileService;
            _tokenProvider = tokenProvider;
        }

        public void Launch(GameCatalogEntry entry, Action<MainTabType> onClosed)
        {
            _onClosed = onClosed;
            _cts = new CancellationTokenSource();
            LaunchAsync(entry, _cts.Token).Forget();
        }

        public void Cancel()
        {
            Teardown();
        }

        private async UniTaskVoid LaunchAsync(GameCatalogEntry entry, CancellationToken ct)
        {
            if (Application.platform == RuntimePlatform.WebGLPlayer && entry.WebLaunchMode == "navigate")
            {
                await NavigateAsync(entry, ct);
                return;
            }

            IGameSurface surface = CreateSurface(entry);
            if (surface == null)
            {
                OnCrashed();
                return;
            }

            _surface = surface;
            _bridge = new GameBridge(surface.Send, message => Debug.Log(message));
            _bridge.Ready += OnReady;
            _bridge.AuthRefreshRequested += OnAuthRefreshRequested;
            _bridge.ExitRequested += OnExitRequested;
            _bridge.PurchaseRequested += OnPurchaseRequested;
            _bridge.SigninRequested += OnSigninRequested;
            surface.MessageReceived += _bridge.Receive;
            surface.BackPressed += OnBackPressed;
            surface.Crashed += OnCrashed;
            surface.VisibilityChanged += OnVisibilityChanged;
            if (Application.platform == RuntimePlatform.Android)
                Application.focusChanged += OnFocusChanged;

            _isMuted = AudioListener.pause || AudioListener.volume <= 0f;
            _hostPause.Pause();
            surface.Open(entry.Url);
            if (_surface == null)
                return;

            bool isCanceled = await UniTask.Delay(TimeSpan.FromSeconds(ReadyTimeoutSeconds), DelayType.Realtime, cancellationToken: ct)
                .SuppressCancellationThrow();
            if (!isCanceled && !_isLaunched && _surface != null)
            {
                Debug.LogWarning($"[{nameof(GameLaunchController)}] [{nameof(LaunchAsync)}] Ready timeout");
                OnCrashed();
            }
        }

        private async UniTask NavigateAsync(GameCatalogEntry entry, CancellationToken ct)
        {
            try
            {
                await _profileService.SaveProgressAsync(ct);
                string token = await _tokenProvider.GetFreshTokenAsync();
                var surface = new NavigateGameSurface
                {
                    Token = token,
                    Env = AppEnvironment.Current,
                    ReturnUrl = GameUrls.BuildReturnUrl(GamePlatform.GetPageUrl()),
                };
                _surface = surface;
                surface.Crashed += OnCrashed;
                surface.Open(entry.Url);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[{nameof(GameLaunchController)}] [{nameof(NavigateAsync)}] Navigate failed: {e.GetType().Name}");
                OnCrashed();
            }
        }

        private IGameSurface CreateSurface(GameCatalogEntry entry)
        {
            switch (Application.platform)
            {
                case RuntimePlatform.WebGLPlayer:
                    return new IframeGameSurface();
                case RuntimePlatform.Android:
                    return CreateAndroidSurface();
                default:
                    return null;
            }
        }

        private static IGameSurface CreateAndroidSurface()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            return new AndroidWebViewGameSurface();
#else
            return null;
#endif
        }

        private async void OnReady(ReadyPayload ready)
        {
            if (_isLaunched || _bridge == null)
                return;

            _isLaunched = true;
            GameBridge bridge = _bridge;
            try
            {
                string token = await _tokenProvider.GetFreshTokenAsync();
                bool isGuest = await _tokenProvider.IsGuestAsync();
                if (_bridge != bridge)
                    return;

                bridge.SendLaunch(GameLaunchPayload.Build(
                    token,
                    AppEnvironment.Current,
                    AppEnvironment.BackendUrl,
                    AppEnvironment.ContentUrl,
                    GameLanguageCodes.Get(LocalizationManager.Language),
                    GameLanguageCodes.Get(_profileService.LearnLanguage.ToString()),
                    GamePlatform.Detect(),
                    GameLaunchPayload.CurrentSafeArea(),
                    _isMuted,
                    isGuest));
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[{nameof(GameLaunchController)}] [{nameof(OnReady)}] Launch failed: {e.GetType().Name}");
                OnCrashed();
            }
        }

        private async void OnAuthRefreshRequested(string requestId)
        {
            GameBridge bridge = _bridge;
            string token = null;
            try
            {
                token = await _tokenProvider.GetFreshTokenAsync();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[{nameof(GameLaunchController)}] [{nameof(OnAuthRefreshRequested)}] Token refresh failed: {e.GetType().Name}");
            }

            if (_bridge != bridge || bridge == null)
                return;

            if (string.IsNullOrEmpty(token))
                bridge.SendError("auth-failed", "The token could not be refreshed", requestId);
            else
                bridge.SendAuthToken(requestId, token);
        }

        private void OnPurchaseRequested(string requestId, string productId)
        {
            _bridge?.SendPurchaseResult(requestId, PurchaseResults.NotAvailable);
        }

        private void OnSigninRequested() => Close(MainTabType.Profile);

        private void OnExitRequested(ExitPayload payload) => Close(MainTabType.Games);

        private void OnBackPressed() => Close(MainTabType.Games);

        private void OnCrashed()
        {
            Close(MainTabType.Games, LocalizationService.Localize("Games.LoadFailed", "The game could not be loaded"));
        }

        private void OnFocusChanged(bool hasFocus)
        {
            if (_bridge == null || !_isLaunched)
                return;

            if (hasFocus)
                _bridge.SendResume();
            else
                _bridge.SendPause();
        }

        private void OnVisibilityChanged(bool isVisible)
        {
            if (_bridge == null || !_isLaunched)
                return;

            if (isVisible)
                _bridge.SendResume();
            else
                _bridge.SendPause();
        }

        private void Close(MainTabType tab, string errorMessage = null)
        {
            Action<MainTabType> onClosed = _onClosed;
            Teardown();

            if (errorMessage != null)
                ShowError(errorMessage);

            onClosed?.Invoke(tab);
        }

        private void Teardown()
        {
            _onClosed = null;
            _cts?.Cancel();
            _cts?.Dispose();
            _cts = null;
            Application.focusChanged -= OnFocusChanged;

            IGameSurface surface = _surface;
            GameBridge bridge = _bridge;
            _surface = null;
            _bridge = null;
            _isLaunched = false;

            if (surface != null)
            {
                surface.Crashed -= OnCrashed;
                surface.BackPressed -= OnBackPressed;
                surface.VisibilityChanged -= OnVisibilityChanged;
                if (bridge != null)
                    surface.MessageReceived -= bridge.Receive;

                surface.Close();
            }

            _hostPause.Resume();
        }

        private void ShowError(string message)
        {
            var model = new ErrorPopupModel();
            model.LabelText.Value = message;
            PopupController<ErrorPopupModel> controller = null;
            model.OnOkClicked += () =>
            {
                if (controller != null && _popupManager != null)
                    _popupManager.DisposePopup(controller);
            };
            controller = _popupManager.ShowErrorPopup(model);
        }
    }
}
