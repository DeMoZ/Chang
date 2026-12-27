using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Chang.Resources;
using Chang.Services.Auth;
using Chang.Services.Backend;
using Chang.UI;
using Cysharp.Threading.Tasks;
using DMZ.Legacy.LoginScreen;
using Zenject;
using Debug = DMZ.DebugSystem.DMZLogger;

namespace Chang.Services
{
    public class AuthorizationService : IDisposable
    {
        public Action OnPlayerLoggedOut;
        public Action OnAuthenticationRequired;
        public Action OnAccountSwitched;

        private readonly LogInModel _model;
        private readonly MainScreenBus _mainScreenBus;
        private readonly BackendSessionManager _session;
        private readonly KruChaangAuthClient _authClient;
        private readonly IBackendAuthProvider[] _providers;
        private readonly AccountIdentitiesPanel _identitiesPanel;
        private readonly string _environment;
        private readonly CancellationTokenSource _cts = new();

        private Func<CancellationToken, Task<bool>> _beforeGuestLink;
        private Action _onClearLocalOnSwitch;
        private Action _onAccountDeleted;
        private Action _onLogoutCleanup;

        private UniTaskCompletionSource<bool> _authCompletion;
        private string _inputName = string.Empty;
        private string _inputPassword = string.Empty;
        private bool _isLinkingPassword;
        private PendingConflict _pendingConflict;

        public string LastErrorMessage { get; private set; }

        private sealed class PendingConflict
        {
            public string Provider;
            public ExternalAuthCredential Credential;
            public string Username;
            public string Password;
        }

        [Inject]
        public AuthorizationService(
            LogInModel logInModel,
            MainScreenBus mainScreenBus,
            BackendSessionManager sessionManager,
            KruChaangAuthClient authClient,
            IBackendAuthProvider[] providers,
            [InjectOptional] AccountIdentitiesPanel identitiesPanel = null,
            [InjectOptional(Id = "BackendEnvironment")] string environment = null)
        {
            _model = logInModel ?? throw new ArgumentNullException(nameof(logInModel));
            _mainScreenBus = mainScreenBus ?? throw new ArgumentNullException(nameof(mainScreenBus));
            _session = sessionManager ?? throw new ArgumentNullException(nameof(sessionManager));
            _authClient = authClient ?? throw new ArgumentNullException(nameof(authClient));
            _providers = providers ?? Array.Empty<IBackendAuthProvider>();
            _identitiesPanel = identitiesPanel;
            _environment = string.IsNullOrEmpty(environment) ? AppEnvironment.Current : environment;

            _session.SetRefreshHandler((rt, ct) => _authClient.RefreshAsync(rt, ct));
            _session.SetAuthenticationFailedHandler(RequestAuthentication);

            Subscribe();
        }

        public void SetGuestUpgradeHandlers(Func<CancellationToken, Task<bool>> beforeGuestLink, Action clearLocalOnSwitch)
        {
            _beforeGuestLink = beforeGuestLink;
            _onClearLocalOnSwitch = clearLocalOnSwitch;
        }

        public void SetAccountDeleteHandlers(Action accountDeleted)
        {
            _onAccountDeleted = accountDeleted;
        }

        public void SetLogoutCleanupHandler(Action logoutCleanup)
        {
            _onLogoutCleanup = logoutCleanup;
        }

        public void Dispose()
        {
            _cts.Cancel();
            _cts.Dispose();
            Unsubscribe();
            _authCompletion?.TrySetCanceled();
        }

