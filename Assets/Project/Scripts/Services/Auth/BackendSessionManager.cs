using System;
using System.Threading;
using Chang.Services.Backend;
using Cysharp.Threading.Tasks;

namespace Chang.Services.Auth
{
    public sealed class BackendSessionManager : IBackendTokenProvider, IDisposable
    {
        public const int ExpiryBufferSeconds = 60;

        private readonly BackendSessionStore _store;
        private readonly Func<DateTime> _utcNow;
        private readonly CancellationTokenSource _disposeCts = new();
        private Func<string, CancellationToken, UniTask<BackendResult<AuthSessionResponse>>> _refreshHandler;
        private Action _onAuthenticationFailed;
        private UniTaskCompletionSource<bool> _activeRefresh;

        public BackendSessionStore Store => _store;
        public string AccessToken => _store.AccessToken;
        public bool LastRefreshWasUnauthorized { get; private set; }
        public BackendPlayer Player => _store.Player;
        public string PlayerId => _store.PlayerId;
        public bool IsSignedIn => _store.IsSignedIn;
        public bool IsGuest => _store.Player?.IsGuest ?? false;
        public bool HasStoredRefreshToken => _store.HasRefreshToken;

        public BackendSessionManager(
            BackendSessionStore store,
            Func<string, CancellationToken, UniTask<BackendResult<AuthSessionResponse>>> refreshHandler = null,
            Action onAuthenticationFailed = null,
            Func<DateTime> utcNow = null)
        {
            _store = store ?? throw new ArgumentNullException(nameof(store));
            _refreshHandler = refreshHandler;
            _onAuthenticationFailed = onAuthenticationFailed;
            _utcNow = utcNow ?? (() => DateTime.UtcNow);
        }

        public void Dispose()
        {
            _disposeCts.Cancel();
            _disposeCts.Dispose();
        }

        public void SetRefreshHandler(Func<string, CancellationToken, UniTask<BackendResult<AuthSessionResponse>>> refreshHandler)
        {
            _refreshHandler = refreshHandler;
        }

        public void SetAuthenticationFailedHandler(Action onAuthenticationFailed)
        {
            _onAuthenticationFailed = onAuthenticationFailed;
        }

        public void ApplySession(AuthSessionResponse session)
        {
            LastRefreshWasUnauthorized = false;
            _store.SetSession(session, _utcNow());
        }

        public void ApplyLinkSession(LinkIdentityResponse response)
        {
            if (response == null)
            {
                return;
            }

            LastRefreshWasUnauthorized = false;
            if (!string.IsNullOrEmpty(response.AccessToken))
            {
                _store.SetSession(response.AccessToken, response.ExpiresIn, response.RefreshToken, response.Player, _utcNow());
            }
            else if (response.Player != null)
            {
                _store.UpdatePlayer(response.Player);
            }
        }

        public void ClearSession()
        {
            LastRefreshWasUnauthorized = false;
            _store.ClearSession();
        }

        public bool IsAccessTokenValid()
        {
            if (string.IsNullOrEmpty(_store.AccessToken))
            {
                return false;
            }

            return (_store.ExpiresAtUtc - _utcNow()).TotalSeconds > ExpiryBufferSeconds;
        }

        public async UniTask<bool> EnsureValidAccessTokenAsync(bool forceRefresh, CancellationToken ct)
        {
            if (!forceRefresh && IsAccessTokenValid())
            {
                LastRefreshWasUnauthorized = false;
                return true;
            }

            UniTaskCompletionSource<bool> existing = _activeRefresh;
            if (existing != null)
            {
                return await existing.Task.AttachExternalCancellation(ct);
            }

            string refreshToken = _store.GetRefreshToken();
            if (string.IsNullOrEmpty(refreshToken) || _refreshHandler == null)
            {
                LastRefreshWasUnauthorized = string.IsNullOrEmpty(refreshToken);
                return false;
            }

            var tcs = new UniTaskCompletionSource<bool>();
            _activeRefresh = tcs;
            RunSharedRefreshAsync(refreshToken, tcs).Forget();
            return await tcs.Task.AttachExternalCancellation(ct);
        }

        private async UniTaskVoid RunSharedRefreshAsync(string refreshToken, UniTaskCompletionSource<bool> tcs)
        {
            try
            {
                BackendResult<AuthSessionResponse> result = await _refreshHandler(refreshToken, _disposeCts.Token);
                if (result != null && result.IsSuccess && result.Data != null && !string.IsNullOrEmpty(result.Data.AccessToken))
                {
                    LastRefreshWasUnauthorized = false;
                    _store.SetSession(result.Data, _utcNow());
                    tcs.TrySetResult(true);
                    return;
                }

                if (result != null && result.StatusCode == 401)
                {
                    LastRefreshWasUnauthorized = true;
                    _store.ClearSession();
                }
                else
                {
                    LastRefreshWasUnauthorized = false;
                }

                tcs.TrySetResult(false);
            }
            catch (OperationCanceledException)
            {
                LastRefreshWasUnauthorized = false;
                tcs.TrySetCanceled();
            }
            catch (Exception)
            {
                LastRefreshWasUnauthorized = false;
                tcs.TrySetResult(false);
            }
            finally
            {
                if (ReferenceEquals(_activeRefresh, tcs))
                {
                    _activeRefresh = null;
                }
            }
        }

        public void OnAuthenticationFailed()
        {
            LastRefreshWasUnauthorized = true;
            _store.ClearSession();
            _onAuthenticationFailed?.Invoke();
        }
    }
}
