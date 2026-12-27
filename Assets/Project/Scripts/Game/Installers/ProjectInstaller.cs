using Chang.Profile;
using Chang.Resources;
using Chang.Services;
using Chang.Services.Auth;
using Chang.Services.Backend;
using Chang.UI;
using DMZ.Legacy.LoginScreen;
using Popup;
using UnityEngine;
using Zenject;
using Debug = DMZ.DebugSystem.DMZLogger;

namespace Chang
{
    public class ProjectInstaller : MonoInstaller
    {
        public override void InstallBindings()
        {
            Debug.Log($"{nameof(InstallBindings)}");
            Container.BindInterfacesAndSelfTo<ErrorHandler>().AsSingle();
#if UNITY_EDITOR
            Container.BindInterfacesAndSelfTo<EditorRestartTrigger>().AsSingle();
#endif
            Container.BindInterfacesAndSelfTo<MainScreenBus>().AsSingle();
            Container.BindInterfacesAndSelfTo<AddressablesAssetManager>().AsSingle();
            Container.BindInterfacesAndSelfTo<AddressablesDownloader>().AsSingle();
            Container.BindInterfacesAndSelfTo<PlayerProfile>().AsSingle();

            BingPopupManager();
            BindLogin();

            Container.BindInterfacesAndSelfTo<AuthorizationService>().AsSingle();
            Container.BindInterfacesAndSelfTo<ProfileService>().AsSingle();
            Container.Bind<LanguagesConfig>().FromScriptableObjectResource(LanguagesConfig.ResourcePath).AsSingle();
            Container.BindInterfacesAndSelfTo<LocalizationService>().AsSingle();
        }

        private void BingPopupManager()
        {
            var popupManager = FindFirstObjectByType<PopupManager>();
            if (popupManager != null)
            {
                Container.BindInstance(popupManager).AsSingle();
            }
            else
            {
                Debug.LogError("PopupManager not found in the scene.");
            }
        }

        private AuthorizationService _authorizationService;

        private void BindLogin()
        {
            var loginModel = new LogInModel();

            var logInView = FindFirstObjectByType<LogInView>(FindObjectsInactive.Include);
            if (logInView != null)
            {
                Container.BindInstance(logInView).AsSingle();
                logInView.Init(loginModel, FormatLoginResponse);
            }
            else
            {
                Debug.LogError("LogInView not found in the scene.");
            }

            var identitiesPanel = FindFirstObjectByType<AccountIdentitiesPanel>(FindObjectsInactive.Include);
            if (identitiesPanel != null)
            {
                Container.BindInstance(identitiesPanel).AsSingle();
            }

            var sessionStore = new BackendSessionStore(AppEnvironment.Current);
            var sessionManager = new BackendSessionManager(sessionStore);
            var backendClient = new BackendClient(AppEnvironment.BackendUrl, sessionManager);
            var authClient = new KruChaangAuthClient(backendClient);
            var providers = new IBackendAuthProvider[]
            {
                new GoogleSignInProvider(GoogleSignInConfig.Load()),
            };

            Container.BindInstance(loginModel).AsSingle();
            Container.BindInstance(sessionStore).AsSingle();
            Container.BindInterfacesAndSelfTo<BackendSessionManager>().FromInstance(sessionManager).AsSingle();
            Container.BindInstance(backendClient).AsSingle();
            Container.BindInstance(authClient).AsSingle();
            Container.Bind<IBackendAuthProvider[]>().FromInstance(providers).AsSingle();
            Container.Bind<string>().WithId("BackendEnvironment").FromInstance(AppEnvironment.Current).AsSingle();
        }

        private string FormatLoginResponse(ResponseType responseType)
        {
            if (responseType == ResponseType.Error)
            {
                _authorizationService ??= Container.TryResolve<AuthorizationService>();
                if (!string.IsNullOrEmpty(_authorizationService?.LastErrorMessage))
                {
                    return _authorizationService.LastErrorMessage;
                }
            }

            return responseType switch
            {
                ResponseType.DeleteFailed => LocalizationService.Localize("Login.DeleteFailed", "Couldn’t delete account. Check your connection and try again."),
                ResponseType.Error => LocalizationService.Localize("Login.Error", "Something went wrong. Please try again."),
                ResponseType.ExistsAlready => LocalizationService.Localize("Login.ExistsAlready", "This name is already taken."),
                ResponseType.InvalidPassword => LocalizationService.Localize("Login.InvalidPassword", "Invalid name or password."),
                ResponseType.Success => LocalizationService.Localize("Login.Success", "Success"),
                _ => string.Empty
            };
        }

        private void OnApplicationPause(bool pauseStatus)
        {
            Debug.Log($"{nameof(OnApplicationPause)} = {pauseStatus}");
        }

        private void OnApplicationFocus(bool hasFocus)
        {
        }

        private void OnApplicationQuit()
        {
        }
    }
}
