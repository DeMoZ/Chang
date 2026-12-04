using System;
using System.Linq;
using System.Threading;
using Chang.Resources;
using Chang.Services;
using Cysharp.Threading.Tasks;
using KruChaang.Games;
using Popup;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using Zenject;
using Debug = DMZ.DebugSystem.DMZLogger;

namespace Chang.Games
{
    public class MinigameHostController : ITickable, IDisposable
    {
        private readonly MinigameRoot _root;
        private readonly ChangGameHost _host;
        private readonly QuestionService _questionService;
        private readonly PopupManager _popupManager;
        private readonly AddressablesDownloader _downloader;
        private readonly GamesCatalog _catalog;

        private CancellationTokenSource _cts;
        private Action<bool> _onFinished;
        private IMinigame _minigame;
        private GameObject _instance;
        private bool _isRunning;

        [Inject]
        public MinigameHostController(MinigameRoot root, ChangGameHost host, QuestionService questionService,
            PopupManager popupManager, AddressablesDownloader downloader, GamesCatalog catalog)
        {
            _root = root;
            _host = host;
            _questionService = questionService;
            _popupManager = popupManager;
            _downloader = downloader;
            _catalog = catalog;
        }

        public void Dispose()
        {
            Stop();
        }

        public void Tick()
        {
            if (_isRunning)
            {
                _host.SaveService.Tick(Time.unscaledDeltaTime);
            }
        }

        public void Enter(string gameId, Action<bool> onFinished)
        {
            _onFinished = onFinished;
            _cts = new CancellationTokenSource();
            EnterAsync(gameId, _cts.Token).Forget();
        }

        public void Stop()
        {
            _cts?.Cancel();
            _cts?.Dispose();
            _cts = null;

            if (_instance == null && !_isRunning)
            {
                return;
            }

            if (_isRunning)
            {
                Application.focusChanged -= OnFocusChanged;
                _host.ExitRequested -= OnExitRequested;
                _host.SignInRequested -= OnSignInRequested;
                _isRunning = false;
                _minigame.End();
                _host.SaveService.Flush();
                _host.End();
            }

            _questionService.CloseSession();

            if (_instance != null)
            {
                Addressables.ReleaseInstance(_instance);
                _instance = null;
            }

            _minigame = null;
        }

        private async UniTaskVoid EnterAsync(string gameId, CancellationToken ct)
        {
            string methodName = nameof(EnterAsync);
            LoadingUiController loading = _popupManager.ShowLoadingUi(
                new LoadingUiModel(LoadingElements.Background | LoadingElements.Bar | LoadingElements.Percent));
            loading.SetPercents(0);

            try
            {
                MinigameDefinition definition = FindDefinition(gameId);
                await _downloader.PreloadLabelsAsync(new[] { definition.EntryAddress }, loading.SetPercents, ct);

                AsyncOperationHandle<GameObject> handle = Addressables.InstantiateAsync(definition.EntryAddress, _root.Rect);

                try
                {
                    await handle.ToUniTask(cancellationToken: ct);
                }
                catch
                {
                    ReleaseHandle(handle);
                    throw;
                }

                if (handle.Status != AsyncOperationStatus.Succeeded)
                {
                    ReleaseHandle(handle);
                    throw new Exception($"Failed to instantiate {definition.EntryAddress}", handle.OperationException);
                }

                _instance = handle.Result;
                _minigame = _instance.GetComponentInChildren<IMinigame>();

                if (_minigame == null)
                {
                    throw new Exception($"{definition.EntryAddress} has no IMinigame");
                }

                _host.Begin(definition);
                _host.ExitRequested += OnExitRequested;
                _host.SignInRequested += OnSignInRequested;
                Application.focusChanged += OnFocusChanged;
                _isRunning = true;

                _popupManager.DisposePopup(loading);
                _minigame.Launch(_host, _root.Rect);
            }
            catch (OperationCanceledException)
            {
                _popupManager.DisposePopup(loading);
            }
            catch (Exception e)
            {
                Debug.LogError($"[{nameof(MinigameHostController)}] [{methodName}] failed to load {gameId}: {e}");
                _popupManager.DisposePopup(loading);
                Stop();
                ShowLoadFailed();
            }
        }

        private static void ReleaseHandle(AsyncOperationHandle<GameObject> handle)
        {
            if (!handle.IsValid())
            {
                return;
            }

            if (handle.IsDone && handle.Result != null)
            {
                Addressables.ReleaseInstance(handle.Result);
            }
            else
            {
                Addressables.Release(handle);
            }
        }

        private MinigameDefinition FindDefinition(string gameId)
        {
            MinigameDefinition definition = _catalog.Games.FirstOrDefault(game => game.Id == gameId);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            definition ??= _catalog.DevGames.FirstOrDefault(game => game.Id == gameId);
#endif
            return definition != null ? definition : throw new Exception($"Game {gameId} is not in the catalog");
        }

        private void ShowLoadFailed()
        {
            var model = new ErrorPopupModel();
            model.LabelText.Value = LocalizationService.Localize("Games.LoadFailed", "Could not load the game. Try again later");
            PopupController<ErrorPopupModel> popup = null;
            model.OnOkClicked += () =>
            {
                _popupManager.DisposePopup(popup);
                Finish(false);
            };
            popup = _popupManager.ShowErrorPopup(model);
        }

        private void OnExitRequested()
        {
            Finish(false);
        }

        private void OnSignInRequested()
        {
            Finish(true);
        }

        private void Finish(bool toSignIn)
        {
            Stop();
            Action<bool> onFinished = _onFinished;
            _onFinished = null;
            onFinished?.Invoke(toSignIn);
        }

        private void OnFocusChanged(bool hasFocus)
        {
            _minigame.SetPaused(!hasFocus);

            if (!hasFocus)
            {
                _host.SaveService.Flush();
            }
        }
    }
}