        private void Subscribe()
        {
            _mainScreenBus.OnLogOutClicked += OnOpenAccountView;

            _model.OnAuthenticationTypeClick += OnAuthenticationTypeClick;
            _model.OnProviderClick += OnProviderClick;
            _model.OnSwitchLogInClick += OnSwitchLogInClick;
            _model.OnSwitchSignUpClick += OnSwitchSignUpClick;
            _model.OnBackClick += OnBackClick;
            _model.OnLogInClick += OnLogInClick;
            _model.OnSignUpClick += OnSignUpClick;
            _model.OnLogOutClick += OnLogOutClick;
            _model.OnDeleteClick += OnDeleteClick;
            _model.OnCloseClick += OnCloseClick;
            _model.OnSaveProgressClick += OnSaveProgressClick;
            _model.OnInputName += OnInputName;
            _model.OnInputPassword += OnInputPassword;

            if (_identitiesPanel != null)
            {
                _identitiesPanel.OnLinkRequested += OnLinkMethodRequested;
                _identitiesPanel.OnUnlinkRequested += OnUnlinkMethodRequested;
                _identitiesPanel.OnConflictStayClicked += OnConflictStayClicked;
                _identitiesPanel.OnConflictSwitchClicked += OnConflictSwitchClicked;
            }
        }

        private void Unsubscribe()
        {
            _mainScreenBus.OnLogOutClicked -= OnOpenAccountView;

            _model.OnAuthenticationTypeClick -= OnAuthenticationTypeClick;
            _model.OnProviderClick -= OnProviderClick;
            _model.OnSwitchLogInClick -= OnSwitchLogInClick;
            _model.OnSwitchSignUpClick -= OnSwitchSignUpClick;
            _model.OnBackClick -= OnBackClick;
            _model.OnLogInClick -= OnLogInClick;
            _model.OnSignUpClick -= OnSignUpClick;
            _model.OnLogOutClick -= OnLogOutClick;
            _model.OnDeleteClick -= OnDeleteClick;
            _model.OnCloseClick -= OnCloseClick;
            _model.OnSaveProgressClick -= OnSaveProgressClick;
            _model.OnInputName -= OnInputName;
            _model.OnInputPassword -= OnInputPassword;

            if (_identitiesPanel != null)
            {
                _identitiesPanel.OnLinkRequested -= OnLinkMethodRequested;
                _identitiesPanel.OnUnlinkRequested -= OnUnlinkMethodRequested;
                _identitiesPanel.OnConflictStayClicked -= OnConflictStayClicked;
                _identitiesPanel.OnConflictSwitchClicked -= OnConflictSwitchClicked;
            }
        }

