using System;
using System.Threading;
using Chang.Services.Backend;
using Cysharp.Threading.Tasks;

namespace Chang.Services.Auth
{
    public class KruChaangAuthClient
    {
        private readonly BackendClient _client;

        public KruChaangAuthClient(BackendClient client)
        {
            _client = client ?? throw new ArgumentNullException(nameof(client));
        }

        public UniTask<BackendResult<AuthSessionResponse>> SignInGuestAsync(string env, CancellationToken ct = default)
        {
            return _client.SendAnonymousAsync<AuthSessionResponse>("POST", "/v1/auth/guest", new GuestAuthRequest { Env = env }, ct);
        }

        public UniTask<BackendResult<AuthSessionResponse>> RegisterAsync(string env, string username, string password, CancellationToken ct = default)
        {
            return _client.SendAnonymousAsync<AuthSessionResponse>("POST", "/v1/auth/register", new RegisterAuthRequest
            {
                Env = env,
                Username = username,
                Password = password,
            }, ct);
        }

        public UniTask<BackendResult<AuthSessionResponse>> LoginAsync(string env, string username, string password, CancellationToken ct = default)
        {
            return _client.SendAnonymousAsync<AuthSessionResponse>("POST", "/v1/auth/login", new LoginAuthRequest
            {
                Env = env,
                Username = username,
                Password = password,
            }, ct);
        }

        public UniTask<BackendResult<AuthSessionResponse>> SignInWithProviderAsync(string env, ExternalAuthCredential credential, CancellationToken ct = default)
        {
            if (credential == null || string.IsNullOrEmpty(credential.Provider))
            {
                return UniTask.FromResult(BackendResult<AuthSessionResponse>.Failure(new BackendError(400, "invalid_provider", "Provider is missing.")));
            }

            string path = "/v1/auth/" + credential.Provider;
            var body = new ProviderAuthRequest
            {
                Env = env,
                IdToken = credential.Token,
                Nonce = credential.Nonce,
            };
            return _client.SendAnonymousAsync<AuthSessionResponse>("POST", path, body, ct);
        }

        public UniTask<BackendResult<AuthSessionResponse>> RefreshAsync(string refreshToken, CancellationToken ct = default)
        {
            return _client.SendAnonymousAsync<AuthSessionResponse>("POST", "/v1/auth/refresh", new RefreshAuthRequest
            {
                RefreshToken = refreshToken,
            }, ct);
        }

        public UniTask<BackendResult<string>> LogoutAsync(string refreshToken, CancellationToken ct = default)
        {
            return _client.SendAsync<string>("POST", "/v1/auth/logout", new LogoutAuthRequest
            {
                RefreshToken = refreshToken,
            }, anonymous: false, ct, notifyAuthFailure: false);
        }

        public UniTask<BackendResult<string>> LogoutAllAsync(CancellationToken ct = default)
        {
            return _client.PostAsync<string>("/v1/auth/logout-all", null, ct);
        }

        public UniTask<BackendResult<BackendPlayer>> GetMeAsync(CancellationToken ct = default)
        {
            return _client.GetAsync<BackendPlayer>("/v1/me", ct);
        }

        public UniTask<BackendResult<IdentitiesResponse>> GetIdentitiesAsync(CancellationToken ct = default)
        {
            return _client.GetAsync<IdentitiesResponse>("/v1/me/identities", ct);
        }

        public UniTask<BackendResult<LinkIdentityResponse>> LinkIdentityAsync(LinkIdentityRequest request, CancellationToken ct = default)
        {
            return _client.PostAsync<LinkIdentityResponse>("/v1/me/identities/link", request, ct);
        }

        public UniTask<BackendResult<IdentitiesResponse>> UnlinkIdentityAsync(string identityId, CancellationToken ct = default)
        {
            return _client.DeleteAsync<IdentitiesResponse>("/v1/me/identities/" + Uri.EscapeDataString(identityId ?? string.Empty), ct);
        }

        public UniTask<BackendResult<string>> DeleteAccountAsync(CancellationToken ct = default)
        {
            return _client.DeleteAsync<string>("/v1/me", ct);
        }
    }
}
