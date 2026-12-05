using System;
using Cysharp.Threading.Tasks;
using Unity.Services.Authentication;
using Debug = DMZ.DebugSystem.DMZLogger;

namespace Chang.Games
{
    public class GameTokenProvider
    {
        private const float WaitForSdkRefreshSeconds = 3f;
        private const int PollMilliseconds = 500;

        public async UniTask<string> GetFreshTokenAsync()
        {
            IAuthenticationService auth = AuthenticationService.Instance;
            if (!GameToken.ExpiresWithin(auth.AccessToken, DateTimeOffset.UtcNow, GameToken.RefreshThreshold))
                return auth.AccessToken;

            if (auth.IsExpired && auth.SessionTokenExists)
            {
                try
                {
                    await auth.SignInAnonymouslyAsync();
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[{nameof(GameTokenProvider)}] [{nameof(GetFreshTokenAsync)}] Session refresh failed: {e.GetType().Name}");
                }

                return auth.AccessToken;
            }

            float waited = 0f;
            while (waited < WaitForSdkRefreshSeconds
                   && GameToken.ExpiresWithin(auth.AccessToken, DateTimeOffset.UtcNow, GameToken.RefreshThreshold))
            {
                await UniTask.Delay(PollMilliseconds, DelayType.Realtime);
                waited += PollMilliseconds / 1000f;
            }

            return auth.AccessToken;
        }

        public async UniTask<bool> IsGuestAsync()
        {
            IAuthenticationService auth = AuthenticationService.Instance;
            if (!auth.IsSignedIn)
                return false;

            PlayerInfo info = auth.PlayerInfo;
            if (info == null)
            {
                try
                {
                    info = await auth.GetPlayerInfoAsync();
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[{nameof(GameTokenProvider)}] [{nameof(IsGuestAsync)}] Player info failed: {e.GetType().Name}");
                    return false;
                }
            }

            return info != null && string.IsNullOrEmpty(info.Username) && (info.Identities == null || info.Identities.Count == 0);
        }
    }
}