        public static NameValidationType ValidateUsername(string username)
        {
            NameValidationType flags = 0;
            if (string.IsNullOrEmpty(username) || username.Length < 3)
            {
                flags |= NameValidationType.MinLength;
            }

            if (!string.IsNullOrEmpty(username) && username.Length > 32)
            {
                flags |= NameValidationType.MaxLength;
            }

            if (!string.IsNullOrEmpty(username))
            {
                foreach (char c in username)
                {
                    bool valid = (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9')
                                 || c == '.' || c == '_' || c == '@' || c == '-';
                    if (!valid)
                    {
                        flags |= NameValidationType.InvalidCharacters;
                        break;
                    }
                }
            }

            return flags;
        }

        public static PasswordValidationType ValidatePassword(string password)
        {
            PasswordValidationType flags = 0;
            if (string.IsNullOrEmpty(password) || password.Length < 8)
            {
                flags |= PasswordValidationType.MinLength;
            }

            if (!string.IsNullOrEmpty(password) && password.Length > 128)
            {
                flags |= PasswordValidationType.MaxLength;
            }

            return flags;
        }

        public IReadOnlyCollection<string> GetSupportedProviderIds()
        {
            return _providers.Where(p => p != null && p.IsSupported).Select(p => p.Id).ToArray();
        }

        public async UniTask AuthenticateAsync()
        {
            Debug.Log("AuthenticateAsync start");
            NotifyProviders();

            if (_session.IsSignedIn && _session.IsAccessTokenValid())
            {
                _model.OnGuestChanged?.Invoke(_session.IsGuest);
                _model.OnSetViewActive?.Invoke(false);
                Debug.Log("AuthenticateAsync reused active session");
                return;
            }

            if (_session.HasStoredRefreshToken)
            {
                bool restored = await _session.EnsureValidAccessTokenAsync(false, _cts.Token);
                if (restored && _session.IsSignedIn)
                {
                    _model.OnGuestChanged?.Invoke(_session.IsGuest);
                    _model.OnSetViewActive?.Invoke(false);
                    Debug.Log("AuthenticateAsync restored session silently");
                    return;
                }

                if (_session.HasStoredRefreshToken)
                {
                    throw new InvalidOperationException("Could not restore session. Check your connection and try again.");
                }
            }

            _authCompletion = new UniTaskCompletionSource<bool>();
            _isLinkingPassword = false;
            _model.IsUpgradingGuest = false;
            LastErrorMessage = null;
            _model.OnSetViewActive?.Invoke(true);
            _model.CurrentLoginViewState = LoginViewState.SelectLoginType;
            await _authCompletion.Task.AttachExternalCancellation(_cts.Token);
            _model.OnSetViewActive?.Invoke(false);
            Debug.Log("AuthenticateAsync end");
        }

        public void RequestAuthentication()
        {
            Debug.Log("RequestAuthentication");
            OnAuthenticationRequired?.Invoke();
        }

        private void OnOpenAccountView()
        {
            NotifyProviders();
            _isLinkingPassword = false;
            _model.IsUpgradingGuest = false;
            _pendingConflict = null;
            LastErrorMessage = null;
            _model.OnGuestChanged?.Invoke(_session.IsGuest);
            _model.OnSetViewActive?.Invoke(true);
            _model.CurrentLoginViewState = LoginViewState.Signed;
            _identitiesPanel?.HideConflict();
            _identitiesPanel?.ClearStatus();
            _identitiesPanel?.SetVisible(!_session.IsGuest);
            if (!_session.IsGuest)
            {
                RenderIdentities(_session.Player?.Identities);
                RefreshIdentitiesAsync().Forget();
            }
        }

        private void NotifyProviders()
        {
            _model.OnProvidersAvailable?.Invoke(GetSupportedProviderIds());
        }

        private void OnAuthenticationTypeClick(AuthenticationType type)
        {
            if (type == AuthenticationType.Guest)
            {
                SignInGuestAsync().Forget();
            }
            else
            {
                _isLinkingPassword = false;
                _model.IsUpgradingGuest = false;
                LastErrorMessage = null;
                _model.CurrentLoginViewState = LoginViewState.LogIn;
                ClearInput();
                ValidateInputs();
            }
        }

        private void OnSwitchLogInClick()
        {
            LastErrorMessage = null;
            _model.CurrentLoginViewState = LoginViewState.LogIn;
            ValidateInputs();
        }

        private void OnSwitchSignUpClick()
        {
            LastErrorMessage = null;
            _model.CurrentLoginViewState = LoginViewState.SignUp;
            ValidateInputs();
        }

        private void OnBackClick()
        {
            LastErrorMessage = null;
            if (_model.IsUpgradingGuest || _isLinkingPassword)
            {
                _model.IsUpgradingGuest = false;
                _isLinkingPassword = false;
                _model.CurrentLoginViewState = LoginViewState.Signed;
                _identitiesPanel?.SetVisible(!_session.IsGuest);
                _identitiesPanel?.ClearStatus();
                return;
            }

            _model.CurrentLoginViewState = LoginViewState.SelectLoginType;
        }

        private void OnSaveProgressClick()
        {
            _model.IsUpgradingGuest = true;
            _isLinkingPassword = false;
            LastErrorMessage = null;
            _model.CurrentLoginViewState = LoginViewState.SignUp;
            ClearInput();
            ValidateInputs();
        }

        private void OnInputName(string value)
        {
            _inputName = value ?? string.Empty;
            ValidateInputs();
        }

        private void OnInputPassword(string value)
        {
            _inputPassword = value ?? string.Empty;
            ValidateInputs();
        }

        private void ClearInput()
        {
            _inputName = string.Empty;
            _inputPassword = string.Empty;
            _model.OnClearInput?.Invoke();
        }

        private void ValidateInputs()
        {
            if (_model.CurrentLoginViewState is not (LoginViewState.LogIn or LoginViewState.SignUp))
            {
                return;
            }

            _model.OnNameAndPasswordValidation?.Invoke(ValidateUsername(_inputName), ValidatePassword(_inputPassword));
        }

        private void OnLogInClick()
        {
            HandlePasswordActionAsync(isRegister: false).Forget();
        }

        private void OnSignUpClick()
        {
            HandlePasswordActionAsync(isRegister: true).Forget();
        }

        private void OnProviderClick(string providerId)
        {
            HandleProviderActionAsync(providerId, isAccountCardLink: false).Forget();
        }

        private void OnLinkMethodRequested(string providerId)
        {
            LastErrorMessage = null;
            _identitiesPanel?.ClearStatus();

            if (string.Equals(providerId, AccountIdentitiesPanel.PasswordProviderId, StringComparison.OrdinalIgnoreCase))
            {
                _isLinkingPassword = true;
                _model.IsUpgradingGuest = false;
                _model.CurrentLoginViewState = LoginViewState.SignUp;
                ClearInput();
                ValidateInputs();
                return;
            }

            HandleProviderActionAsync(providerId, isAccountCardLink: true).Forget();
        }

        private void OnUnlinkMethodRequested(string identityId)
        {
            UnlinkIdentityAsync(identityId).Forget();
        }

        private void OnConflictStayClicked()
        {
            _pendingConflict = null;
            LastErrorMessage = null;
            _identitiesPanel?.HideConflict();
            _identitiesPanel?.ClearStatus();
        }

        private void OnConflictSwitchClicked()
        {
            SwitchToConflictAccountAsync().Forget();
        }

        private void OnCloseClick()
        {
            _isLinkingPassword = false;
            _model.IsUpgradingGuest = false;
            _pendingConflict = null;
            LastErrorMessage = null;
            ClearInput();
            _identitiesPanel?.HideConflict();
            _identitiesPanel?.ClearStatus();
            _model.OnSetViewActive?.Invoke(false);
        }

        private void OnLogOutClick()
        {
            LogOutAsync().Forget();
        }

        private void OnDeleteClick()
        {
            DeleteAccountAsync().Forget();
        }

        public async UniTask SignInGuestAsync()
        {
            LastErrorMessage = null;
            SetBusy(true);
            try
            {
                var result = await _authClient.SignInGuestAsync(_environment, _cts.Token);
                if (!result.IsSuccess || result.Data == null)
                {
                    EmitError(result.Error);
                    return;
                }

                _session.ApplySession(result.Data);
                _model.OnGuestChanged?.Invoke(true);
                _authCompletion?.TrySetResult(true);
            }
            finally
            {
                SetBusy(false);
            }
        }

        public async UniTask HandlePasswordActionAsync(bool isRegister)
        {
            LastErrorMessage = null;
            SetBusy(true);
            try
            {
                if (_model.IsUpgradingGuest || _isLinkingPassword)
                {
                    bool wasGuest = _session.IsGuest;
                    if (wasGuest && _beforeGuestLink != null)
                    {
                        bool flushed = await _beforeGuestLink(_cts.Token);
                        if (!flushed)
                        {
                            LastErrorMessage = LocalizationService.Localize("Login.Error", "Something went wrong. Please try again.");
                            _model.OnLoginRespond?.Invoke(ResponseType.Error);
                            return;
                        }
                    }

                    var linkRequest = new LinkIdentityRequest
                    {
                        Provider = AccountIdentitiesPanel.PasswordProviderId,
                        Mode = isRegister ? "register" : "login",
                        Username = _inputName,
                        Password = _inputPassword,
                    };
                    var linkResult = await _authClient.LinkIdentityAsync(linkRequest, _cts.Token);
                    if (!linkResult.IsSuccess || linkResult.Data == null)
                    {
                        if (!wasGuest && linkResult.Error?.Code == AuthErrorCodes.IdentityAlreadyLinked)
                        {
                            _pendingConflict = new PendingConflict
                            {
                                Provider = AccountIdentitiesPanel.PasswordProviderId,
                                Username = _inputName,
                                Password = _inputPassword,
                            };
                            _isLinkingPassword = false;
                            _model.CurrentLoginViewState = LoginViewState.Signed;
                            _identitiesPanel?.SetVisible(true);
                            _identitiesPanel?.ClearStatus();
                            _identitiesPanel?.ShowConflict();
                            ClearInput();
                            return;
                        }

                        EmitError(linkResult.Error);
                        return;
                    }

                    _session.ApplyLinkSession(linkResult.Data);
                    _model.IsUpgradingGuest = false;
                    _isLinkingPassword = false;
                    ClearInput();

                    if (string.Equals(linkResult.Data.Outcome, LinkOutcomes.SwitchedAndMerged, StringComparison.OrdinalIgnoreCase))
                    {
                        _onClearLocalOnSwitch?.Invoke();
                        _identitiesPanel?.ClearStatus();
                        _model.OnGuestChanged?.Invoke(false);
                        _model.OnSetViewActive?.Invoke(false);
                        OnAccountSwitched?.Invoke();
                        return;
                    }

                    _model.OnGuestChanged?.Invoke(_session.IsGuest);
                    _model.CurrentLoginViewState = LoginViewState.Signed;
                    _identitiesPanel?.SetVisible(!_session.IsGuest);
                    _identitiesPanel?.ClearStatus();
                    RenderIdentities(_session.Player?.Identities);
                    return;
                }

                var result = isRegister
                    ? await _authClient.RegisterAsync(_environment, _inputName, _inputPassword, _cts.Token)
                    : await _authClient.LoginAsync(_environment, _inputName, _inputPassword, _cts.Token);

                if (!result.IsSuccess || result.Data == null)
                {
                    EmitError(result.Error);
                    return;
                }

                ClearInput();
                _session.ApplySession(result.Data);
                _model.OnGuestChanged?.Invoke(_session.IsGuest);
                _authCompletion?.TrySetResult(true);
            }
            finally
            {
                SetBusy(false);
            }
        }

        public async UniTask HandleProviderActionAsync(string providerId, bool isAccountCardLink)
        {
            LastErrorMessage = null;
            IBackendAuthProvider provider = _providers.FirstOrDefault(p => p != null && p.Id == providerId && p.IsSupported);
            if (provider == null)
            {
                ShowActiveError(LocalizationService.Localize("Login.ProviderDisabled", "This sign-in method is currently unavailable."), isAccountCardLink);
                return;
            }

            SetBusy(true);
            ExternalAuthCredential credential;
            try
            {
                credential = await provider.RequestCredentialAsync();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Provider {providerId} credential failed: {e.Message}");
                SetBusy(false);
                ShowActiveError(LocalizationService.Localize("Login.Error", "Something went wrong. Please try again."), isAccountCardLink);
                return;
            }

            if (credential == null || string.IsNullOrEmpty(credential.Token))
            {
                SetBusy(false);
                return;
            }

            try
            {
                if (_model.CurrentLoginViewState == LoginViewState.Signed)
                {
                    bool wasGuest = _session.IsGuest;
                    if (wasGuest && _beforeGuestLink != null)
                    {
                        bool flushed = await _beforeGuestLink(_cts.Token);
                        if (!flushed)
                        {
                            ShowActiveError(LocalizationService.Localize("Login.Error", "Something went wrong. Please try again."), isAccountCardLink);
                            return;
                        }
                    }

                    var linkRequest = new LinkIdentityRequest
                    {
                        Provider = credential.Provider,
                        IdToken = credential.Token,
                        Nonce = credential.Nonce,
                    };
                    var linkResult = await _authClient.LinkIdentityAsync(linkRequest, _cts.Token);
                    if (!linkResult.IsSuccess || linkResult.Data == null)
                    {
                        if (!wasGuest && linkResult.Error?.Code == AuthErrorCodes.IdentityAlreadyLinked)
                        {
                            _pendingConflict = new PendingConflict
                            {
                                Provider = credential.Provider,
                                Credential = credential,
                            };
                            _identitiesPanel?.ClearStatus();
                            _identitiesPanel?.ShowConflict();
                            return;
                        }

                        ShowActiveError(FormatBackendError(linkResult.Error), isAccountCardLink);
                        return;
                    }

                    _session.ApplyLinkSession(linkResult.Data);
                    if (string.Equals(linkResult.Data.Outcome, LinkOutcomes.SwitchedAndMerged, StringComparison.OrdinalIgnoreCase))
                    {
                        _onClearLocalOnSwitch?.Invoke();
                        _identitiesPanel?.ClearStatus();
                        _model.OnGuestChanged?.Invoke(false);
                        _model.OnSetViewActive?.Invoke(false);
                        OnAccountSwitched?.Invoke();
                        return;
                    }

                    _model.OnGuestChanged?.Invoke(_session.IsGuest);
                    _identitiesPanel?.SetVisible(!_session.IsGuest);
                    _identitiesPanel?.ClearStatus();
                    RenderIdentities(_session.Player?.Identities);
                    return;
                }

                var signInResult = await _authClient.SignInWithProviderAsync(_environment, credential, _cts.Token);
                if (!signInResult.IsSuccess || signInResult.Data == null)
                {
                    EmitError(signInResult.Error);
                    return;
                }

                _session.ApplySession(signInResult.Data);
                _model.OnGuestChanged?.Invoke(_session.IsGuest);
                _authCompletion?.TrySetResult(true);
            }
            finally
            {
                SetBusy(false);
            }
        }

        public async UniTask SwitchToConflictAccountAsync()
        {
            PendingConflict conflict = _pendingConflict;
            if (conflict == null)
            {
                _identitiesPanel?.HideConflict();
                return;
            }

            LastErrorMessage = null;
            SetBusy(true);
            try
            {
                BackendResult<AuthSessionResponse> result = conflict.Provider == AccountIdentitiesPanel.PasswordProviderId
                    ? await _authClient.LoginAsync(_environment, conflict.Username, conflict.Password, _cts.Token)
                    : await _authClient.SignInWithProviderAsync(_environment, conflict.Credential, _cts.Token);

                if (!result.IsSuccess || result.Data == null)
                {
                    _pendingConflict = null;
                    _identitiesPanel?.HideConflict();
                    _identitiesPanel?.ShowStatus(FormatBackendError(result.Error));
                    return;
                }

                _pendingConflict = null;
                _identitiesPanel?.HideConflict();
                _identitiesPanel?.ClearStatus();
                _onClearLocalOnSwitch?.Invoke();
                _session.ApplySession(result.Data);
                _model.OnGuestChanged?.Invoke(_session.IsGuest);
                _model.OnSetViewActive?.Invoke(false);
                OnAccountSwitched?.Invoke();
            }
            finally
            {
                SetBusy(false);
            }
        }

        public async UniTask UnlinkIdentityAsync(string identityId)
        {
            if (string.IsNullOrEmpty(identityId))
            {
                return;
            }

            LastErrorMessage = null;
            SetBusy(true);
            try
            {
                var result = await _authClient.UnlinkIdentityAsync(identityId, _cts.Token);
                if (!result.IsSuccess)
                {
                    _identitiesPanel?.ShowStatus(FormatBackendError(result.Error));
                    return;
                }

                if (_session.Player != null && result.Data?.Identities != null)
                {
                    _session.Player.Identities = result.Data.Identities;
                }

                _identitiesPanel?.ClearStatus();
                RenderIdentities(result.Data?.Identities ?? _session.Player?.Identities);
            }
            finally
            {
                SetBusy(false);
            }
        }

        public async UniTask LogOutAsync()
        {
            LastErrorMessage = null;
            SetBusy(true);
            try
            {
                if (_session.HasStoredRefreshToken)
                {
                    try
                    {
                        await _session.EnsureValidAccessTokenAsync(false, _cts.Token);
                        string refreshToken = _session.Store.GetRefreshToken();
                        if (!string.IsNullOrEmpty(refreshToken) && _session.IsSignedIn)
                        {
                            await _authClient.LogoutAsync(refreshToken, _cts.Token);
                        }
                    }
                    catch (Exception e) when (e is not OperationCanceledException)
                    {
                        Debug.LogWarning($"Offline or failed logout request: {e.Message}");
                    }
                }

                _pendingConflict = null;
                ClearInput();
                _session.ClearSession();
                _onLogoutCleanup?.Invoke();
                _identitiesPanel?.HideConflict();
                _identitiesPanel?.ClearStatus();
                _model.OnSetViewActive?.Invoke(false);
                OnPlayerLoggedOut?.Invoke();
            }
            finally
            {
                SetBusy(false);
            }
        }

        public async UniTask DeleteAccountAsync()
        {
            LastErrorMessage = null;
            SetBusy(true);
            try
            {
                var result = await _authClient.DeleteAccountAsync(_cts.Token);
                if (!result.IsSuccess)
                {
                    _model.OnLoginRespond?.Invoke(ResponseType.DeleteFailed);
                    return;
                }

                _pendingConflict = null;
                ClearInput();
                _session.ClearSession();
                _onAccountDeleted?.Invoke();
                _identitiesPanel?.HideConflict();
                _identitiesPanel?.ClearStatus();
                _model.OnSetViewActive?.Invoke(false);
                OnPlayerLoggedOut?.Invoke();
            }
            finally
            {
                SetBusy(false);
            }
        }

        private async UniTaskVoid RefreshIdentitiesAsync()
        {
            string requestedPlayerId = _session.PlayerId;
            var result = await _authClient.GetIdentitiesAsync(_cts.Token);
            if (!result.IsSuccess || result.Data?.Identities == null || _session.PlayerId != requestedPlayerId)
            {
                return;
            }

            if (_session.Player != null)
            {
                _session.Player.Identities = result.Data.Identities;
            }

            RenderIdentities(result.Data.Identities);
        }

        private void RenderIdentities(IReadOnlyCollection<BackendIdentity> identities)
        {
            _identitiesPanel?.Render(identities, GetSupportedProviderIds());
        }

        private void EmitError(BackendError error)
        {
            ResponseType responseType = MapResponseType(error);
            LastErrorMessage = responseType == ResponseType.Error ? FormatBackendError(error) : null;
            _model.OnLoginRespond?.Invoke(responseType);
        }

        private void ShowActiveError(string message, bool isAccountCardLink)
        {
            if (isAccountCardLink && _identitiesPanel != null)
            {
                _identitiesPanel.ShowStatus(message);
                return;
            }

            LastErrorMessage = message;
            _model.OnLoginRespond?.Invoke(ResponseType.Error);
        }

        private void SetBusy(bool busy)
        {
            _model.OnRequestAwait?.Invoke(busy);
        }

        public static ResponseType MapResponseType(BackendError error)
        {
            if (error == null)
            {
                return ResponseType.Error;
            }

            return error.Code switch
            {
                AuthErrorCodes.UsernameTaken => ResponseType.ExistsAlready,
                AuthErrorCodes.InvalidCredentials => ResponseType.InvalidPassword,
                _ => ResponseType.Error,
            };
        }

        public static string FormatBackendError(BackendError error)
        {
            if (error == null)
            {
                return LocalizationService.Localize("Login.Error", "Something went wrong. Please try again.");
            }

            return error.Code switch
            {
                AuthErrorCodes.UsernameTaken => LocalizationService.Localize("Login.ExistsAlready", "This name is already taken."),
                AuthErrorCodes.InvalidCredentials => LocalizationService.Localize("Login.InvalidPassword", "Invalid name or password."),
                AuthErrorCodes.LastIdentity => LocalizationService.Localize("Login.LastMethodHint", "Keep at least one sign-in method."),
                AuthErrorCodes.ProviderDisabled => LocalizationService.Localize("Login.ProviderDisabled", "This sign-in method is currently unavailable."),
                AuthErrorCodes.RateLimited => LocalizationService.Localize("Login.RateLimited", "Too many attempts. Please wait and try again."),
                _ => LocalizationService.Localize("Login.Error", "Something went wrong. Please try again."),
            };
        }
    }
}
