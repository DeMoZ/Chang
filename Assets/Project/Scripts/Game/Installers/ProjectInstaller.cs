using Chang.Profile;
using Chang.Resources;
using Chang.Services;
using Chang.Services.Auth;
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
            Container.Bind<StoreLinksConfig>().FromInstance(StoreLinksConfig.Load() ?? ScriptableObject.CreateInstance<StoreLinksConfig>()).AsSingle();
            Container.BindInterfacesAndSelfTo<BuildVersionCheckService>().AsSingle();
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

        private void BindLogin()
        {
            var loginModel = new LogInModel();
            
            var logInView = FindFirstObjectByType<LogInView>(FindObjectsInactive.Include);
            if (logInView != null)
            {
                Container.BindInstance(logInView).AsSingle();
            }
            else
            {
                Debug.LogError("LogInView not found in the scene.");
            }
            logInView.Init(loginModel, FormatLoginResponse);
            
            var providers = new IExternalSignInProvider[]
            {
                new GoogleSignInProvider(GoogleSignInConfig.Load()),
            };
            var loginController = new LogInController(loginModel, AppEnvironment.Current, providers);
            Container.BindInstances(loginModel);
            Container.BindInterfacesAndSelfTo<LogInController>().FromInstance(loginController).AsSingle();
        }

        private static string FormatLoginResponse(ResponseType responseType)
        {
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
            // todo chang when pause implemented (backlog)
            // AudioListener.pause = pauseStatus;
            // UIBus.OnApplicationPause += pauseStatus;
        }

        //Unity bug that caused crash on ios: https://forum.unity.com/threads/crash-debugstringtofilepostprocessedstacktrace.1523512/#post-9513493
        private void OnApplicationFocus(bool hasFocus)
        {
            // UIBus.OnApplicationFocus += hasFocus;
        }

        private void OnApplicationQuit()
        {
            // CrashReportHandler.enableCaptureExceptions = false;
        }
    }
}